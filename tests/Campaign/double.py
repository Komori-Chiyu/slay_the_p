"""Replay every A10 attempt that actually entered the second act III boss."""
from collections import Counter
from pathlib import Path
import argparse
import gzip
import json
import shutil

from report import THIRD_BOSSES, NAMES
from play import HERE, ROUTES, assert_valid, key


def encounters(row):
    return [f for f in row['fights'] if f['act'] == 3 and f['kind'] == 'Boss']


def load(folder, select):
    assert not (folder / 'incomplete.txt').exists()
    meta = json.loads((folder / 'config.json').read_text())
    assert meta['ascension'] == 10 and meta['opening'] == 'native'
    out = {}
    seen = set()
    with gzip.open(folder / 'runs.jsonl.gz', 'rt', encoding='utf8') as stream:
        for raw in stream:
            r = json.loads(raw)
            assert_valid(r)
            k = key(r)
            assert k not in seen and r['ascension'] == 10 and r['secondBoss']
            seen.add(k)
            if not select or len(encounters(r)) == 2:
                out[k] = r
    if select:
        seeds = {k[2] for k in seen}
        assert seen == {(hero, plan, seed) for hero, plan in ROUTES for seed in seeds}
    assert out
    return meta, out


def prefix(row, floor):
    # A room is logged after taking rewards. The fight is logged before them.
    return (row['path'][:floor-1], [x for x in row['fights'] if x['floor']<=floor],
            [x for x in row['offers'] if x['floor']<floor],
            [x for x in row['decisions'] if x['floor']<floor])


def save(source, dest):
    dest.mkdir(parents=True, exist_ok=True)
    for name in ('runs.jsonl.gz', 'config.json'):
        if (source / name).resolve() != (dest / name).resolve():
            shutil.copyfile(source / name, dest / name)


def publish(source, delayed, folder, only, earlier):
    meta, origin = load(source, True)
    ordered = sorted(origin, key=lambda k: (k[2], ROUTES.index(k[:2])))
    folder.mkdir(parents=True, exist_ok=True)
    (folder / '进阶复跑种子.txt').write_text(''.join(','.join(k)+'\n' for k in ordered), encoding='utf8')
    print('A10 reached second boss', len(origin))
    if only:
        return
    cohorts = [origin]
    probes = {meta['TeaProbe']}
    for pos, path in enumerate((earlier, delayed)):
        other, replay = load(path, False)
        assert origin.keys() == replay.keys()
        probes.add(other['TeaProbe'])
        other['TeaProbe'] = meta['TeaProbe']
        assert meta == other
        for row in replay.values():
            at = row.pop('lateFloor')
            rooms = encounters(row)
            assert at and at == rooms[pos]['floor']
            if len(rooms)==2:
                assert rooms[1]['floor']==rooms[0]['floor']+1
                assert rooms[1]['id']==row['secondBoss']
                assert row['act']==3 or rooms[1]['floor']==row['finishes'][2]
        cohorts.append(replay)
    assert len(probes)==3
    totals, body = [], []
    diffs, paired = Counter(), Counter()
    for name, data in zip(('第一幕首次战斗','第三幕第一位','第三幕第二位'),cohorts):
        seen = picked = 0
        for k in ordered:
            r = data[k]
            room = encounters(r)[0]['floor']
            assert prefix(r, room) == prefix(origin[k], room), ('首领奖励前不一致', k)
            offers = [o for o in r['offers'] if o['floor']==room]
            seen += any(o['ids'] and all(i.startswith('R') for i in o['ids']) for o in offers)
            picked += any(o['pick'] for o in offers)
        entered = sum(r['act']==4 for r in data.values())
        wins = sum(r['won'] for r in data.values())
        same = sum(data[k]==origin[k] for k in ordered)
        totals.append(f'| {name} | {seen} | {picked} | {entered} | {wins} | {same} |')
        print(name, 'rare', seen, 'picks', picked, 'matched', same, 'act4', entered, 'wins', wins)
    for k in ordered:
        hero, plan, seed = k
        a, b, c = (d[k] for d in cohorts)
        x, y = encounters(a)
        gold = a['path'][x['floor']-1]['gold'] - c['path'][x['floor']-1]['gold']
        diffs[gold] += 1
        paired[a['won'], c['won']] += 1
        bosses = ' → '.join(THIRD_BOSSES[f['id']] for f in (x,y))
        url = f'../../output/茶会爬塔实测.html#a10/{ROUTES.index(k[:2])}/{seed}'
        def result(r):
            if r['won']:
                return f"通关 · 剩 {r['hp']}"
            if r['paryiStart']:
                return '止步帕里'
            if r['gateStart']:
                return '止步双精英'
            return '止步第二位' if len(encounters(r))==2 else '止步第一位'
        body.append(f'| {NAMES[hero]} · {plan} | [{seed}]({url}) | {bosses} | {x["hp"]} | '
                    f'{gold:+} | {result(a)} | {result(b)} | {result(c)} |')
    distribution = '，'.join(f'{n} 局多 {amount} 金' for amount,n in sorted(diffs.items()))
    lines = [
        '# 进阶 10 · 什么时候接请柬', '',
        '**想打第四幕，建议在第三幕第一位首领战结束前确认。** 等到第二位再接也能进入第四幕，但第一场已经结算，无法补领那场的奖励。', '',
        f'取进阶 10 正式记录里打到第二场首领战的全部 {len(origin)} 局，各从头复跑两次。'
        '一次在第一位首领战接取，另一次在第二位接取。两次复跑都连续触发两次接取，检查前三幕保持原样、第四幕只增加一次。', '',
        '## 接取时点与第一位首领的奖励', '',
        '| 接取时点 | 出现稀有牌选项 | 实际拿牌 | 过第三幕 | 通关 | 与原局逐字段一致 |',
        '|---|---:|---:|---:|---:|---:|', *totals, '',
        '三组在第一位首领奖励前的走图、选项、选牌与战斗记录相同。只在复跑中额外记录的接取楼层不计入比对。'
        '本体在发放默认首领奖励时会检查当前幕是否为最后一幕。接下请柬后第三幕还有下一幕，因此可以结算首领奖励。'
        '等到第二位才接，第一位倒下时仍是最后一幕。', '',
        f'与等到第二位才接相比，原局在第一位首领房间结算后，{distribution}。'
        f'原局与最晚接取都赢了 {paired[True, True]} 局，只有原局赢的有 {paired[True,False]} 局，'
        f'只有最晚接取赢的有 {paired[False,True]} 局。'
        '获得奖励也会改变后面的牌组、抽取结果和操作。样本已按到达地点筛选，复跑不计入通关率。', '',
        '## 逐局查看', '',
        '点种子查看原局。生命取第一位首领战结束的数值。金币差为原局减去最晚接取时该房间结算后的余额。', '',
        '| 路线 | 原局 | 第三幕首领 | 生命 | 金币差 | 第一幕接 | 第一位接 | 第二位接 |',
        '|---|---|---|---:|---:|---|---|---|', *body, '',
        '[普通难度晚接](晚接请柬.md)　·　[种子](进阶复跑种子.txt)　·　[原局](results/a10/runs.jsonl.gz)　·　'
        '[第一位接](results/first10/runs.jsonl.gz)　·　[第二位接](results/late10/runs.jsonl.gz)', ''
    ]
    (folder / '进阶请柬.md').write_text('\n'.join(lines), encoding='utf8')
    save(earlier, folder/'results/first10')
    save(delayed, folder/'results/late10')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='核对进阶 10 第三幕第二位首领战才接请柬的实际结果')
    parser.add_argument('--source', type=Path, default=HERE / 'results/a10')
    parser.add_argument('--first', type=Path, default=HERE / 'results/first10')
    parser.add_argument('--late', type=Path, default=HERE / 'results/late10')
    parser.add_argument('--folder', type=Path, default=HERE)
    parser.add_argument('--seeds-only', action='store_true')
    args = parser.parse_args()
    publish(args.source, args.late, args.folder, args.seeds_only, args.first)
