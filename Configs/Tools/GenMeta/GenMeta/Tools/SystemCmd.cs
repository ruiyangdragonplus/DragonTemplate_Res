using System.Diagnostics;
namespace SheetCoder.Tools;
public class SystemCmd
{
    public static void Exe(string command)
    {
        try
        {
            DPLog.DBG($"Exe bash {command}");
            // 创建 ProcessStartInfo 对象
            ProcessStartInfo processStartInfo = new ProcessStartInfo
            {
                FileName = "/bin/bash",
                Arguments = $"-c \"{command}\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // 创建并启动进程
            using (Process process = new Process { StartInfo = processStartInfo })
            {
                process.Start();
                process.WaitForExit();
            }
        }
        catch (Exception ex)
        {
            DPLog.DBG($"error：{ex.Message}");
        }
    }
}