# Excel文件下载工具使用说明

## 功能概述
本工具是一个基于Node.js的Excel文件下载器，支持从Google表格批量下载Excel文件。工具包含跨平台的调用脚本和统一的Node.js核心程序。

## 项目结构
```
dragon-sheet2excel/
├── config.json           # JSON格式配置文件
├── downloader.js         # Node.js主程序
├── package.json          # Node.js项目配置
├── download_excel.bat    # Windows调用脚本
├── download_excel.sh     # Linux/Mac调用脚本
└── README.md            # 使用说明
```

## 环境要求
- Node.js >= 12.0.0
- 网络连接

## 配置文件格式

### 主配置文件 (config.json)
```json
{
  "global": {
    "base_url": "https://table-tools.dragonplus.com/tools/googlespreadsheet/exportTable",
    "password": "PLACEHOLDER",
    "filelist_config": "filelist.json"
  }
}
```

### 文件列表配置 (filelist.json)
```json
[
  {
    "path": "exports/abtest/test.xlsx",
    "spreadsheetId": "11ZxCVDi1d4_hSiUkIVrLcC4gq7lRM7PP0itgHstTOlU",
    "description": "Test Sheet",
    "name": "test",
    "mergeCells": true
  },
  {
    "path": "exports/bbb/sample.xlsx", 
    "spreadsheetId": "1BxiMVs0XRA5nFMdKvBdBZjgmUUqptlbs74OgvE2upms",
    "description": "Sample Sheet",
    "name": "sample",
    "mergeCells": false
  }
]
```

### 配置说明
- **global.base_url**: 下载API的基础URL
- **global.password**: API访问密码。基线里是占位 `PLACEHOLDER`，向表格工具负责人领取后填入本机，不要提交真实口令
- **global.filelist_config**: 文件列表配置文件的路径
- **filelist.json**: 独立的文件列表配置，包含所有要下载的表格信息
  - **path**: 相对于filelist.json的保存路径（支持绝对路径和相对路径）
  - **spreadsheetId**: Google表格的ID
  - **description**: 文件描述（用于显示和搜索）
  - **name**: 文件名称（可选，用于搜索）
  - **mergeCells**: 是否使用合并单元格（可选，默认为false）

### 外部工具集成
现在 `path` 字段直接作为保存路径，让外部工具可以：
- **灵活配置保存位置**：每个文件都可以指定独立的保存路径
- **支持相对路径**：路径相对于filelist.json文件所在目录
- **支持绝对路径**：可以指定完整的绝对路径
- **简化配置**：路径配置更加直观和统一
- **更好的可移植性**：filelist.json可以独立管理，路径配置更直观

## 使用方式

### 1. 通过脚本调用（推荐）

#### Windows
```cmd
# 显示可用文件列表
.\download_excel.bat

# 下载所有文件
.\download_excel.bat 0

# 下载指定文件（第1个文件）
.\download_excel.bat 1

# 显示帮助
.\download_excel.bat --help
```

#### Linux/Mac
```bash
# 显示可用文件列表
./download_excel.sh

# 下载所有文件
./download_excel.sh 0

# 下载指定文件（第1个文件）
./download_excel.sh 1

# 显示帮助
./download_excel.sh --help
```

### 2. 直接使用Node.js
```bash
# 显示可用文件列表
node downloader.js

# 下载所有文件
node downloader.js 0

# 下载指定文件（按索引）
node downloader.js 1

# 下载指定文件（按名称或描述）
node downloader.js test      # 下载包含"test"的文件
node downloader.js sample    # 下载包含"sample"的文件
node downloader.js data      # 下载包含"data"的文件

# 显示帮助
node downloader.js --help
```

### 3. 按名称下载功能
支持模糊匹配，会搜索以下字段：
- **description**: 文件描述
- **name**: 文件名称（如果配置了）
- **path**: 文件路径（不包含扩展名）

示例：
```bash
# 以下命令都会下载同一个文件（如果配置匹配）
node downloader.js test
node downloader.js Test Sheet
node downloader.js abtest/test
```

### 4. 自定义配置文件
支持指定不同的配置文件：
```bash
# 使用自定义配置文件
node downloader.js my_config.json

# 使用自定义配置文件并下载指定文件
node downloader.js my_config.json 1
node downloader.js my_config.json test
```

### 5. 容错处理
工具具有完善的容错机制：
- **自动跳过配置不完整的文件**：如果`spreadsheetId`为空或未定义，会自动跳过并提示
- **详细的错误报告**：区分下载失败和配置跳过的情况
- **配置验证**：启动时检查所有文件配置的完整性

示例输出：
```
📋 可用文件列表:

1: test/valid_file.xlsx - 有效的测试文件 [名称: Valid Test]
   💾 保存路径: D:\Self\dragon-sheet2excel\test\valid_file.xlsx

2: test/invalid_file.xlsx - 无效的测试文件 [名称: Invalid Test] ⚠️  [配置不完整]
   💾 保存路径: D:\Self\dragon-sheet2excel\test\invalid_file.xlsx
   ❌ 跳过原因: spreadsheetId为空
```

## 输出示例
```
可用文件索引和描述:
1: abtest/test.xlsx - Test Sheet (保存路径: exports/abtest/test.xlsx)
2: bbb/sample.xlsx - Sample Sheet (保存路径: exports/bbb/sample.xlsx)
3: data.xlsx - Data Sheet (保存路径: exports/data.xlsx)
```

## 下载过程示例
```
🚀 开始下载所有文件 (3 个文件)
📁 创建输出目录: exports

📥 下载文件 1: Test Sheet
🔗 URL: https://table-tools.dragonplus.com/tools/googlespreadsheet/exportTable?spreadsheetId=<表格ID>&password=<口令>
💾 保存到: exports/abtest/test.xlsx
⏳ 进度: 100% (15360/15360 bytes)
✅ 下载完成: abtest/test.xlsx (15360 bytes)

📊 下载结果摘要:
✅ 成功: 3 个文件
❌ 失败: 0 个文件
```

## 新特性

### 🆕 v2.0.0 改进
- ✨ **JSON配置**: 使用更易维护的JSON格式替代INI
- 🔧 **统一核心**: Node.js作为核心逻辑，消除平台差异
- 📊 **下载进度**: 实时显示下载进度和文件大小
- 🛡️ **错误处理**: 完善的错误处理和重试机制
- 📝 **详细日志**: 提供更清晰的操作反馈
- ⚡ **性能优化**: 异步下载，支持并发
- 🔍 **配置验证**: 启动时验证配置文件完整性

### 安全性改进
- URL参数自动编码，防止注入攻击
- 配置文件格式验证
- 网络请求超时保护（30秒）

### 用户体验改进
- 友好的中文提示信息
- 彩色emoji状态指示
- 详细的错误信息
- 自动创建目录结构

## 安装和设置

1. **确保Node.js已安装**
   ```bash
   node --version  # 应显示 v12.0.0 或更高版本
   ```

2. **克隆或下载项目**
   ```bash
   git clone <repository-url>
   cd dragon-sheet2excel
   ```

3. **配置文件**
   - 编辑 `config.json` 文件
   - 修改 `global` 部分的API设置
   - 在 `files` 数组中添加要下载的表格信息

4. **设置执行权限（Linux/Mac）**
   ```bash
   chmod +x download_excel.sh
   ```

## 故障排除

### 常见问题
1. **"Node.js is not installed"**
   - 请从 https://nodejs.org/ 下载并安装Node.js

2. **"配置文件不存在"**
   - 确保 `config.json` 文件与脚本在同一目录
   - 检查JSON格式是否正确

3. **"下载失败"**
   - 检查网络连接
   - 验证spreadsheetId是否正确
   - 确认API密码和URL正确

4. **权限问题（Linux/Mac）**
   ```bash
   chmod +x download_excel.sh
   ```

### 调试模式
如需查看详细的HTTP请求信息，可以修改代码启用curl的详细模式，或直接使用Node.js程序进行调试。

## 从旧版本迁移

如果您之前使用的是INI格式的配置文件，可以按以下步骤迁移：

1. **备份旧配置**
   ```bash
   cp config.ini config.ini.backup
   ```

2. **手动转换配置**
   - 将 `[global]` 部分转换为JSON的 `global` 对象
   - 将 `[file:xxx]` 部分转换为 `files` 数组中的对象

3. **验证新配置**
   ```bash
   node downloader.js  # 测试配置是否正确
   ```

## 开发说明

### 项目架构
- **downloader.js**: 核心下载逻辑，包含ExcelDownloader类
- **config.json**: 配置文件，支持JSON格式验证
- **download_excel.bat/sh**: 平台特定的调用包装器

### 扩展功能
可以通过修改 `downloader.js` 来添加新功能：
- 支持更多文件格式
- 添加下载重试机制
- 实现断点续传
- 添加文件完整性验证

## 许可证
MIT License
