using Tools;

namespace GenMeta;
using ProtoGenerator;
public static class GenMeta
{
    public static void Gen()
    {
        string currentDirectory = Directory.GetCurrentDirectory();
        //Console.WriteLine($"Current Directory: {currentDirectory}");

        string code_path = currentDirectory + "/../../Output/client/code";
        string data_path = currentDirectory + "/../../Output/client/data";
        //string data_path = "/Users/dragonplus/Documents/GitHub/CardRPG/Configs/Output/client/data";

        //处理Unity的Meta
        MetaGenerateMgr.LoadCache();
        MetaGenerateMgr.Generate(code_path);
        MetaGenerateMgr.Generate(data_path);
        MetaGenerateMgr.SaveCache();
        
        Dictionary<string, string> jsonDic = new Dictionary<string, string>();
        string[]                   jsons   = Directory.GetFiles(data_path, "*.json");
        for (int i = 0; i < jsons.Length; i++)
        {
            string fileName = Path.GetFileName(jsons[i]);
            jsonDic.Add(fileName, jsons[i]);
        }
        
        string[] metas = Directory.GetFiles(data_path, "*.meta");
        for (int i = 0; i < metas.Length; i++)
        {
            string fileName = Path.GetFileNameWithoutExtension(metas[i]);
            if (!jsonDic.ContainsKey(fileName))
            {
                File.Delete(metas[i]);
            }
        }
    }
}