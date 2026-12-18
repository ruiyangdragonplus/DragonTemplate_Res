#!/usr/bin/env python3
"""配置表工具：导出（Luban 表 + 多语言 + 字体缺字检查）和下载 Google 表。

  python config.py export              导出全部：Luban 生成表类和数据 → 多语言 json 与文案键 → 字体缺字检查
  python config.py export --json-only  只出 json（只有 Res 仓、没有主工程时自动用这个）
  python config.py download [表名…]     从 Google 表下载 xlsx（filelist.json 里登记的；口令放环境变量 TABLE_TOOLS_PASSWORD）
  python config.py check               只做检查：字体缺字、Google 来源的表有没有在本地被改过

退出码：0 成功；1 检查没过（缺字、表结构改了但没导出代码等）；2 用法或环境错误（缺 dotnet、缺 Python 库等）。
导出不会自动下载 Google 表，免得把别人改到一半的表带进来。
"""
import argparse
import hashlib
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

TOOLS = os.path.dirname(os.path.abspath(__file__))
CONFIGS = os.path.dirname(TOOLS)
RES = os.path.dirname(CONFIGS)
INPUT = os.path.join(CONFIGS, 'Input')
DATA_OUT = os.path.join(CONFIGS, 'Output', 'client', 'data')
LOC_DIR = os.path.join(INPUT, 'Datas', 'Localization')
SCHEMA_STAMP = os.path.join(CONFIGS, 'Output', 'client', 'schema.sha1')
ART_RES = os.path.join(RES, 'ArtProject', 'Assets', 'Res')
# 主工程：Res 仓作为子模块放在 Baseline/Res，主工程在旁边的 Baseline/TemplateGame
MAIN = os.path.normpath(os.path.join(RES, '..', 'TemplateGame'))
LUBAN = os.path.join(TOOLS, 'Luban', 'Luban.dll')

# 各语言用哪个后备字体（和 Gameplay_LocalizationHelper.GetFontFallBackFontAssets 一致，改了要两边一起改）
FALLBACK_FONT = {'zh_CN': 'TMP_Font_CN', 'en_US': 'TMP_Font_EN', 'de_DE': 'TMP_Font_De', 'fr_FR': 'TMP_Font_Fr',
                 'ko_KR': 'TMP_Font_KR', 'ja_JP': 'TMP_Font_Jp', 'es_ES': 'TMP_Font_Es'}
NORMAL_FONT = 'TMP_Font_Normal'


class Fail(Exception):
    """检查没过，退出码 1。"""


class EnvError(Exception):
    """环境或用法问题，退出码 2。"""


def need(module, pip_name=None):
    try:
        return __import__(module)
    except ImportError:
        raise EnvError('缺少 Python 库 %s，先运行：python -m pip install %s' % (module, pip_name or module))


def main_project():
    return MAIN if os.path.isdir(os.path.join(MAIN, 'Assets')) else None


# ---------------------------------------------------------------- Luban

def schema_hash():
    h = hashlib.sha1()
    paths = []
    for d in ('Defines', 'Defines_Activity'):
        for root, _, files in os.walk(os.path.join(INPUT, d)):
            paths += [os.path.join(root, f) for f in files if f.endswith('.xml')]
    paths += [os.path.join(INPUT, 'Datas', n) for n in ('__tables__.xlsx', '__beans__.xlsx', '__enums__.xlsx')]
    paths.append(os.path.join(INPUT, 'luban.conf'))
    for p in sorted(paths):
        h.update(os.path.relpath(p, INPUT).replace('\\', '/').encode())
        with open(p, 'rb') as f:
            h.update(f.read())
    return h.hexdigest()


def run_luban(code_dir, data_dir, conf, template, label):
    if shutil.which('dotnet') is None:
        raise EnvError('没装 .NET（Luban 要用），见 docs/SETUP.md')
    cmd = ['dotnet', LUBAN, '-t', 'client', '-c', 'cs-simple-json', '-d', 'json', '--conf', conf,
           '--customTemplateDir', template, '-x', 'outputCodeDir=' + code_dir, '-x', 'outputDataDir=' + data_dir,
           '-x', 'codeStyle=csharp-default']
    r = subprocess.run(cmd, cwd=os.path.dirname(conf), capture_output=True, text=True, encoding='utf-8', errors='replace')
    if r.returncode != 0 or '|ERROR|' in r.stdout:
        print(r.stdout[-3000:], r.stderr[-2000:], sep='\n')
        raise Fail('%s 导出失败（Luban 退出码 %d），上面是 Luban 的输出' % (label, r.returncode))
    print('  %s：完成' % label)


def write_loc_schema():
    """给 Luban 的文案编号表：只读总表的编号和键两列，配置表里 ref="Tbi18n" 的字段靠它检查编号存在。文案本身由本工具直接导出。"""
    files = sorted(n for n in os.listdir(LOC_DIR) if n.endswith('.xlsx') and not n.startswith(('~', '.')))
    inputs = ','.join('Sheet1@Localization/' + n for n in files)
    write_text(os.path.join(INPUT, 'Defines', 'Localization.xml'), '\n'.join([
        '<!-- 由 Tools/config.py 生成，请勿手改。只用来检查配置表引用的文案编号是否存在 -->',
        '<module>',
        '    <refgroup name="Tbi18n" ref="TbLocKey"/>',
        '    <bean name="LocKey" comment="文案编号">',
        '        <var name="id" type="int"/>',
        '        <var name="key" type="string"/>',
        '    </bean>',
        '    <table name="TbLocKey" value="LocKey" input="%s" group="c" tags="Localization"/>' % inputs,
        '</module>', '']), crlf=False)


def export_tables(json_only):
    write_loc_schema()
    main = None if json_only else main_project()
    tmp = tempfile.mkdtemp(prefix='luban_')
    try:
        code = os.path.join(main, 'Assets', 'Scripts', 'Config', 'Generation') if main else os.path.join(tmp, 'code')
        run_luban(code, DATA_OUT, os.path.join(INPUT, 'luban.conf'), os.path.join(INPUT, 'CustomTemplate', 'LazyLoad'), '配置表')
        act_conf = os.path.join(INPUT, 'Defines_Activity', 'luban.conf')
        if os.path.exists(act_conf):
            act_code = os.path.join(main, 'Assets', 'Scripts', 'Config', 'Activity') if main else os.path.join(tmp, 'act')
            run_luban(act_code, os.path.join(tmp, 'act_data'), act_conf,
                      os.path.join(INPUT, 'CustomTemplate', 'LazyLoadActivity'), '活动配置')
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    now = schema_hash()
    if main:
        write_text(SCHEMA_STAMP, now + '\n', crlf=False)
        return
    old = open(SCHEMA_STAMP).read().strip() if os.path.exists(SCHEMA_STAMP) else ''
    if old != now:
        raise Fail('表结构改了（Defines、__tables__ 等），只导出了 json。需要程序在主工程里导出一次，代码才会跟上')


# ---------------------------------------------------------------- 多语言

ESCAPES = {'n': '\n', 't': '\t', 'r': '\r', '\\': '\\', '"': '"'}


def unescape(s):
    """和 Luban 的 string#escape=1 一样：把表里写的 \\n 等转成真正的字符。"""
    return re.sub(r'\\(.)', lambda m: ESCAPES.get(m.group(1), m.group(0)), s)


def read_loc():
    """读 Localization 目录下每个 xlsx 的第一张表（总表）。返回 (语言列表, [(文件类名, [(id, key, {语言: 文本})])])。"""
    openpyxl = need('openpyxl')
    langs, books = None, []
    for name in sorted(os.listdir(LOC_DIR)):
        if not name.endswith('.xlsx') or name.startswith(('~', '.')):
            continue
        parts = os.path.splitext(name)[0].split('_')
        if len(parts) < 2:
            continue
        wb = openpyxl.load_workbook(os.path.join(LOC_DIR, name), read_only=True, data_only=True)
        rows = list(wb.worksheets[0].iter_rows(values_only=True))
        head = list(rows[0])
        if head[:3] != ['##var', 'id', 'key']:
            raise Fail('%s 第一张表的表头不对：前三列应是 ##var、id、key' % name)
        start = head.index('#note') + 1 if '#note' in head else 3
        file_langs = [h for h in head[start:] if h]
        if langs is None:
            langs = file_langs
        elif langs != file_langs:
            raise Fail('%s 的语言列和别的文案表不一样' % name)
        entries, seen = [], set()
        for r in rows[3:]:
            if r[1] is None or r[2] is None:
                continue
            if r[1] in seen:
                raise Fail('%s 里编号 %s 重复' % (name, r[1]))
            seen.add(r[1])
            texts = {l: unescape('' if r[start + i] is None else str(r[start + i])) for i, l in enumerate(langs)}
            entries.append((int(r[1]), str(r[2]), texts))
        books.append((parts[1], entries))
    if not books:
        raise Fail('没找到文案表：%s' % LOC_DIR)
    return langs, books


def write_text(path, text, crlf=True):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = text.replace('\r\n', '\n')
    if crlf:
        data = data.replace('\n', '\r\n')
    with open(path, 'w', encoding='utf-8', newline='') as f:
        f.write(data)


def xml_escape(s):
    return s.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;').replace('"', '&quot;').replace("'", '&apos;')


def json_str(s):
    """和 Luban 输出一样：中文等原样写，控制字符和不换行空格写成 \\uXXXX。"""
    out = json.dumps(s, ensure_ascii=False)
    return re.sub(r'[\u007f-\u00a0]', lambda m: '\\u%04X' % ord(m.group(0)), out)


# 不需要字形的字符：空白和零宽字符
INVISIBLE = re.compile(r'[\s\u200b-\u200f\u2060-\u2064\ufeff\u00ad]')


def export_loc(json_only):
    langs, books = read_loc()
    all_entries = [e for _, es in books for e in es]
    for lang in langs:
        body = ',\n'.join('  {\n    "id": %d,\n    "text": %s\n  }' % (i, json_str(t[lang])) for i, _, t in all_entries)
        write_text(os.path.join(DATA_OUT, lang + '.json'), '[\n' + body + '\n]')
    main = None if json_only else main_project()
    if main:
        for cls, entries in books:
            lines = ['namespace Config', '{', '    public static partial class LocalizationKey', '    {',
                     '        public static class ' + cls, '        {']
            for i, key, texts in entries:
                lines.append('            /// <summary>')
                desc = texts[langs[0]]
                lines.append('            /// ' + xml_escape(desc).replace('\n', '\n            /// ') if desc else '            ///')
                lines.append('            /// </summary>')
                lines.append('            public static readonly int %s = %d;' % (key.lower(), i))
            lines += ['        }', '    }', '}', '']
            write_text(os.path.join(main, 'Assets', 'Scripts', 'Config', 'LocalizationKey', cls + '.cs'), '\n'.join(lines))
    print('  多语言：%d 条，%d 种语言' % (len(all_entries), len(langs)))
    return langs, all_entries


# ---------------------------------------------------------------- 字体

def font_files():
    """TMP 字体资源名 → (静态图集里的字, 动态图集的源字体文件路径)。"""
    guid_to_path = {}
    assets = {}
    for root, _, files in os.walk(ART_RES):
        for f in files:
            p = os.path.join(root, f)
            if f.endswith('.meta'):
                with open(p, encoding='utf-8', errors='ignore') as fh:
                    m = re.search(r'^guid: (\w+)', fh.read(), re.M)
                if m:
                    guid_to_path[m.group(1)] = p[:-5]
            elif f.startswith('TMP_Font') and f.endswith('.asset'):
                assets[f[:-6]] = p
    result = {}
    for name, p in assets.items():
        with open(p, encoding='utf-8', errors='ignore') as fh:
            s = fh.read()
        static = {int(u) for u in re.findall(r'm_Unicode: (\d+)', s)}
        m = re.search(r'm_SourceFontFile: \{fileID: \d+, guid: (\w+)', s)
        dynamic = re.search(r'm_AtlasPopulationMode: 1', s) is not None
        result[name] = (static, guid_to_path.get(m.group(1)) if (m and dynamic) else None)
    return result


def check_fonts(langs, entries):
    ttlib = need('fontTools.ttLib', 'fonttools').ttLib
    fonts = font_files()
    if NORMAL_FONT not in fonts:
        raise Fail('找不到通用字体 %s' % NORMAL_FONT)
    cmaps = {}

    def chars_of(name):
        static, src = fonts[name]
        if src and src not in cmaps:
            font = ttlib.TTFont(src, lazy=True, fontNumber=0)
            cmaps[src] = set(font.getBestCmap().keys())
        return static | (cmaps[src] if src else set())

    normal = chars_of(NORMAL_FONT)
    problems = []
    for lang in langs:
        fb = FALLBACK_FONT.get(lang)
        if fb not in fonts:
            problems.append('%s：没有配置后备字体（FALLBACK_FONT）' % lang)
            continue
        have = normal | chars_of(fb)
        missing = {}
        for i, _, texts in entries:
            for ch in texts[lang]:
                if INVISIBLE.match(ch) or ord(ch) < 32:
                    continue
                if ord(ch) not in have:
                    missing.setdefault(ch, []).append(i)
        if missing:
            sample = '、'.join('%s(U+%04X，编号 %s)' % (c, ord(c), ids[0]) for c, ids in list(missing.items())[:10])
            problems.append('%s 缺 %d 个字：%s' % (lang, len(missing), sample))
    if problems:
        raise Fail('字体缺字：\n  ' + '\n  '.join(problems) + '\n  换字体或改文案后再导出')
    print('  字体：%d 种语言都不缺字' % len(langs))


# ---------------------------------------------------------------- Google 表

def filelist():
    p = os.path.join(INPUT, 'filelist.json')
    return json.load(io.open(p, encoding='utf-8-sig')) if os.path.exists(p) else []


def warn_google_local_edits():
    """登记为 Google 来源的表如果在本地被改过：提示去 Google Sheet 上改（下次下载会覆盖）。"""
    edited = []
    for item in filelist():
        path = os.path.join(INPUT, item['path'])
        r = subprocess.run(['git', '-C', RES, 'status', '--porcelain', '--', path], capture_output=True, text=True)
        if r.returncode == 0 and r.stdout.strip():
            edited.append(item['path'])
    if edited:
        print('  注意：下面这些表来自 Google Sheet，但在本地被改过，下次下载会被覆盖，应该去 Google Sheet 上改：')
        for e in edited:
            print('    ' + e)


def download(names):
    if not os.environ.get('TABLE_TOOLS_PASSWORD'):
        raise EnvError('先设置环境变量 TABLE_TOOLS_PASSWORD（表格工具口令，向表格工具负责人领取）')
    if shutil.which('node') is None:
        raise EnvError('没装 Node.js（下载 Google 表要用），见 docs/SETUP.md')
    items = filelist()
    if not items:
        print('filelist.json 里没有登记 Google 表，不用下载')
        return
    cmd = ['node', os.path.join(TOOLS, 'GoogleSheet2Excel', 'downloader.js')] + list(names)
    r = subprocess.run(cmd, cwd=os.path.join(TOOLS, 'GoogleSheet2Excel'))
    if r.returncode != 0:
        raise Fail('下载失败，见上面的输出')


# ---------------------------------------------------------------- 入口

def main(argv=None):
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, 'reconfigure'):
            stream.reconfigure(encoding='utf-8', errors='replace')
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0], formatter_class=argparse.RawDescriptionHelpFormatter, epilog=__doc__)
    sub = ap.add_subparsers(dest='cmd')
    e = sub.add_parser('export', help='导出全部')
    e.add_argument('--json-only', action='store_true', help='只出 json，不生成代码')
    d = sub.add_parser('download', help='从 Google 表下载')
    d.add_argument('names', nargs='*')
    sub.add_parser('check', help='只做检查')
    a = ap.parse_args(argv)
    try:
        if a.cmd == 'export':
            json_only = a.json_only or main_project() is None
            print('导出配置%s' % ('（只出 json）' if json_only else ''))
            export_tables(json_only)
            langs, entries = export_loc(json_only)
            check_fonts(langs, entries)
            warn_google_local_edits()
        elif a.cmd == 'download':
            download(a.names)
        elif a.cmd == 'check':
            langs, books = read_loc()
            check_fonts(langs, [e for _, es in books for e in es])
            warn_google_local_edits()
        else:
            ap.print_help()
            return 2
    except Fail as ex:
        print('失败：%s' % ex)
        return 1
    except EnvError as ex:
        print('环境问题：%s' % ex)
        return 2
    print('完成')
    return 0


if __name__ == '__main__':
    sys.exit(main())
