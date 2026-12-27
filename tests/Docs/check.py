"""Check the guide links, published runs and trial archive without launching the game."""
from collections import Counter
from hashlib import sha256
from pathlib import Path
from urllib.parse import unquote, urlsplit
import argparse
import csv
import gzip
import json
import re
import zipfile


ROOT = Path(__file__).resolve().parents[2]
OUT, TEST = ROOT / 'output', ROOT / 'tests/Campaign'


def read(path):
    return path.read_text(encoding='utf8')


def check_links():
    links = 0
    broken = []
    for path in ROOT.rglob('*.md'):
        if set(path.relative_to(ROOT).parts) & {'tmp', 'bin', 'obj', '.git'}:
            continue
        for match in re.finditer(r'\]\(([^\n)]+)\)', read(path)):
            item = urlsplit(match.group(1))
            if item.scheme or not item.path:
                continue
            links += 1
            dest = (path.parent / unquote(item.path)).resolve()
            if not dest.is_file() or not dest.is_relative_to(ROOT):
                broken.append((str(path.relative_to(ROOT)), item.path))
    assert not broken, broken
    return links


def archive(*, current_only=False):
    manifest = ROOT / 'TeaParty.json'
    version = json.loads(read(manifest))['version']
    assert version in read(ROOT / 'README.md')
    meta = [json.loads(read(TEST / 'results' / group / 'config.json')) for group in ('after', 'a10')]
    for key in ('version', 'TeaParty', 'TeaProbe', 'game', 'BaseLib', 'routes'):
        assert meta[0][key] == meta[1][key], key
    probes = {meta[0]['TeaProbe']}
    for name in ('focused', 'replay', 'late', 'paper/free', 'paper/boss', 'paper/sketch'):
        item = json.loads(read(TEST/'results'/name/'config.json'))
        assert set(item) == set(meta[0])
        assert all(item[k] == meta[0][k] for k in item if k != 'TeaProbe')
        if name == 'replay':
            assert item == meta[0]
        else:
            assert item['TeaProbe'] not in probes
            probes.add(item['TeaProbe'])
    tested = meta[0]['version']
    assert tested == 'v0.2.4'
    assert all(tested in read(ROOT / name) for name in ['小菜茶会.md', '卡牌附录.md'])
    assert sha256((TEST / 'routes.txt').read_bytes()).hexdigest() == meta[0]['routes']
    names = set()
    for line in read(OUT / 'SHA256SUMS').splitlines():
        checksum, path = line.split()
        assert sha256((OUT / path).read_bytes()).hexdigest() == checksum
        names.add(path)
    assert names == {p.name for glob in ('TeaParty-*.zip','P塔高手-*.zip') for p in OUT.glob(glob)}
    number = version.removeprefix('v')
    if json.loads(read(manifest))['name'] == 'P塔高手':
        assert f'P塔高手-{number}.zip' in names
        assert (OUT/f'P塔高手-{number}.zip').read_bytes() == (OUT/f'TeaParty-{number}.zip').read_bytes()

    def package(tag):
        filename = f'TeaParty-{tag.removeprefix("v")}.zip'
        assert filename in names
        with zipfile.ZipFile(OUT / filename) as z:
            assert sorted(z.namelist()) == ['TeaParty/TeaParty.dll', 'TeaParty/TeaParty.json']
            raw = z.read('TeaParty/TeaParty.json')
            info = json.loads(raw)
            assert info['id'] == 'TeaParty' and info['version'] == tag
            dll = z.read('TeaParty/TeaParty.dll')
            assert dll.startswith(b'MZ')
            return raw, sha256(dll).hexdigest()

    if not current_only:
        assert package(tested)[1] == meta[0]['TeaParty']
    current, digest = package(version)
    assert current == manifest.read_bytes()
    built = ROOT / 'bin/Release/net9.0/TeaParty.dll'
    if built.is_file():
        assert digest == sha256(built.read_bytes()).hexdigest(), '当前安装包与 Release 构建不一致'
    if version != tested:
        assert digest != meta[0]['TeaParty'], '不能把上一次实测的 DLL 重新标为新版'
    historical = '历史安装包未核对' if current_only else '历史安装包已核对'
    return f'当前安装包 {version} · 调平后实测 {tested}（{historical}）'


def reports():
    content = read(OUT / '茶会爬塔实测.html')
    data = json.loads(content.split('<script id="data" type="application/json">', 1)[1].split('</script>', 1)[0])
    samples = read(TEST / '复跑种子.txt').splitlines()
    guide = read(TEST / '试跑手册.md')
    assert len(samples) == len(data['routes']) == 21
    group = data['groups']['after']
    for index, (route, sample) in enumerate(zip(data['routes'], samples)):
        i = group['examples'][index]
        seed = group['seeds'][i]
        assert sample == ','.join([route['key'], route['title'], seed])
        assert f'茶会爬塔实测.html#after/{index}/{seed})' in guide
        row = group['records'][index][i]
        assert row[1] and row[23] and row[15] and row[13] and row[5] >= 3
        assert len(row[25]) == 5
        picks = {pick for _, _, pick in row[25]}
        assert picks.intersection(route['setup']) and picks.intersection(route['payoff'])
    expected = Counter()
    for k, total in [('before', 5040), ('after', 5040), ('a10', 1260)]:
        g = data['groups'][k]
        cfg = json.loads(read(TEST / 'results' / k / 'config.json'))
        assert g['version'] == cfg['version'] and g['level'] == cfg['ascension']
        expected[g['title']] = total
        assert total == g['total']['n'] == sum(map(len, g['records']))
        assert len(g['records']) == len(g['stats']) == 21
        for rows, stats in zip(g['records'], g['stats']):
            assert len(g['seeds']) == len(rows) == stats['n']
            assert sum(row[1] for row in rows) == stats['win']
            assert sum(bool(row[11]) for row in rows) == stats['met']
            assert sum(len(row[25]) == 5 for row in rows) == stats['draft']['eligible']
            assert sum(stats['losses']) + stats['win'] == stats['n']
            assert all((row[26] == -1) == row[1] for row in rows)
            assert all(sum(row[26]==i for row in rows)==n for i,n in enumerate(stats['losses']))
            for row in rows:
                assert bool(row[27]) == bool(row[9]) == (row[0] == 4)
                if not row[27]:
                    continue
                assert len(row[27]) == 5 and len(row[21]) == row[22][2] + 3 + int(bool(row[11]))
                assert row[21][row[22][2]] == row[27][1]
                assert row[21][row[22][2] + 1] == row[9]
                assert row[21][row[22][2] + 2] == row[11]
    for name in ('逐局摘要', '流派明细', '选牌机会'):
        with (TEST / (name + '.csv')).open(encoding='utf-8-sig', newline='') as handle:
            rows = csv.reader(handle)
            width = len(next(rows))
            got = Counter()
            for row in rows:
                assert len(row) == width
                got[row[0]] += 1
            assert got == (expected if name == '逐局摘要' else Counter({key: 21 for key in expected}))
    after = data['groups']['after']
    paper = data['paper']
    assert paper['source'] == sha256((TEST/'results/after/runs.jsonl.gz').read_bytes()).hexdigest()
    assert paper == json.loads(read(TEST/'results/paper/detail.json'))
    eligible = set()
    for i, runs in enumerate(after['records']):
        for seed, row in zip(after['seeds'], runs):
            if any(turn[6] for turn in row[17]):
                eligible.add((i,seed))
    keys = set()
    for tag, runs in paper['runs'].items():
        idx, seed = tag.split('/')
        idx = int(idx)
        keys.add((idx,seed))
        base = after['records'][idx][after['seeds'].index(seed)]
        assert len(runs) == 3 and runs[0][:2] == [base[6],base[12]]
        assert runs[1][3] == 0 and runs[2][3] == runs[2][4]
        start = next(t for t in base[17] if t[6])
        for hp, enemy, rounds, picked, actions, turns in runs:
            assert turns[0][:4] == [start[0],start[1],start[3],start[6]]
            assert turns[-1][0] == rounds and 0 <= picked <= actions
    assert keys and keys <= eligible
    # These two examples are described turn by turn in the balance notes.
    free, attack, cover = paper['runs']['17/TEACUP144']
    assert free == cover and free[0:3] == [1,0,10] and attack[0] == 0 and attack[2] == 8
    first = free[5][0]
    assert first[:6] == [8,11,109,22,['C15+','U05@','C20+'],6]
    assert any(paper['events'][tag]=='mkk' and n==6 and end and not left
               for tag,n,end,left in first[7])
    free, attack, cover = paper['runs']['18/TEACUP178']
    assert free == attack and attack[0:3] == [19,0,11] and cover[0:3] == [0,57,11]
    assert attack[5][0][:5] == [11,19,84,22,['C16','U01','C01','C04+']]
    for name, count in [('混搭对照',21),('画稿对照',21),('画稿逐局',len(eligible))]:
        with (TEST/(name+'.csv')).open(encoding='utf-8-sig',newline='') as handle:
            rows = list(csv.reader(handle))
        assert len(rows) == count+1 and len(set(map(len,rows))) == 1
        if name == '画稿逐局':
            assert sum(row[3]=='通过' for row in rows[1:]) == len(keys)
    hard = data['groups']['a10']
    double = read(TEST/'进阶请柬.md')
    second = set()
    for i, (route, runs) in enumerate(zip(data['routes'], hard['records'])):
        for seed, row in zip(hard['seeds'], runs):
            if sum(fight[0] == 3 for fight in row[18]) == 2:
                assert f'茶会爬塔实测.html#a10/{i}/{seed})' in double
                second.add(','.join([route['key'], route['title'], seed]))
    assert second and second == set(read(TEST/'进阶复跑种子.txt').splitlines())
    with gzip.open(TEST/'results/ending/runs.jsonl.gz','rt',encoding='utf8') as f:
        endings = list(map(json.loads, f))
    assert Counter(row['ascension'] for row in endings) == {0:21,10:5}
    assert all(row['won'] and row['ending'] and row['acts']==row['act']==3
               and not row['paryiStart'] and not row['gateStart'] for row in endings)
    native = read(TEST/'三幕结局.md')
    assert native.count('\n| 0 | ') == 21 and native.count('\n| 10 | ') == 5
    for name, count in [('focused',5040),('replay',21),('late',21),('late10',len(second)),('first10',len(second))] + [
            ('paper/'+kind,len(eligible)) for kind in ('free','boss','sketch')]:
        with gzip.open(TEST/'results'/name/'runs.jsonl.gz','rb') as f:
            assert sum(1 for _ in f) == count
    assert sum(len(v)-1 for v in data['previous'].values()) == 64
    print(f'画稿对照 {len(keys)}/{len(eligible)} 组 · 限抓 5,040 局 · 示例与延后接取各 21 局 · 进阶 10 延后两组各 {len(second)} 局 · 原版三幕结局 {len(endings)} 局')
    return sum(expected.values())


if __name__ == '__main__':
    if not __debug__:
        raise SystemExit('请使用默认 Python 模式以保留检查')
    parser = argparse.ArgumentParser(description='检查本地文档、安装包和对局记录')
    parser.add_argument('--current-only', action='store_true', help='使用公开源码和当前安装包，无需 v0.2.4 安装包')
    args = parser.parse_args()
    print(f'{check_links()} 个本地链接 · {archive(current_only=args.current_only)} · {reports():,} 局 · 21 条示例')
