using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Tools
{
    public static class QuickTool
    {
        private static MD5 md5;

        private static MD5 Md5Instance
        {
            get
            {
                if (md5 == null)
                    md5 = new MD5CryptoServiceProvider();
                return md5;
            }
        }

        public static string Md5String(string source)
        {
            return Md5Bytes(Encoding.UTF8.GetBytes(source));
        }

        public static string Md5Bytes(byte[] inputs)
        {
            byte[] result = Md5Instance.ComputeHash(inputs);
            string md5str = string.Empty;
            md5str = System.BitConverter.ToString(result).Replace("-", string.Empty).ToLower();
            return md5str;
        }

        public static bool CheckDirectory(string url, bool delete = true)
        {
            try
            {
                if (Directory.Exists(url))
                {
                    if (delete)
                    {
                        Directory.Delete(url, true);
                        Directory.CreateDirectory(url);
                    }
                }
                else
                {
                    Directory.CreateDirectory(url);
                }

                return true;
            }
            catch (Exception e)
            {
                return false;
            }
        }
        
        public static void GetFolders(string folder, List<string> folders, bool recurs)
        {
            foreach (var p in Directory.GetDirectories(folder))
            {
                folders.Add(p);
                if (recurs)
                {
                    GetFolders(p, folders, recurs);
                }
            }
        }
        
        public static void GetFiles(string folder, List<string> files, bool recurs)
        {
            foreach (var p in Directory.GetFiles(folder))
            {
                files.Add(p);
            }

            if (recurs)
            {
                foreach (var p in Directory.GetDirectories(folder))
                {
                    GetFiles(p, files, recurs);
                }
            }
        }

        public static string ConvertToRelativePath(string projectPath, string systemPath)
        {
            Uri projectUri = new Uri(Path.GetFullPath(projectPath));
            Uri systemUri = new Uri(Path.GetFullPath(systemPath));
            Uri relativeUri = projectUri.MakeRelativeUri(systemUri);
            string relativePath = Uri.UnescapeDataString(relativeUri.ToString());
            relativePath = relativePath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
            return relativePath;
        }

        public static bool IsWindows()
        {
            var platform = Environment.OSVersion.Platform;
            return platform == PlatformID.Win32NT || platform == PlatformID.Win32S ||
                   platform == PlatformID.Win32Windows || platform == PlatformID.WinCE;
        }
    }
}