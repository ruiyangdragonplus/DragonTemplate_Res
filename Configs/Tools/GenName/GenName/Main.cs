using System.Security;
using System.Text;
using OfficeOpenXml;

namespace GenName
{

    public static class Main
    {
        /// <summary>
        /// 
        /// </summary>
        public static void GenName()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            string currentDirectory = Directory.GetCurrentDirectory();
            //Console.WriteLine($"Current Directory: {currentDirectory}");

            string data_path = currentDirectory + "/../../Input/Datas/Localization/";
            string write_path = currentDirectory + "/../../Output/client/GenName/";

            string[] temp = Directory.GetFiles(data_path, "*.xlsx");

            List<string> list = new List<string>(temp);
            list.Sort();

            // Stopwatch stopwatch = new Stopwatch();
            // stopwatch.Start();

            for (int i = 0; i < list.Count; i++)
            {
                string path = Path.GetFullPath(list[i]);
                Console.WriteLine($"path: {path}");
                string fileName = Path.GetFileNameWithoutExtension(list[i]);
                if (fileName.Contains("~"))
                {
                    Console.WriteLine($"skip: {fileName}");
                    continue;
                }
                string[] nameStrings = fileName.Split("_");
                if (nameStrings.Length < 2)
                {
                    continue;
                }
                StringBuilder stringBuilder = new StringBuilder();
                stringBuilder.AppendLine("namespace Config");
                stringBuilder.AppendLine("{");
                stringBuilder.AppendLine("    public static partial class LocalizationKey");
                stringBuilder.AppendLine("    {");
                stringBuilder.AppendLine("        public static class " + nameStrings[1]);
                stringBuilder.AppendLine("        {");

                // Console.WriteLine($"path: {path},>>1: {stopwatch.ElapsedMilliseconds}");
                using (var stream = File.OpenRead(list[i]))
                using (var package = new ExcelPackage(stream))
                {
                    // 获取第一个工作表
                    var worksheet = package.Workbook.Worksheets[0];

                    // 获取工作表的维度
                    int totalRows = worksheet.Dimension.End.Row;
                    //int totalCols = worksheet.Dimension.End.Column;

                    // Console.WriteLine($"{totalRows},{totalCols}");
                    // Console.WriteLine("--------------------------------");
                    for (int row = 4; row <= totalRows; row++)
                    {
                        // Console.WriteLine($"path: {path},>>2: {stopwatch.ElapsedMilliseconds}");
                        var key = worksheet.Cells[row, 3];
                        if (key.Value != null)
                        {
                            var id = worksheet.Cells[row, 2];
                            if (id.Value != null)
                            {
                                stringBuilder.AppendLine($"            /// <summary>");
                                var desc = worksheet.Cells[row, 5];
                                if (desc.Value != null)
                                {
                                    // 合并多个Replace操作（示例）
                                    var sanitizedDesc = SecurityElement.Escape(desc.Text)
                                            ?.Replace("\r\n", "\n            /// ")
                                            .Replace("\n", "\n            /// ");

                                    stringBuilder.AppendLine($"            /// {sanitizedDesc}");
                                }
                                else
                                {
                                    stringBuilder.AppendLine("            ///");
                                }
                                stringBuilder.AppendLine($"            /// </summary>");
                                stringBuilder.AppendLine($"            public static readonly int {key.Text.ToLower()} = {id.Text};");
                            }
                        }
                    }
                }
                stringBuilder.AppendLine("        }");
                stringBuilder.AppendLine("    }");
                stringBuilder.AppendLine("}");
                // Console.WriteLine(stringBuilder.ToString());
                // Console.WriteLine($"path: {path},>>3: {stopwatch.ElapsedMilliseconds}");
                CreateFile(write_path, nameStrings[1], stringBuilder);
                // Console.WriteLine($"path: {path},>>4: {stopwatch.ElapsedMilliseconds}");
            }
        }

        private static void CreateFile(string path, string fileName, StringBuilder stringBuilder)
        {
            string target = path + fileName + ".cs";
            // 使用 StreamWriter 创建并写入文件
            using (StreamWriter writer = new StreamWriter(target))
            {
                writer.Write(stringBuilder);
            }

            // File.WriteAllText(target, stringBuilder.ToString());
        }
    }
}