#!/usr/bin/env node

const fs = require('fs');
const path = require('path');
const https = require('https');
const http = require('http');
const { URL } = require('url');

class ExcelDownloader {
    constructor(configPath = 'config.json') {
        this.configPath = configPath;
        this.config = null;
    }

    /**
     * 加载配置文件
     */
    loadConfig() {
        try {
            if (!fs.existsSync(this.configPath)) {
                throw new Error(`配置文件不存在: ${this.configPath}`);
            }
            
            // 读取主配置文件
            const configData = fs.readFileSync(this.configPath, 'utf8');
            const mainConfig = JSON.parse(configData);
            
            // 读取文件列表配置
            const fileListPath = mainConfig.global.filelist_config;
            if (!fs.existsSync(fileListPath)) {
                throw new Error(`文件列表配置不存在: ${fileListPath}`);
            }
            const fileListData = fs.readFileSync(fileListPath, 'utf8');
            const files = JSON.parse(fileListData);
            
            // 获取filelist.json所在目录，用于计算相对路径
            this.filelistDir = path.dirname(path.resolve(fileListPath));
            
            // 合并配置
            this.config = {
                global: mainConfig.global,
                files: files
            };
            
            // 验证完整配置
            this.validateConfig();
            
        } catch (error) {
            throw new Error(`配置文件读取失败: ${error.message}`);
        }
    }

    /**
     * 验证配置文件格式
     */
    validateConfig() {
        if (!this.config) {
            throw new Error('配置文件未加载');
        }
        
        if (!this.config.global) {
            throw new Error('配置文件缺少 global 部分');
        }

        const requiredGlobalKeys = ['base_url', 'password', 'filelist_config'];
        for (const key of requiredGlobalKeys) {
            if (!this.config.global[key]) {
                throw new Error(`配置文件缺少必需的 global.${key}`);
            }
        }
        
        if (!Array.isArray(this.config.files)) {
            throw new Error('文件列表配置格式错误，应为数组');
        }
        
        // 验证每个文件配置
        this.config.files.forEach((file, index) => {
            if (!file.path) {
                throw new Error(`文件 ${index + 1} 缺少 path`);
            }
            if (!file.description) {
                throw new Error(`文件 ${index + 1} 缺少 description`);
            }
            
            // 计算相对于filelist.json的完整保存路径
            file.save_path = path.resolve(this.filelistDir, file.path);
            
            // 标记配置不完整的文件
            if (!file.spreadsheetId || file.spreadsheetId.trim() === '') {
                file.incomplete = true;
                file.incompleteReason = 'spreadsheetId为空';
            }
        });
    }

    /**
     * 显示使用方法
     */
    showUsage() {
        console.log('🚀 使用方法:');
        console.log('  node downloader.js 0           # 下载所有文件');
        console.log('  node downloader.js 1           # 下载第1个文件');
        console.log('  node downloader.js test        # 下载名称包含"test"的文件');
        console.log('  node downloader.js "Test Sheet" # 下载描述包含"Test Sheet"的文件');
        console.log('  node downloader.js --help      # 显示详细帮助');
    }

    /**
     * 计算字符串的终端显示宽度（全角字符按 2 计）
     */
    displayWidth(str) {
        let width = 0;
        for (const ch of str) {
            const code = ch.codePointAt(0);
            // CJK、全角符号、表情等按双宽处理
            const isWide =
                (code >= 0x1100 && code <= 0x115F) ||
                (code >= 0x2E80 && code <= 0xA4CF) ||
                (code >= 0xAC00 && code <= 0xD7A3) ||
                (code >= 0xF900 && code <= 0xFAFF) ||
                (code >= 0xFE30 && code <= 0xFE4F) ||
                (code >= 0xFF00 && code <= 0xFF60) ||
                (code >= 0xFFE0 && code <= 0xFFE6) ||
                (code >= 0x1F300 && code <= 0x1FAFF);
            width += isWide ? 2 : 1;
        }
        return width;
    }

    /**
     * 显示可用文件列表（多列横排，节省空间）
     */
    listFiles() {
        console.log('📋 可用文件列表:');
        console.log('');

        // 组装每个条目的显示文本
        const entries = this.config.files.map((file, index) => {
            const nameInfo = file.name ? ` [名称: ${file.name}]` : '';
            const statusInfo = file.incomplete ? ' ⚠️[配置不完整]' : '';
            return `${index + 1}: ${file.description}${nameInfo}${statusInfo}`;
        });

        // 列优先排列：每列最多 20 个，排满后在右边新开一列
        const gap = 3;
        const rowsPerCol = 20;
        const maxWidth = entries.reduce((m, e) => Math.max(m, this.displayWidth(e)), 0);
        const cols = Math.ceil(entries.length / rowsPerCol);
        const rows = Math.min(entries.length, rowsPerCol);

        for (let r = 0; r < rows; r++) {
            let line = '';
            for (let c = 0; c < cols; c++) {
                const idx = c * rowsPerCol + r;
                if (idx >= entries.length) continue;
                const e = entries[idx];
                // 最后一列不补齐，避免多余尾部空格
                if (c === cols - 1) {
                    line += e;
                } else {
                    line += e + ' '.repeat(maxWidth + gap - this.displayWidth(e));
                }
            }
            console.log(line);
        }
        console.log('');

        this.showUsage();
    }

    /**
     * 下载单个文件
     */
    async downloadFile(fileConfig, index) {
        return new Promise((resolve, reject) => {
            const { spreadsheetId, description, save_path } = fileConfig;
            const targetPath = save_path;
            
            // 确保目录存在
            const targetDir = path.dirname(targetPath);
            if (!fs.existsSync(targetDir)) {
                fs.mkdirSync(targetDir, { recursive: true });
                console.log(`📁 创建目录: ${targetDir}`);
            }
            
            // 构建下载URL
            const url = new URL(this.config.global.base_url);
            url.searchParams.append('spreadsheetId', spreadsheetId);
            url.searchParams.append('password', process.env.TABLE_TOOLS_PASSWORD || this.config.global.password); // 口令放环境变量，配置文件里只留占位
            
            // 添加合并单元格选项，默认为false，替换为服务端接口参数：includeFormulas
            const mergeCells = !!fileConfig.mergeCells;
            url.searchParams.append('includeFormulas', mergeCells.toString());
            
            console.log(`\n📥 下载文件 ${index + 1}: ${description}`);
            console.log(`🔗 URL: ${url.toString()}`);
            console.log(`💾 保存到: ${targetPath}`);
            
            const protocol = url.protocol === 'https:' ? https : http;
            const fileStream = fs.createWriteStream(targetPath);
            
            const request = protocol.get(url.toString(), (response) => {
                if (response.statusCode !== 200) {
                    reject(new Error(`HTTP ${response.statusCode}: ${response.statusMessage}`));
                    return;
                }
                
                let downloadedBytes = 0;
                const totalBytes = parseInt(response.headers['content-length'] || '0');
                
                response.on('data', (chunk) => {
                    downloadedBytes += chunk.length;
                    if (totalBytes > 0) {
                        const progress = Math.round((downloadedBytes / totalBytes) * 100);
                        process.stdout.write(`\r⏳ 进度: ${progress}% (${downloadedBytes}/${totalBytes} bytes)`);
                    }
                });
                
                response.pipe(fileStream);
                
                fileStream.on('finish', () => {
                    fileStream.close();
                    console.log(`\r✅ 下载完成: ${targetPath} ${totalBytes > 0 ? `(${totalBytes} bytes)` : ''}`);
                    resolve(targetPath);
                });
                
                fileStream.on('error', (error) => {
                    console.error(`\r❌ 文件写入失败: ${error.message}`);
                    reject(error);
                });
            });
            
            request.on('error', (error) => {
                console.error(`\r❌ 下载请求失败: ${error.message}`);
                reject(error);
            });
            
            request.setTimeout(120000, () => {
                request.destroy();
                reject(new Error('下载超时 (120秒)'));
            });
        });
    }

    /**
     * 下载所有文件
     */
    async downloadAll() {
        const validFiles = this.config.files.filter(file => !file.incomplete);
        const skippedFiles = this.config.files.filter(file => file.incomplete);
        
        console.log(`🚀 开始下载所有文件 (共 ${this.config.files.length} 个文件，${validFiles.length} 个有效，${skippedFiles.length} 个跳过)`);
        
        // 显示跳过的文件
        if (skippedFiles.length > 0) {
            console.log('\n⚠️  跳过的配置不完整文件:');
            skippedFiles.forEach(file => {
                console.log(`  - ${file.path}: ${file.incompleteReason}`);
            });
        }
        
        const results = {
            success: [],
            failed: [],
            skipped: skippedFiles.map(file => ({
                path: file.path,
                error: file.incompleteReason
            }))
        };
        
        for (let i = 0; i < this.config.files.length; i++) {
            const file = this.config.files[i];
            
            // 跳过配置不完整的文件
            if (file.incomplete) {
                console.log(`⏭️  跳过文件 ${i + 1}: ${file.description} (${file.incompleteReason})`);
                continue;
            }
            
            try {
                await this.downloadFile(file, i);
                results.success.push(file.path);
            } catch (error) {
                console.error(`❌ 下载失败: ${file.path} - ${error.message}`);
                results.failed.push({
                    path: file.path,
                    error: error.message
                });
            }
        }
        
        // 显示下载结果摘要
        console.log('\n📊 下载结果摘要:');
        console.log(`✅ 成功: ${results.success.length} 个文件`);
        console.log(`❌ 失败: ${results.failed.length} 个文件`);
        console.log(`⏭️  跳过: ${results.skipped.length} 个文件`);
        
        if (results.failed.length > 0) {
            console.log('\n失败的文件:');
            results.failed.forEach(item => {
                console.log(`  - ${item.path}: ${item.error}`);
            });
        }
        
        if (results.skipped.length > 0) {
            console.log('\n跳过的文件:');
            results.skipped.forEach(item => {
                console.log(`  - ${item.path}: ${item.error}`);
            });
        }
        
        return results;
    }

    /**
     * 下载指定索引的文件
     */
    async downloadFileByIndex(index) {
        if (index < 1 || index > this.config.files.length) {
            throw new Error(`无效的文件索引: ${index} (有效范围: 1-${this.config.files.length})`);
        }
        
        const fileConfig = this.config.files[index - 1];
        
        // 检查文件配置是否完整
        if (fileConfig.incomplete) {
            console.log(`⏭️  跳过文件: ${fileConfig.description} (${fileConfig.incompleteReason})`);
            return { success: false, path: fileConfig.path, error: fileConfig.incompleteReason, skipped: true };
        }
        
        try {
            await this.downloadFile(fileConfig, index - 1);
            return { success: true, path: fileConfig.path };
        } catch (error) {
            return { success: false, path: fileConfig.path, error: error.message };
        }
    }

    /**
     * 根据名称或描述查找文件
     */
    findFileByNameOrName(name) {
        const searchName = name.toLowerCase();
        
        // 查找匹配的文件
        for (let i = 0; i < this.config.files.length; i++) {
            const file = this.config.files[i];
            // 检查description或name字段
            const description = (file.description || '').toLowerCase();
            const fileName = (file.name || '').toLowerCase();
            const filePath = path.basename(file.path, path.extname(file.path)).toLowerCase();
            
            if (description.includes(searchName) || 
                fileName.includes(searchName) || 
                filePath.includes(searchName)) {
                return { file, index: i + 1 };
            }
        }
        
        return null;
    }

    /**
     * 根据名称或描述下载文件
     */
    async downloadFileByName(name) {
        const result = this.findFileByNameOrName(name);
        
        if (!result) {
            // 显示相似的文件名建议
            console.log('\n💡 可用的文件:');
            this.config.files.forEach((file, index) => {
                const statusInfo = file.incomplete ? ' [配置不完整]' : '';
                console.log(`  ${index + 1}: ${file.description} (路径: ${file.path})${statusInfo}`);
            });
            throw new Error(`未找到匹配 "${name}" 的文件`);
        }
        
        // 检查文件配置是否完整
        if (result.file.incomplete) {
            console.log(`⏭️  跳过文件: ${result.file.description} (${result.file.incompleteReason})`);
            return { success: false, path: result.file.path, error: result.file.incompleteReason, skipped: true };
        }
        
        console.log(`🔍 找到匹配文件: ${result.file.description} (索引: ${result.index})`);
        
        try {
            await this.downloadFile(result.file, result.index - 1);
            return { success: true, path: result.file.path };
        } catch (error) {
            return { success: false, path: result.file.path, error: error.message };
        }
    }

    /**
     * 显示帮助信息
     */
    showHelp() {
        console.log('用法: node downloader.js [文件索引或名称]');
        console.log('参数:');
        console.log('  0 - 下载所有文件');
        console.log('  N - 下载第N个文件 (从1开始)');
        console.log('  名称 - 通过文件描述或名称下载 (支持模糊匹配)');
        console.log('  无参数 - 显示可用文件列表');
        console.log('');
        this.showUsage();
    }
}

/**
 * 主函数
 */
async function main() {
    const args = process.argv.slice(2);
    let configPath = 'config.json';
    let fileArg = null;
    
    // 解析命令行参数
    if (args.length > 0) {
        // 检查第一个参数是否是配置文件（以.json结尾且不是数字或特殊参数）
        if (args[0].endsWith('.json') && !['-h', '--help', '0'].includes(args[0]) && isNaN(parseInt(args[0]))) {
            configPath = args[0];
            fileArg = args[1]; // 第二个参数才是文件选择
        } else {
            fileArg = args[0]; // 第一个参数是文件选择
        }
    }
    
    const downloader = new ExcelDownloader(configPath);
    
    try {
        // 加载配置
        downloader.loadConfig();
        
        // 处理命令行参数
        if (!fileArg) {
            downloader.listFiles();
            return;
        }
        
        if (fileArg === '-h' || fileArg === '--help') {
            downloader.showHelp();
            return;
        }
        
        if (fileArg === '0') {
            await downloader.downloadAll();
        } else {
            const index = parseInt(fileArg, 10);
            
            if (index >= 1) {
                // 通过数字索引下载
                const result = await downloader.downloadFileByIndex(index);
                if (!result.success) {
                    console.error(`❌ 下载失败: ${result.error}`);
                    process.exit(1);
                }
            } else {
                // 通过名称或描述下载
                const result = await downloader.downloadFileByName(fileArg);
                if (!result.success) {
                    console.error(`❌ 下载失败: ${result.error}`);
                    process.exit(1);
                }
            }
        }
        
    } catch (error) {
        console.error(`❌ 程序执行失败: ${error.message}`);
        process.exit(1);
    }
}

// 如果直接运行此脚本
if (require.main === module) {
    main().catch(error => {
        console.error(`❌ 未处理的错误: ${error.message}`);
        process.exit(1);
    });
}

module.exports = ExcelDownloader;
