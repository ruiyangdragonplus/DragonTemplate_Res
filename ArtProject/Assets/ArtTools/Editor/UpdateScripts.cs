using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
#if UNITY_6000_3_OR_NEWER
using UnityEditor.Toolbars;
#endif
using Debug = UnityEngine.Debug;

/// <summary>
/// 美术工程的「更新代码」。
///
/// 这个工程里没有源码：Assets 下的 .cs 是 0 字节空壳（保留 .meta，脚本 GUID 与主工程一致），
/// 真正的逻辑是程序那边流水线导出的 DLL。壳和 DLL 在 Res 仓的 dll 分支上，是同一个提交。
///
/// 做三件事：
/// 1. 取代码：把 dll 分支浅克隆到 Library/RuntimeDll，把壳镜像进工程。
/// 2. 换程序集：Unity 每次编译完，用真 DLL 盖掉空壳编出来的空程序集，抢在重载之前。
/// 3. 提醒：定时看远端有没有新提交，有就在工具栏按钮上亮红点。
///
/// 归这个仓库管的只有 Assets/Res、Assets/ThirdParty、Assets/ArtTools，本工具不会动它们。
/// 方案见主仓 docs/RES_DLL_SYNC_SPEC.md。
/// </summary>
[InitializeOnLoad]
public static class UpdateScripts
{
    private const string Branch           = "dll";
    private const string CloneDir         = "Library/RuntimeDll";
    private const string CloneTempDir     = "Library/RuntimeDll.new";
    private const string BackupDir        = "Library/UpdateBackup";
    private const string StateDir         = "Library/ArtDll";
    private const string AppliedFile      = StateDir + "/applied.txt"; // 第一行：已应用的提交；第二行：提交说明
    private const string RootsFile        = StateDir + "/roots.txt";   // 上次镜像进来的 Assets 顶层条目
    private const string RemoteFile       = StateDir + "/remote.txt";  // 可选：改用别的仓库地址（排查问题用）
    private const string ScriptAssemblies = "Library/ScriptAssemblies";
    private const string Title            = "更新代码";
    private const double CheckInterval    = 30.0;

    // 归 Res 仓管的目录，镜像时绝不碰
    private static readonly string[] s_Protected = { "Res", "ThirdParty", "ArtTools" };

    // 美术工程里要有、但内容在 Res 仓别处的目录：工程内位置 -> 相对 Res 仓根的真实目录
    private static readonly string[][] s_Links =
    {
        new[] { "Assets/Config", "Configs/Output/client/data" },
    };

    private static bool AutoCheck
    {
        get => EditorPrefs.GetBool("AUTO_UPDATE_SCRIPTS", true);
        set => EditorPrefs.SetBool("AUTO_UPDATE_SCRIPTS", value);
    }

    private static bool     s_SettingsChanged; // 上一次更新是否改了工程设置
    private static bool     s_CodeChanged;     // 上一次更新是否改了会触发编译的文件
    private static bool     s_HasUpdate;
    private static bool     s_IsUpdating;
    private static DateTime s_NextCheck = DateTime.Now.AddSeconds(5);
    private static Process  s_CheckProcess;
    private static readonly StringBuilder s_CheckOutput = new StringBuilder();

    static UpdateScripts()
    {
        CompilationPipeline.compilationFinished += _ => ReplaceAssemblies();
        EditorApplication.update += Tick;
        EditorApplication.delayCall += OnLoaded;
    }

    private static void OnLoaded()
    {
#if UNITY_6000_3_OR_NEWER
        s_EnsureRetry = 0;
        EnsureToolbarOverlay();
#endif
        if (!File.Exists(AppliedFile))
        {
            // 第一次打开：自动取一次代码。批处理下不自动做，由 BatchUpdate 显式调用
            if (!Application.isBatchMode && !SessionState.GetBool("UpdateScripts.FirstTried", false))
            {
                SessionState.SetBool("UpdateScripts.FirstTried", true);
                RunUpdate(true);
            }
            return;
        }

        FixAfterReload();
        if (Application.isBatchMode && SessionState.GetBool(BatchKey, false)) EditorApplication.update += BatchWait;
    }

    #region 换程序集

    /// <summary>当前构建目标对应的 DLL 目录。平台宏在导出时就定死了，所以按目标选一套。</summary>
    private static string DllDir()
    {
        string android = CloneDir + "/Dll/Android";
        string desktop = CloneDir + "/Dll/WindowsMacLinux";
        bool wantAndroid = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
        string first = wantAndroid ? android : desktop, second = wantAndroid ? desktop : android;
        return Directory.Exists(first) ? first : (Directory.Exists(second) ? second : null);
    }

    /// <summary>用真 DLL 盖掉 ScriptAssemblies 里空壳编出来的程序集。返回换了几个。</summary>
    private static int ReplaceAssemblies()
    {
        try
        {
            string dir = DllDir();
            if (dir == null || !Directory.Exists(ScriptAssemblies) || !File.Exists(AppliedFile)) return 0;

            int replaced = 0;
            foreach (string dll in Directory.GetFiles(dir, "*.dll"))
            {
                string target = ScriptAssemblies + "/" + Path.GetFileName(dll);
                if (!File.Exists(target)) continue; // 这个工程没编这个程序集（宏或平台条件不满足），不硬塞
                if (CopyIfDifferent(dll, target)) replaced++;

                string pdb = Path.ChangeExtension(dll, ".pdb");
                if (File.Exists(pdb)) CopyIfDifferent(pdb, Path.ChangeExtension(target, ".pdb"));
            }

            return replaced;
        }
        catch (Exception e)
        {
            Debug.LogError("[更新代码] 替换程序集失败：" + e.Message);
            return 0;
        }
    }

    /// <summary>
    /// 重载之后的兜底。编辑器刚启动时的那次编译，本工具还没加载，钩子接不到，加载进来的是空程序集。
    /// 这里补换一次并自动再重载，不用人工重开。
    /// </summary>
    /// <returns>是否又请求了一次重载。</returns>
    private static bool FixAfterReload()
    {
        const string key = "UpdateScripts.FixTries";
        int replaced = ReplaceAssemblies();
        if (replaced == 0)
        {
            SessionState.SetInt(key, 0);
            return false;
        }

        int tries = SessionState.GetInt(key, 0);
        if (tries >= 3)
        {
            Debug.LogError("[更新代码] 程序集连续 3 次没换成功，请点「更新代码」重试，或联系程序");
            return false;
        }

        SessionState.SetInt(key, tries + 1);
        Debug.Log($"[更新代码] 补换了 {replaced} 个程序集，自动重载一次");
        EditorUtility.RequestScriptReload();
        return true;
    }

    private static bool CopyIfDifferent(string from, string to)
    {
        if (File.Exists(to) && SameContent(from, to)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        File.Copy(from, to, true);
        return true;
    }

    private static bool SameContent(string a, string b)
    {
        var fa = new FileInfo(a);
        var fb = new FileInfo(b);
        if (fa.Length != fb.Length) return false;
        if (fa.Length == 0) return true;
        byte[] da = File.ReadAllBytes(a), db = File.ReadAllBytes(b);
        for (int i = 0; i < da.Length; i++)
            if (da[i] != db[i]) return false;
        return true;
    }

    #endregion

    #region 更新

    [MenuItem("Tools/更新代码")]
    public static void ExecuteUpdate()
    {
        EditorApplication.delayCall += () => RunUpdate(false);
    }

    /// <summary>批处理入口：Unity -batchmode -executeMethod UpdateScripts.BatchUpdate。不加 -quit，由这里退出。</summary>
    public static void BatchUpdate()
    {
        if (!RunUpdate(true))
        {
            EditorApplication.Exit(1);
            return;
        }

        if (s_SettingsChanged)
        {
            Debug.Log("[更新代码] 工程设置有变化，下次打开生效");
            EditorApplication.Exit(0);
            return;
        }

        // 接下来会编译、重载，重载后由 OnLoaded 接着等，全部安静下来再退出
        SessionState.SetBool(BatchKey, true);
        EditorApplication.update += BatchWait;
    }

    private const string BatchKey = "UpdateScripts.BatchPending";
    private static int s_BatchIdleFrames;

    private static void BatchWait()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            s_BatchIdleFrames = 0;
            return;
        }

        if (++s_BatchIdleFrames < 20) return;
        if (ReplaceAssemblies() > 0)
        {
            s_BatchIdleFrames = 0;
            EditorUtility.RequestScriptReload();
            return;
        }

        SessionState.SetBool(BatchKey, false);
        EditorApplication.Exit(0);
    }

    /// <param name="silent">不问"已是最新是否强制"，直接做。第一次打开和批处理用。</param>
    private static bool RunUpdate(bool silent)
    {
        if (s_IsUpdating) return false;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Tell("先停止运行再更新代码");
            return false;
        }

        s_IsUpdating = true;
        s_SettingsChanged = s_CodeChanged = false;
        bool firstTime = !File.Exists(AppliedFile);
        try
        {
            Progress("连接代码库…", 0.05f);
            string url = RemoteUrl();
            string remote = LsRemote(url);
            if (remote == null)
            {
                Tell($"代码库里还没有 {Branch} 分支。请程序先跑一次 dll 流水线。\n\n仓库：{url}");
                return false;
            }

            if (!silent && remote == AppliedSha() &&
                !EditorUtility.DisplayDialog(Title, "当前已是最新，无需更新。", "强制重做一遍", "好的"))
            {
                SetHasUpdate(false);
                return false;
            }

            if (remote != ClonedSha())
            {
                Progress("下载代码…", 0.15f);
                Clone(url);
            }

            Progress("更新文件…", 0.6f);
            ApplyFiles();
            EnsureLinks();

            Directory.CreateDirectory(StateDir);
            File.WriteAllText(AppliedFile, ClonedSha() + "\n" + ClonedSubject() + "\n");
            ReplaceAssemblies();
            SetHasUpdate(false);
            Debug.Log("[更新代码] 完成：" + ClonedSubject());
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Tell("更新失败，已还原到更新前的状态。\n\n" + e.Message + "\n\n详情看 Console，解决不了联系程序。");
            return false;
        }
        finally
        {
            s_IsUpdating = false;
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.Refresh();

        // 工程设置变了，编辑器内存里还是旧的，必须重开才生效。第一次取代码必然走这里
        if (s_SettingsChanged && !Application.isBatchMode)
        {
            if (!firstTime) Tell("这次更新改了工程设置，编辑器将自动重开。");
            EditorApplication.OpenProject(Directory.GetCurrentDirectory());
            return true;
        }

        // 壳有变化时 Unity 会自己编译，钩子在编译完替换；壳没变化（只改了函数内容）就直接重载
        if (!s_CodeChanged && !EditorApplication.isCompiling) EditorUtility.RequestScriptReload();
        return true;
    }

    private static string AppliedSha()
    {
        return File.Exists(AppliedFile) ? File.ReadLines(AppliedFile).FirstOrDefault() : null;
    }

    private static string AppliedSubject()
    {
        return File.Exists(AppliedFile) ? File.ReadLines(AppliedFile).Skip(1).FirstOrDefault() : null;
    }

    private static string ClonedSha()
    {
        if (!Directory.Exists(CloneDir + "/.git")) return null;
        return Git("rev-parse HEAD", CloneDir, out string sha) == 0 ? sha.Trim() : null;
    }

    private static string ClonedSubject()
    {
        return Git("log -1 --format=%s", CloneDir, out string s) == 0 ? s.Trim() : "";
    }

    private static void Clone(string url)
    {
        DeleteDirectory(CloneTempDir);
        // 每次都重新浅克隆：dll 分支永远只有一个提交，重克隆比增量拉取简单，也不会越攒越大
        int code = Git($"-c core.longpaths=true -c core.autocrlf=false clone --depth 1 --single-branch --branch {Branch} --no-tags \"{url}\" \"{CloneTempDir}\"",
                       ".", out string output, "下载代码…", 0.15f, 0.55f);
        if (code != 0)
        {
            DeleteDirectory(CloneTempDir);
            throw new Exception("下载代码失败（网络或权限问题）：\n" + Tail(output));
        }

        // 下载成功才替换旧的，断网不会把现有的弄坏。
        // 刚克隆完的目录常被杀毒软件或 git 的后台进程短暂占用，改名会被拒绝，等一下重试
        Retry(() =>
        {
            DeleteDirectory(CloneDir);
            Directory.Move(CloneTempDir, CloneDir);
        });
    }

    private static void Retry(Action action)
    {
        for (int i = 0;; i++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && i < 20)
            {
                System.Threading.Thread.Sleep(500);
            }
        }
    }

    #endregion

    #region 镜像文件

    private class Op
    {
        public string From; // 为空表示删除
        public string To;
    }

    /// <summary>
    /// 把 Library/RuntimeDll/Files 镜像进工程。只写有变化的文件，没变的不碰，这样 Unity 只重编真正变了的程序集。
    /// 先算出全部改动、备份会被覆盖或删除的文件，再动手；中途出错就按备份还原。
    /// </summary>
    private static void ApplyFiles()
    {
        string src = CloneDir + "/Files";
        if (!Directory.Exists(src + "/Assets")) throw new Exception("代码包不完整：缺少 Files/Assets");

        var ops = new List<Op>();
        var roots = new List<string>();

        // Assets：按顶层条目镜像，条目内多出来的文件删掉
        foreach (string entry in Directory.GetFileSystemEntries(src + "/Assets"))
        {
            string name = Path.GetFileName(entry);
            if (name == ".DS_Store" || IsProtected(name)) continue;
            roots.Add(name);
            if (Directory.Exists(entry)) PlanMirror(entry, "Assets/" + name, ops, true);
            else PlanFile(entry, "Assets/" + name, ops);
        }

        // 上次有、这次没有的顶层条目：主工程删掉了，这边也删
        if (File.Exists(RootsFile))
        {
            foreach (string old in File.ReadAllLines(RootsFile))
            {
                if (old.Length == 0 || roots.Contains(old) || IsProtected(old)) continue;
                string path = "Assets/" + old;
                if (Directory.Exists(path))
                    ops.AddRange(Directory.GetFiles(path, "*", SearchOption.AllDirectories).Select(f => new Op { To = Normalize(f) }));
                else if (File.Exists(path))
                    ops.Add(new Op { To = path });
            }
        }

        int assetOps = ops.Count;

        // 工程设置：只覆盖不删除。Packages 不在代码包里，它归本仓库主分支管，由程序同步
        if (Directory.Exists(src + "/ProjectSettings")) PlanMirror(src + "/ProjectSettings", "ProjectSettings", ops, false);

        s_SettingsChanged = ops.Count > assetOps;
        s_CodeChanged = ops.Take(assetOps).Any(o => s_CompileExtensions.Contains(Path.GetExtension(o.To)));
        Debug.Log($"[更新代码] 文件改动 {ops.Count} 处（工程设置 {ops.Count - assetOps} 处）");

        Execute(ops);

        Directory.CreateDirectory(StateDir);
        File.WriteAllLines(RootsFile, roots);
    }

    // 这些文件增删改，Unity 会自己触发编译和重载
    private static readonly string[] s_CompileExtensions = { ".cs", ".asmdef", ".asmref", ".rsp", ".dll" };

    private static bool IsProtected(string topName)
    {
        string name = topName.EndsWith(".meta") ? topName.Substring(0, topName.Length - 5) : topName;
        if (s_Protected.Contains(name)) return true;
        // 联接目录本身不镜像（它的 .meta 要镜像）
        return !topName.EndsWith(".meta") && s_Links.Any(l => l[0] == "Assets/" + name);
    }

    private static void PlanMirror(string from, string to, List<Op> ops, bool deleteExtra)
    {
        var wanted = new HashSet<string>();
        foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == ".DS_Store") continue;
            string rel = Normalize(file.Substring(from.Length + 1));
            wanted.Add(rel);
            PlanFile(file, to + "/" + rel, ops);
        }

        if (!deleteExtra || !Directory.Exists(to)) return;
        foreach (string file in Directory.GetFiles(to, "*", SearchOption.AllDirectories))
        {
            string rel = Normalize(file.Substring(to.Length + 1));
            if (!wanted.Contains(rel) && Path.GetFileName(file) != ".DS_Store") ops.Add(new Op { To = to + "/" + rel });
        }
    }

    private static void PlanFile(string from, string to, List<Op> ops)
    {
        if (File.Exists(to) && SameContent(from, to)) return;
        ops.Add(new Op { From = from, To = to });
    }

    private static void Execute(List<Op> ops)
    {
        DeleteDirectory(BackupDir);
        var added = new List<string>();
        try
        {
            for (int i = 0; i < ops.Count; i++)
            {
                Op op = ops[i];
                if (i % 50 == 0) Progress($"更新文件… {i}/{ops.Count}", 0.6f + 0.35f * i / ops.Count);

                if (File.Exists(op.To))
                {
                    string backup = BackupDir + "/" + op.To;
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    File.Copy(op.To, backup, true);
                }
                else
                {
                    added.Add(op.To);
                }

                if (op.From == null)
                {
                    File.SetAttributes(op.To, FileAttributes.Normal);
                    File.Delete(op.To);
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(op.To));
                    File.Copy(op.From, op.To, true);
                }
            }
        }
        catch
        {
            foreach (string path in added)
                if (File.Exists(path)) File.Delete(path);
            if (Directory.Exists(BackupDir))
            {
                foreach (string backup in Directory.GetFiles(BackupDir, "*", SearchOption.AllDirectories))
                {
                    string target = Normalize(backup.Substring(BackupDir.Length + 1));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.Copy(backup, target, true);
                }

                DeleteDirectory(BackupDir);
            }

            throw;
        }

        DeleteDirectory(BackupDir);

        // 删完文件后留下的空目录一并清掉（它们的 .meta 已经在上面删了）
        foreach (string dir in ops.Where(o => o.From == null).Select(o => Path.GetDirectoryName(o.To)).Distinct()
                                  .OrderByDescending(d => d.Length))
        {
            string d = dir;
            while (!string.IsNullOrEmpty(d) && d.Replace('\\', '/').Contains("/") && Directory.Exists(d) &&
                   !Directory.EnumerateFileSystemEntries(d).Any())
            {
                Directory.Delete(d);
                d = Path.GetDirectoryName(d);
            }
        }
    }

    /// <summary>配置表数据在 Res 仓的 Configs 里，联接进来，改了表马上能在这个工程里跑。</summary>
    private static void EnsureLinks()
    {
        string resRoot = ResRoot();
        foreach (string[] link in s_Links)
        {
            string at = link[0];
            string target = Path.GetFullPath(Path.Combine(resRoot, link[1]));
            if (Directory.Exists(at) || !Directory.Exists(target)) continue;

            int code;
            string output;
            if (Application.platform == RuntimePlatform.WindowsEditor)
                code = Run("cmd.exe", $"/c mklink /J \"{at.Replace('/', '\\')}\" \"{target}\"", ".", out output);
            else
                code = Run("ln", $"-s \"{target}\" \"{at}\"", ".", out output);
            if (code != 0) Debug.LogWarning($"[更新代码] 没建成联接 {at} -> {target}：{output}");
        }
    }

    #endregion

    #region 远端检查

    private static void Tick()
    {
        if (s_CheckProcess != null)
        {
            if (!s_CheckProcess.HasExited) return;
            s_CheckProcess.WaitForExit(); // 等异步输出收完
            string sha = s_CheckProcess.ExitCode == 0 ? FirstToken(s_CheckOutput.ToString()) : null;
            s_CheckProcess.Dispose();
            s_CheckProcess = null;
            if (sha != null) SetHasUpdate(sha != AppliedSha());
            return;
        }

        if (!AutoCheck || s_IsUpdating || Application.isBatchMode || EditorApplication.isCompiling ||
            EditorApplication.isPlayingOrWillChangePlaymode || DateTime.Now < s_NextCheck ||
            !UnityEditorInternal.InternalEditorUtility.isApplicationActive || !File.Exists(AppliedFile))
        {
            return;
        }

        s_NextCheck = DateTime.Now.AddSeconds(CheckInterval);
        try
        {
            // 只问远端分支指向哪个提交，一次网络请求，不下载任何东西
            s_CheckOutput.Length = 0;
            s_CheckProcess = Start("git", $"ls-remote \"{RemoteUrl()}\" refs/heads/{Branch}", ".");
            s_CheckProcess.OutputDataReceived += (_, a) => { if (a.Data != null) lock (s_CheckOutput) s_CheckOutput.AppendLine(a.Data); };
            s_CheckProcess.ErrorDataReceived += (_, a) => { };
            s_CheckProcess.BeginOutputReadLine();
            s_CheckProcess.BeginErrorReadLine();
        }
        catch (Exception)
        {
            s_CheckProcess = null; // 没装 git 或取不到地址：不反复报错，点按钮时再提示
            s_NextCheck = DateTime.Now.AddMinutes(10);
        }
    }

    private static void SetHasUpdate(bool value)
    {
        if (s_HasUpdate == value) return;
        s_HasUpdate = value;
        RefreshToolbarElement();
    }

    /// <summary>远端 dll 分支指向的提交；分支不存在返回 null；连不上抛异常。</summary>
    private static string LsRemote(string url)
    {
        int code = Git($"ls-remote \"{url}\" refs/heads/{Branch}", ".", out string output, "连接代码库…", 0.05f, 0.15f);
        if (code != 0) throw new Exception("连不上代码库（网络或权限问题）：\n" + Tail(output));
        return FirstToken(output);
    }

    private static string FirstToken(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            string t = line.Trim();
            if (t.Length >= 40 && t.Contains("refs/heads/" + Branch)) return t.Substring(0, 40);
        }

        return null;
    }

    private static string ResRoot()
    {
        // 美术工程是 Res 仓里的一个子目录
        return Path.GetFullPath("..");
    }

    private static string RemoteUrl()
    {
        if (File.Exists(RemoteFile))
        {
            string custom = File.ReadAllText(RemoteFile).Trim();
            if (custom.Length > 0) return custom;
        }

        if (Git("remote get-url origin", ResRoot(), out string url) != 0 || url.Trim().Length == 0)
            throw new Exception("取不到代码库地址。这个工程要放在 Res 仓里用（git clone 下来的目录），并且电脑上装了 git");
        return url.Trim();
    }

    #endregion

    #region 进程与杂项

    private static Process Start(string file, string args, string cwd)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            WorkingDirectory       = cwd,
            RedirectStandardOutput = true,
            RedirectStandardError  = true,
            UseShellExecute        = false,
            CreateNoWindow         = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding  = Encoding.UTF8,
        };
        // 不许 git 停下来等人输密码或确认主机指纹：后台检查时没人看得见，会一直卡着
        psi.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GIT_SSH_COMMAND")))
            psi.EnvironmentVariables["GIT_SSH_COMMAND"] = "ssh -o BatchMode=yes";
        return Process.Start(psi);
    }

    private static int Git(string args, string cwd, out string output, string progress = null, float from = 0f, float to = 0f)
    {
        return Run("git", args, cwd, out output, progress, from, to);
    }

    private static int Run(string file, string args, string cwd, out string output, string progress = null, float from = 0f, float to = 0f)
    {
        var sb = new StringBuilder();
        using (Process p = Start(file, args, cwd))
        {
            p.OutputDataReceived += (_, a) => { if (a.Data != null) lock (sb) sb.AppendLine(a.Data); };
            p.ErrorDataReceived += (_, a) => { if (a.Data != null) lock (sb) sb.AppendLine(a.Data); };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            DateTime begin = DateTime.Now;
            while (!p.WaitForExit(100))
            {
                if (progress == null) continue;
                // 没有可靠的百分比，按时间慢慢走，让人看得出没卡死
                float t = Mathf.Clamp01((float)(DateTime.Now - begin).TotalSeconds / 60f);
                if (EditorUtility.DisplayCancelableProgressBar(Title, progress, Mathf.Lerp(from, to, t)))
                {
                    try { p.Kill(); } catch { /* 已经退出 */ }
                    throw new OperationCanceledException("已取消");
                }
            }

            p.WaitForExit();
            lock (sb) output = sb.ToString();
            return p.ExitCode;
        }
    }

    private static void Progress(string text, float value)
    {
        EditorUtility.DisplayProgressBar(Title, text, value);
    }

    private static void Tell(string message)
    {
        if (Application.isBatchMode) Debug.Log("[更新代码] " + message);
        else EditorUtility.DisplayDialog(Title, message, "好的");
    }

    private static string Tail(string text)
    {
        string[] lines = text.Trim().Split('\n');
        return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 6)));
    }

    private static string Normalize(string path)
    {
        return path.Replace('\\', '/');
    }

    private static void DeleteDirectory(string dir)
    {
        if (!Directory.Exists(dir)) return;
        // .git 里的对象文件是只读的，Windows 上要先去掉只读才删得掉
        foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(dir, true);
    }

    #endregion

    #region 工具栏

    private static string VersionText()
    {
        string subject = AppliedSubject();
        return string.IsNullOrEmpty(subject) ? "还没取过代码" : subject;
    }

#if UNITY_6000_3_OR_NEWER
    // Unity 6000.3 起主工具栏走官方 API
    private const string kToolbarElementPath = "Dragon/更新代码";

    [MainToolbarElement(kToolbarElementPath, defaultDockPosition = MainToolbarDockPosition.Right)]
    public static MainToolbarElement CreateUpdateDropdown()
    {
        string text = s_HasUpdate ? "更新代码 ●" : "更新代码";
        string tooltip = s_HasUpdate ? "代码有更新，点击操作" : "当前代码：" + VersionText();
        var content = new MainToolbarContent(text, null, tooltip);
        return new MainToolbarDropdown(content, ShowUpdateMenu);
    }

    private static void ShowUpdateMenu(Rect buttonRect)
    {
        var menu = new GenericMenu();
        bool busy = s_IsUpdating || EditorApplication.isPlayingOrWillChangePlaymode;
        if (busy)
            menu.AddDisabledItem(new GUIContent("立即更新"));
        else
            menu.AddItem(new GUIContent("立即更新"), false, ExecuteUpdate);
        menu.AddItem(new GUIContent("自动检查更新"), AutoCheck, () => { AutoCheck = !AutoCheck; });
        menu.AddSeparator("");
        menu.AddDisabledItem(new GUIContent("当前：" + VersionText().Replace("/", "∕")));
        menu.DropDown(buttonRect);
    }

    /// <summary>红点状态变化时刷新工具栏元素。</summary>
    private static void RefreshToolbarElement()
    {
        try { MainToolbar.Refresh(kToolbarElementPath); }
        catch { /* 工具栏可能还没就绪 */ }
    }

    // 自愈注入：
    // 主工具栏只在窗口建立时枚举一次 [MainToolbarElement]。工程第一次打开时工具栏先于脚本编译建立，
    // 那一刻本程序集还不存在，按钮永远不会出现，之后重载也不会补建。
    // 所以每次重载后检查一遍，缺了就按官方初始化的同一套流程用反射补上。
    private static int s_EnsureRetry;

    private static void EnsureToolbarOverlay()
    {
        if (Application.isBatchMode) return;
        try
        {
            if (EnsureToolbarOverlayOnce())
                return;
        }
        catch { return; /* 后续 Unity 版本内部结构变了：放弃自愈，官方路径仍可能生效 */ }

        if (++s_EnsureRetry <= 20)
            EditorApplication.delayCall += EnsureToolbarOverlay; // 工具栏窗口还没就绪，稍后重试
    }

    /// <returns>true=已存在或补上了；false=窗口没就绪，要重试。</returns>
    private static bool EnsureToolbarOverlayOnce()
    {
        const BindingFlags kAll = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var editorAsm = typeof(Editor).Assembly;
        var mtType = editorAsm.GetType("UnityEditor.Toolbars.MainToolbar");
        if (mtType == null) return true;

        var tryGet = mtType.GetMethod("TryGetOverlay", kAll);
        var getArgs = new object[] { kToolbarElementPath, null };
        var existsProp = mtType.GetProperty("windowExists", kAll);
        if (existsProp == null || !(bool)existsProp.GetValue(null)) return false;
        if ((bool)tryGet.Invoke(null, getArgs))
        {
            // 已有布局下新出现的第三方按钮默认是隐藏的，美术不会知道要去菜单里手动打开。
            // 每台机器第一次强制显示，之后尊重用户自己的显隐选择。
            EnsureDisplayedFirstTime(getArgs[1]);
            return true;
        }

        var window = mtType.GetProperty("window", kAll).GetValue(null);
        var canvas = window.GetType().GetProperty("overlayCanvas", kAll).GetValue(window);
        var method = typeof(UpdateScripts).GetMethod(nameof(CreateUpdateDropdown), kAll);

        var ovType = editorAsm.GetType("UnityEditor.Overlays.MainToolbarOverlay");
        var overlay = Activator.CreateInstance(ovType, true);
        ovType.GetProperty("createElementMethod", kAll).SetValue(overlay, method);

        var oaType = editorAsm.GetType("UnityEditor.Overlays.OverlayAttribute");
        var oa = Activator.CreateInstance(oaType);
        Func<string, object> attr = p => oaType.GetProperty(p, kAll).GetValue(oa);
        ovType.GetMethod("Initialize", kAll, null,
                new[] { typeof(string), typeof(string), typeof(string), typeof(Vector2), typeof(Vector2), typeof(Vector2), typeof(int), typeof(string) }, null)
            .Invoke(overlay, new[] { kToolbarElementPath, kToolbarElementPath, "更新代码", attr("defaultSize"), attr("minSize"), attr("maxSize"), attr("priority"), attr("group") });

        var overlayBase = editorAsm.GetType("UnityEditor.Overlays.Overlay");
        canvas.GetType().GetMethod("AddOverlay", kAll, null, new[] { overlayBase, typeof(bool) }, null)
            .Invoke(canvas, new[] { overlay, (object)false });
        var saveData = canvas.GetType().GetMethod("FindSaveData", kAll).Invoke(canvas, new[] { overlay });
        canvas.GetType().GetMethod("RestoreOverlay", kAll).Invoke(canvas, new[] { overlay, saveData });

        EnsureDisplayedFirstTime(overlay);
        return true;
    }

    private static void EnsureDisplayedFirstTime(object overlay)
    {
        if (overlay == null) return;
        string key = "Dragon.UpdateScripts.ToolbarShown." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(key, false)) return;
        overlay.GetType().GetProperty("displayed")?.SetValue(overlay, true);
        EditorPrefs.SetBool(key, true);
    }
#else
    // 旧版 Unity 没有官方主工具栏 API，用菜单 Tools/更新代码
    private static void RefreshToolbarElement() { }
#endif

    #endregion
}
