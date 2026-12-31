"""Local WotR lookup for HeroesEquipmentMod. Run python tools/wotr.py --help."""
import argparse
import collections
import hashlib
import itertools
import json
import os
from pathlib import Path
import re
import shutil
import sqlite3
import subprocess
import sys
import tempfile
import zipfile

TOOLS = Path(__file__).resolve().parent
ROOT = TOOLS.parent
CACHE = TOOLS / 'index'
DB = CACHE / 'wotr.sqlite'
READER = 'WotrMetadata.exe'
CONTENT = ROOT / 'HeroesEquipmentMod'
LANGS = ('zhCN', 'enGB')
SCHEMA = 2


def default_game():
    if os.environ.get('WOTR_GAME'):
        return Path(os.environ['WOTR_GAME'])
    try:
        import winreg
        key = r'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1184370'
        with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, key) as handle:
            return Path(winreg.QueryValueEx(handle, 'InstallLocation')[0])
    except (ImportError, OSError):
        return None


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def inputs(game):
    data = game / 'Wrath_Data'
    return {'assembly': data / 'Managed/Assembly-CSharp.dll',
            'dnlib': data / 'Managed/UnityModManager/dnlib.dll',
            'reader': TOOLS / 'WotrMetadata.cs', 'assets': game / 'blueprints.zip',
            **{lang: data / 'StreamingAssets/Localization' / (lang + '.json') for lang in LANGS}}


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as f:
        for block in iter(lambda: f.read(1 << 20), b''):
            h.update(block)
    return h.hexdigest()


def fingerprint(game, deep=False):
    result = {}
    for tag, path in inputs(game).items():
        st = path.stat()
        result[tag] = [str(path), st.st_size, st.st_mtime_ns]
        if deep:
            result[tag].append(digest(path))
    return result


def import_api(db, files, work):
    compiler = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    shutil.copyfile(files['dnlib'], work / 'dnlib.dll')
    subprocess.run([compiler, '/nologo', '/out:' + READER, '/r:dnlib.dll', files['reader']],
                   cwd=work, check=True)
    with (work / 'symbols.tsv').open('wb') as f:
        subprocess.run([work / READER, files['assembly']], cwd=work, stdout=f, check=True)
    with (work / 'symbols.tsv').open(encoding='utf-8-sig') as f:
        for line in f:
            kind, *row = line.rstrip('\r\n').split('\t')
            if kind == 'T':
                db.execute('INSERT INTO api VALUES(?,?,?,?,?)', row)
            else:
                db.execute('INSERT INTO member VALUES(?,?,?,?)', row)


def import_assets(db, files):
    texts = {lang: load(files[lang])['strings'] for lang in LANGS}
    for lang, entries in texts.items():
        counts = collections.Counter((key, word) for s in entries.values() if isinstance(s, str)
            for key, word in re.findall(r'\{g\|([^{}]+)\}([^{}]{1,64})\{/g\}', s))
        db.executemany('INSERT INTO term VALUES(?,?,?,?)',
                       ((lang, key, word, n) for (key, word), n in counts.items()))
    with zipfile.ZipFile(files['assets']) as archive:
        for f in archive.infolist():
            if not f.filename.endswith('.jbp'):
                continue
            obj = json.loads(archive.read(f))
            d = obj['Data']
            name = f.filename.rsplit('/', 1)[-1][:-4]
            keys = [d.get(k) for k in ('m_DisplayNameText', 'm_DisplayName', 'm_EnchantName', 'LocalizedName')]
            key = next((x.get('m_Key') or (x.get('Shared') or {}).get('stringkey')
                        for x in keys if isinstance(x, dict) and (x.get('m_Key') or x.get('Shared'))), None)
            labels = [texts[lang].get(key, '') for lang in LANGS]
            kind = d.get('$type', '').split(', ')[-1]
            db.execute('INSERT INTO bp VALUES(?,?,?,?,?,?)',
                       (obj['AssetId'], name, f.filename, kind, *labels))
            for c in d.get('Components') or []:
                if isinstance(c, dict) and '$type' in c:
                    uid, _, typ = c['$type'].partition(', ')
                    db.execute('INSERT INTO component VALUES(?,?,?)', (typ, uid, obj['AssetId']))


def rebuild(game):
    files = inputs(game)
    stamps = fingerprint(game, True)
    CACHE.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=CACHE) as tmp:
        work = Path(tmp).resolve()
        db = sqlite3.connect(work / DB.name)
        try:
            db.executescript("""
                CREATE TABLE meta(inputs TEXT, helper TEXT);
                CREATE TABLE api(id INTEGER PRIMARY KEY,name TEXT COLLATE NOCASE,full TEXT COLLATE NOCASE,
                                 base TEXT, typeid TEXT COLLATE NOCASE);
                CREATE TABLE member(id INTEGER,name TEXT COLLATE NOCASE,kind TEXT,sig TEXT);
                CREATE TABLE bp(guid TEXT PRIMARY KEY COLLATE NOCASE,name TEXT COLLATE NOCASE,path TEXT,
                                kind TEXT,zh TEXT COLLATE NOCASE,en TEXT COLLATE NOCASE);
                CREATE TABLE component(name TEXT COLLATE NOCASE,typeid TEXT COLLATE NOCASE,guid TEXT COLLATE NOCASE);
                CREATE TABLE term(lang TEXT,key TEXT COLLATE NOCASE,word TEXT COLLATE NOCASE,n INTEGER);
            """)
            db.execute('PRAGMA user_version = ' + str(SCHEMA))
            import_api(db, files, work)
            db.execute('INSERT INTO meta VALUES(?,?)', (json.dumps(stamps), digest(work / READER)))
            import_assets(db, files)
            db.executescript("""
                CREATE INDEX api_name ON api(name);
                CREATE INDEX api_full ON api(full);
                CREATE INDEX api_type ON api(typeid);
                CREATE INDEX member_id ON member(id);
                CREATE INDEX member_name ON member(name);
                CREATE INDEX bp_name ON bp(name);
                CREATE INDEX bp_zh ON bp(zh);
                CREATE INDEX bp_en ON bp(en);
                CREATE INDEX component_name ON component(name);
                CREATE INDEX component_type ON component(typeid);
                CREATE INDEX component_bp ON component(guid);
            """)
            if db.execute('PRAGMA quick_check').fetchone()[0] != 'ok':
                raise ValueError('SQLite check failed')
            for name, before in fingerprint(game).items():
                if before != stamps[name][:3]:
                    raise ValueError(name + ' changed while indexing')
            db.commit()
        finally:
            db.close()
        for name in ('dnlib.dll', READER, DB.name):
            os.replace(work / name, CACHE / name)
    print('已更新', DB)


def check_cache(db, game, deep):
    if db.execute('PRAGMA user_version').fetchone()[0] != SCHEMA:
        raise ValueError('索引格式已变，请执行 rebuild')
    stamps = json.loads(db.execute('SELECT inputs FROM meta').fetchone()[0])
    changed = [key for key, value in fingerprint(game, deep).items()
               if stamps.get(key, [])[:len(value)] != value]
    if changed:
        raise ValueError('索引已过期，变化项 ' + ', '.join(changed) + '。请执行 rebuild')
    return stamps


def status(db, game, deep):
    stamps = check_cache(db, game, deep)
    print('游戏索引有效', 'SHA-256 已核对' if deep else '路径、大小与时间已核对', DB)
    print(' | '.join(f'{table} {db.execute("SELECT count(*) FROM " + table).fetchone()[0]}'
                     for table in ('api', 'member', 'bp', 'component', 'term')))
    print('Assembly-CSharp SHA-256', stamps['assembly'][-1])
    print('blueprints.zip SHA-256', stamps['assets'][-1])
    cfg = resonance()
    print('当前仓库', load(CONTENT / 'Info.json')['Version'], len(cfg['items']), '件',
          len(cfg['sets']), '系', len(cfg['tiers']), '档')
    for name in ('WeaponFocusPlus', 'FeatTaxStandalone', 'WorldCrawl', 'TabletopTweaks-Base'):
        info = game / 'Mods' / name / 'Info.json'
        if info.is_file():
            print('本机文件', name, load(info).get('Version', '?'))


def lookup(db, mode, key, match, limit):
    # Exact hits first. The fallback is a literal substring, including underscores.
    cols = {'api': ('name', 'full', 'typeid'), 'member': ('name',),
            'component': ('name', 'typeid'), 'bp': ('name', 'guid', 'zh', 'en'),
            'term': ('key', 'word')}[mode]
    cols_sql = {'api': 'x.*', 'member': 'a.full,x.kind,x.sig',
                'component': 'DISTINCT x.name,x.typeid,b.guid,b.path',
                'bp': 'x.*', 'term': 'x.lang,x.key,x.word,x.n'}[mode]
    join = {'component': ' JOIN bp b ON b.guid=x.guid',
            'member': ' JOIN api a ON a.id=x.id'}.get(mode, '')
    order = {'bp': 'length(x.path),x.path', 'term': 'x.n DESC',
             'component': 'length(b.path),b.path', 'api': 'length(x.full),x.full',
             'member': 'a.full,x.sig'}[mode]
    for exact in (True, False):
        tests = [f'x.{c} = :k' if exact else f'instr(lower(x.{c}), lower(:k))' for c in cols]
        if mode == 'bp' and not exact:
            tests.append('instr(lower(x.path), lower(:k))')
        query = f'SELECT {cols_sql} FROM {mode} x{join} WHERE (' + ' OR '.join(tests) + ')'
        if mode == 'member' and match:
            query += ' AND instr(lower(a.full),lower(:filter))'
        if mode == 'bp' and match:
            query += ' AND instr(lower(x.path),lower(:filter))'
        rows = db.execute(query + ' ORDER BY ' + order + ' LIMIT :n',
                          {'k': key, 'filter': match, 'n': limit}).fetchall()
        if rows:
            break
    for row in rows:
        if mode == 'api':
            ident, name, full, base, uid = row
            yield full + (f'  TypeId={uid}' if uid else '') + f' ← {base}'
            if exact or match:
                visited = set()
                while ident not in visited:
                    visited.add(ident)
                    for kind, sig in db.execute(
                            'SELECT kind,sig FROM member WHERE id=? AND name NOT LIKE ? '
                            'AND instr(lower(sig),lower(?)) ORDER BY name = ? DESC, rowid LIMIT ?',
                            (ident, '%k__BackingField', match or '', match or '', limit)):
                        sig = sig.removeprefix('CompilerControlled, ')
                        prefix = '' if ident == row[0] else '基类 ' + full + '  '
                        yield f'  {prefix}{kind}  {sig}'
                    if not match:
                        break
                    parent = db.execute('SELECT id,full,base FROM api WHERE full=?',
                                        (base.split('<')[0],)).fetchone()
                    if not parent:
                        break
                    ident, full, base = parent
        elif mode == 'bp':
            uid, name, path, kind, zh, en = row
            yield f'{name}  {zh}  {en}  {kind}  {uid}  {path}'
            if exact:
                parts = [c[0] for c in db.execute('SELECT DISTINCT name FROM component WHERE guid=?', (uid,))]
                if parts:
                    yield '  ' + ', '.join(parts)
        else:
            yield '  '.join(map(str, row))


def read_il(db, game, typ, method, match):
    helper = CACHE / READER
    if not helper.is_file() or not (CACHE / 'dnlib.dll').is_file():
        raise ValueError('缺少本地读取工具，请执行 rebuild')
    helper_hash = db.execute('SELECT helper FROM meta').fetchone()[0]
    if digest(helper) != helper_hash or digest(CACHE / 'dnlib.dll') != digest(inputs(game)['dnlib']):
        raise ValueError('本地读取工具已变化，请执行 rebuild')
    res = subprocess.run([helper, inputs(game)['assembly'], typ, method],
                         stdout=subprocess.PIPE, encoding='utf-8')
    if res.returncode not in (0, 1):
        raise ValueError('无法读取方法体')
    signature = None
    for line in res.stdout.splitlines():
        if not line.startswith('IL_'):
            signature = line
        elif not match or match.casefold() in line.casefold():
            if signature:
                yield signature
                signature = None
            yield line


def resonance():
    return load(CONTENT / 'data/resonance.json')


def matches(key, values):
    return any(key.casefold() in s.casefold() for s in values)


def sources(key, match=None):
    for folder in ('src', 'tests', 'tools'):
        for path in sorted((ROOT / folder).rglob('*')):
            if path.suffix not in ('.cs', '.py') or {'obj', 'bin', 'index'} & set(path.parts):
                continue
            if match and not matches(match, [path.name]):
                continue
            for num, line in enumerate(path.read_text('utf-8-sig').splitlines(), 1):
                if matches(key, [line]):
                    yield f'{path.relative_to(ROOT).as_posix()}:{num}  {line.strip()}'


def sets(key):
    cfg = resonance()
    for num, name in enumerate(cfg['sets']):
        if key != str(num) and not matches(key, [name, cfg['setsEn'][num]]):
            continue
        yield f's={num}  {name}  {cfg["setsEn"][num]}'
        for index, tier in enumerate(cfg['tiers']):
            if tier['s'] == num:
                yield f'  [{index}] {tier["need"]}点 {tier["title"]} {tier["id"]}  {tier["desc"]}'
        yield '  ' + '、'.join(f'{i["name"]}+{i["p"][num]}' for i in cfg['items'] if i['p'][num])


def items(key):
    cfg = resonance()
    by_id = {i['id']: i for i in cfg['items']}
    hits = []
    tree = CONTENT
    manifest = load(tree / 'data/manifest.json')
    for i in manifest['items']:
        names = [i[k] for k in ('cn', 'en', 'slug', 'guid')]
        if matches(key, names + [i['shop']]):
            hits.append((key.casefold() not in [s.casefold() for s in names], tree, i, manifest))
    for partial, tree, i, manifest in sorted(hits, key=lambda t: t[0]):
        slug, guid = i['slug'], i['guid']
        yield f'{i["cn"]}  {slug}  {guid}  {i["shop"]}  {i["cost"]} G'
        if partial and len(hits) > 1:
            continue
        yield f'  {tree.name}/blueprints/{slug}.{guid}.jbp'
        row = by_id[guid]
        points = [f'{cfg["sets"][s]} +{n}' + (' 核心' if s in row.get('cores', [row.get('core')]) else '')
                  for s, n in enumerate(row['p']) if n]
        yield '  ' + ('全系通用' if row['universal'] else ' | '.join(points) or '无共鸣点')
        for entry in i.get('tiers') or [i['static']]:
            head = f'T{entry["stage"]}' if 'stage' in entry else '静态'
            yield f'  {head}  feature={entry["feature"]}  enchant={entry["enchant"]}'
            for aid in entry.get('abilities') or []:
                yield '    ability=' + str(aid)
            effect = cfg.get('party', {}).get(entry['feature'])
            if effect:
                yield '    party=' + effect
        kinds = sorted({m['kind'] for m in manifest['mechanics'] if m.get('slug') == slug})
        if kinds:
            yield '  机制 ' + ', '.join(kinds)
        yield from itertools.islice(sources('"' + slug), 4)


def mod_blueprints(key, match):
    tree = CONTENT
    for path in sorted((tree / 'blueprints').glob('*.jbp')):
        if not matches(key, [path.name]):
            continue
        d = load(path)['Data']
        yield f'{path.relative_to(ROOT).as_posix()}  {d["$type"].split(", ")[-1]}'
        for c in d.get('Components') or []:
            if match and not matches(match, [c['$type']]):
                continue
            details = ' '.join(f'{k}={v}' for k, v in c.items()
                               if k not in ('$type', 'name', 'm_Flags') and isinstance(v, (str, int)))
            yield '  ' + c['$type'].split(', ')[-1] + '  ' + details


def topics(key):
    s = (ROOT / 'docs/wotr-index.md').read_text('utf-8-sig')
    for block in s.split('\n### ')[1:]:
        block = block.split('\n## ')[0].strip()
        if not key:
            yield block.splitlines()[0]
        elif matches(key, [block]):
            for line in block.splitlines():
                yield from filter(None, re.split(r'(?<=。)', line))


def field(db, game, key, attr):
    paths = db.execute('SELECT path FROM bp WHERE name=? OR guid=? OR path=?',
                       (key, key, key)).fetchall()
    if len(paths) > 8:
        raise ValueError('同名项超过 8 个，请用 GUID 或完整蓝图路径')
    with zipfile.ZipFile(inputs(game)['assets']) as z:
        for path, in paths:
            value = json.loads(z.read(path))['Data']
            for segment in attr.split('.'):
                try:
                    value = value[int(segment)] if isinstance(value, list) else value[segment]
                except (KeyError, ValueError, TypeError, IndexError):
                    break
            else:
                yield path + '  ' + attr + ' = ' + json.dumps(value, ensure_ascii=False)


def main():
    parser = argparse.ArgumentParser(description='英雄无敌装备 · WotR 本地查询',
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""status [--deep] | rebuild                检查或重建游戏索引
api 类型名 [成员关键词] | member 成员 [类名片段]
il 类型名 方法名 [指令关键词]              按需读本机方法，访问器用 get_*
bp 原版名或GUID或译名 [路径片段] | field 原版名或GUID 字段路径
component 组件名或TypeId | term 术语       实例与双语百科链接
item 装备名或商店 | set 共鸣名或编号       实时读取仓库数据
mod 蓝图名或GUID [组件名] | src 关键词 [文件名片段]
topic [关键词]                            复用笔记与已知陷阱
示例  python tools/wotr.py topic 护甲
      python tools/wotr.py api RuleCalculateWeaponStats Critical""")
    parser.add_argument('mode', nargs='?', default='status',
                        choices='status rebuild api member il bp field component term item set mod src topic'.split())
    parser.add_argument('query', nargs='*')
    parser.add_argument('--game', type=Path, default=default_game())
    parser.add_argument('--deep', action='store_true', help='额外核对所有输入文件的 SHA-256')
    parser.add_argument('-n', '--limit', type=int, default=16, help='结果行数，默认 16')
    parser.add_argument('--width', type=int, default=260, help='每行最大字符数，0 表示不限')
    args = parser.parse_intermixed_args()
    mode, terms = args.mode, args.query
    lo, hi = {'status': (0, 0), 'rebuild': (0, 0), 'il': (2, 3), 'field': (2, 2),
              'topic': (0, 1)}.get(mode, (1, 1 if mode in ('term','set','item','component') else 2))
    if not lo <= len(terms) <= hi or args.limit < 1 or args.width < 0:
        parser.error('请核对查询参数，详见 --help')
    key, match, extra = (terms + [None] * 3)[:3]
    if mode in ('bp', 'mod', 'field', 'item') and key.startswith('!bp_'):
        key = key[4:]
    live = {'item': (items, key), 'set': (sets, key), 'mod': (mod_blueprints, key, match),
            'src': (sources, key, match), 'topic': (topics, key)}
    if mode in live:
        func, *query = live[mode]
        return display(func(*query), args)
    if args.game is None:
        parser.error('请用 --game 或 WOTR_GAME 指定游戏目录')
    game = args.game.resolve()
    if mode == 'rebuild':
        rebuild(game)
    if not DB.is_file():
        raise ValueError('缺少本地索引，请执行 python tools/wotr.py rebuild')
    db = sqlite3.connect(DB.as_uri() + '?mode=ro', uri=True)
    try:
        if mode in ('status', 'rebuild'):
            return status(db, game, args.deep)
        check_cache(db, game, args.deep)
        if mode == 'il':
            result = read_il(db, game, key, match, extra)
        elif mode == 'field':
            result = field(db, game, key, match)
        else:
            result = lookup(db, mode, key, match, args.limit + 1)
        return display(result, args)
    finally:
        db.close()


def display(rows, args):
    found = False
    for i, line in enumerate(rows):
        found = True
        if i == args.limit:
            print('… 更多结果可用 -n 扩展或加关键词筛选')
            break
        line = line.replace('\r', '').replace('\n', ' ')
        if 0 < args.width < len(line):
            # Preserve the type or IL offset and the trailing method or path.
            tail = args.width // 3
            line = line[:args.width - tail - 1] + '…' + (line[-tail:] if tail else '')
        print(line)
    if not found:
        print('未找到匹配项', file=sys.stderr)
        return 1
    return 0


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError, sqlite3.Error, subprocess.CalledProcessError, zipfile.BadZipFile) as ex:
        sys.exit('查询失败  ' + str(ex))
