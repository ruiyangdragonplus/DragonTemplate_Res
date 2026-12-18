using System.Diagnostics;

namespace Tools;

public class ShellScriptExecutor
{
    public static string ExecuteShellScript(string scriptPath, string arguments = "")
    {
        try
        {
            // 创建一个 ProcessStartInfo 对象来设置进程启动的相关信息
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "bash", // 这里使用 bash 作为 Shell
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                Arguments = $"-c \"{scriptPath} {arguments}\""
            };

            // 创建进程对象并启动
            using (Process process = new Process { StartInfo = startInfo })
            {
                process.Start();

                // 读取输出和错误流
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();

                process.WaitForExit();

                // 检查是否有错误，有则抛出异常
                if (!string.IsNullOrEmpty(error))
                {
                    throw new InvalidOperationException($"Shell脚本执行出错：{error}");
                }

                return output;
            }
        }
        catch (Exception ex)
        {
            return $"发生异常：{ex.Message}";
        }
    }
}