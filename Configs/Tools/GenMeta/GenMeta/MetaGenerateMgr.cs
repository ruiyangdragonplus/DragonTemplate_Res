using System.Text.Json;
using Tools;

namespace ProtoGenerator
{
    [Serializable]
    public class MetaData
    {
        public string filePath  { get; set; }
        public string guid  { get; set; }
    }
    
    public static class MetaGenerateMgr
    {
        private static string FolderMeta = "FolderMeta.txt";
        
        private static Dictionary<string, string> FileMetaType = new Dictionary<string, string>()
        {
            {"cs",   "CSharpFileMeta.txt"},
            {"json", "TextualMeta.txt"}
        };

        private static string _seekPath = "../";            //Shell 运行
        //private static string _seekPath = "../../../";    //IDE 运行
        
        private static string _cacheFileRoot = $"{_seekPath}GenMeta/Unity/Cache";
        private static string _cacheFileName = "MetaCache.json";
        
        private static string _metaTemplateRoot = $"{_seekPath}GenMeta/Unity/MetaTemplate";
        private static string _metaFileRoot = "";

        private static List<MetaData> MetaDatas = new List<MetaData>();

        public static void LoadCache()
        {
            if (File.Exists($"{_cacheFileRoot}/{_cacheFileName}"))
            {
                string metaCache = File.ReadAllText($"{_cacheFileRoot}/{_cacheFileName}");
                MetaDatas = JsonSerializer.Deserialize<List<MetaData>>(metaCache);
            }
        }

        public static void SaveCache()
        {
            if (!Directory.Exists(_cacheFileRoot))
            {
                Directory.CreateDirectory(_cacheFileRoot);
            }
            string metaCache = JsonSerializer.Serialize(MetaDatas, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText($"{_cacheFileRoot}/{_cacheFileName}", metaCache);
        }

        public static void Generate(string folder)
        {
            List<string> folders = new List<string>();
            QuickTool.GetFolders(folder, folders, true);
            foreach (var p in folders)
            {
                string parentPath = Path.GetFullPath(_seekPath);
                string relativePath = p.Substring(parentPath.Length, p.Length - parentPath.Length);
                string metaFileData = File.ReadAllText($"{_metaTemplateRoot}/{FolderMeta}");
                string guid = SyncMeta(relativePath);
                File.WriteAllText($"{p}.meta", metaFileData.Replace("_replace_guid_", guid));
            }

            List<string> files = new List<string>();
            QuickTool.GetFiles(folder, files, true);
            foreach (var file in files)
            {
                string parentPath = Path.GetFullPath(_seekPath);
                string relativePath = file.Substring(parentPath.Length, file.Length - parentPath.Length);
                int index = file.LastIndexOf(".");
                string suffix = file.Substring(index + 1, file.Length - index - 1);
                if (FileMetaType.ContainsKey(suffix))
                {
                    string metaFileData = File.ReadAllText($"{_metaTemplateRoot}/{FileMetaType[suffix]}");
                    string guid = SyncMeta(relativePath);
                    File.WriteAllText($"{file}.meta", metaFileData.Replace("_replace_guid_", guid));
                }
            }
        }

        private static string SyncMeta(string filePath)
        {
            string value = "";
            MetaData metaData = MetaDatas.Find(x => x.filePath.Equals(filePath));
            if (null == metaData)
            {
                string guid = System.Guid.NewGuid().ToString().Replace("-", "").ToLower();
                MetaDatas.Add(new MetaData()
                {
                    filePath = filePath,
                    guid = guid
                });
                value = guid;
            }
            else
            {
                value = metaData.guid;
            }
            return value;
        }
    }
}

