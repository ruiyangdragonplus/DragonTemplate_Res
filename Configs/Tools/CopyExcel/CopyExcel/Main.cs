using OfficeOpenXml;

namespace CopyExcel;

public static class Main
{
    public static void CopyExcel()
    {
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

        string currentDirectory = Directory.GetCurrentDirectory();
        //Console.WriteLine($"Current Directory: {currentDirectory}");

        // string data_path = "/Users/dragonplus/Documents/GitHub/CardRPG/Configs/Input/Datas/Localization";
        string data_path  = currentDirectory + "/../../Input/Datas/Localization/";

        string[] temp = Directory.GetFiles(data_path, "*.xlsx");

        List<string> list = new List<string>(temp);
        list.Sort();

        for (int i = 0; i < list.Count; i++)
        {
            string   fileName    = Path.GetFileNameWithoutExtension(list[i]);
            if (fileName.Contains("~"))
            {
                Console.WriteLine($"skip: {fileName}");
                continue;
            }
            // if (!fileName.Contains("20_Realm"))
            // {
            //     continue;
            // }
            Console.WriteLine($"check: {fileName}");
            string[] nameStrings = fileName.Split("_");
            if (nameStrings.Length < 2)
            {
                continue;
            }
            FileInfo fileInfo = new FileInfo(list[i]);
            using (var package = new ExcelPackage(fileInfo))
            {
                //同步
                Copy(package, fileName);
            }
            //break;
        }
    }

    private static void Copy(ExcelPackage package, string fileName)
    {
        bool change    = false;
        var  worksheet = package.Workbook.Worksheets[0];
        int  row       = worksheet.Dimension.End.Row;
        int  col       = worksheet.Dimension.End.Column;
        int  count     = package.Workbook.Worksheets.Count;
        for (int i = 1; i <= col - 4; i++)
        {
            if (i >= count)
            {
                continue;
            }
            var tempSheet = package.Workbook.Worksheets[i];
            for (int j = 5; j <= row; j++)
            {
                {
                    var t_cell = tempSheet.Cells["D" + j];

                    var cell = worksheet.Cells[j, i + 4];

                    if (cell.Text != t_cell.Text)
                    {
                        change       = true;
                        t_cell.Value = cell.Value;
                    }
                    
                    if(cell.Value != null)
                    {
                        var t_cellB = tempSheet.Cells["B" + j];

                        var cellB = worksheet.Cells["B" + j];

                        if (cellB.Text != t_cellB.Text)
                        {
                            change        = true;
                            t_cellB.Value = cellB.Value;
                        }
                    }
                    // else
                    // {
                    //     var t_cellB = tempSheet.Cells["B" + j];
                    //     if (t_cellB.Value != null)
                    //     {
                    //         change = true;
                    //         t_cellB.Clear();
                    //     }
                    // }
                }
                
                // {
                //     var t_cell = tempSheet.Cells["C" + j];
                //     if (t_cell.Value != null)
                //     {
                //         change = true;
                //         t_cell.Clear();
                //     }
                // }
            }

            var tempRow = tempSheet.Dimension.End.Row;
            if (tempRow > row)
            {
                for (int j = row + 1; j <= tempRow; j++)
                {
                    {
                        var t_cell = tempSheet.Cells["D" + j];
                        if (t_cell.Value != null)
                        {
                            change = true;
                            t_cell.Clear();
                        }
                    }
                    {
                        var t_cell = tempSheet.Cells["B" + j];
                        if (t_cell.Value != null)
                        {
                            change = true;
                            t_cell.Clear();
                        }
                    }
                }
            }
        }
        
        if (change)
        {
            // 保存修改到文件
            package.Save();
            Console.WriteLine($"copy: {fileName}");
        }
    }
}