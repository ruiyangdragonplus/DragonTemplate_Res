
public class Main
{
    public static void merge()
    {
        string currentDirectory = Directory.GetCurrentDirectory();
        //Console.WriteLine($"Current Directory: {currentDirectory}");
        string path = currentDirectory + "/../../Input/Datas/Localization";
        string define_path = currentDirectory + "/../../Input/Defines/Localization.xml";
        var list = Directory.GetFiles(path);
        List<string> lines = new List<string>();
        lines.Add("<!--代码自动收集生成,请勿修改-->");
        lines.Add("<module>");
        lines.Add("    <refgroup name=\"Tbi18n\" ref=\"zh_CN,en_US\"/>");
        lines.Add("");
        lines.Add("    <bean name=\"TextKV\" comment=\"多语言文本\">");
        lines.Add("        <var name=\"id\" type=\"int\" />");
        lines.Add("        <var name=\"text\" type=\"string#escape=1\" />");
        lines.Add("    </bean>\n");

        // string temp = "zh_CN@Localization/Localization1.xlsx,zh_CN@Localization/Localization2.xlsx";
        string temp = "";
        for (int i = 0; i < list.Length; i++)
        {
            var name = Path.GetFileName(list[i]);
            if(name.StartsWith("."))
                continue;
            if(name.StartsWith("~"))
                continue;
            temp += "zh_CN@Localization/" + name;
            if (i < (list.Length - 1))
            {
                temp += ",";
            }
        }

        string zh_CN = $"    <table name=\"zh_CN\" value=\"TextKV\" input=\"{temp}\" group=\"c\" tags=\"Localization\" output=\"zh_CN\"/>";
        lines.Add(zh_CN);
        
        List<string> lan = new List<string>(){"en_US","de_DE","fr_FR","ko_KR","ja_JP","es_ES"};
        for (int i = 0; i < lan.Count; i++)
        {
            string t_lan = zh_CN.Replace("zh_CN", lan[i]);
            lines.Add(t_lan);
        }
        
        lines.Add("");
        lines.Add("</module>");
        
        File.WriteAllLines(define_path, lines);
    }
}