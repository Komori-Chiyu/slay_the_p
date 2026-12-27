"""Compare a flexible and a more restrictive draft on paired game seeds."""
from collections import Counter
from pathlib import Path
import argparse
import gzip
import json
from report import (CATS, NAMES, DEFS, HERE, ROUTES, Cohort, check_pairs, compare,
                    pair_counts, savecsv, pct, val)


def on_route(hero, plan):
    return {i for i, card in CATS[hero].items() if i[0] in 'CUR' and plan in card[4].split('/')}


def choices(hero, plan):
    return on_route(hero, plan) | on_route(hero, '通用')


def audit(path):
    """Check every logged optional reward choice, including late floors."""
    seen, forced, off = 0, 0, 0
    allow = {key: choices(*key) for key in ROUTES}
    with gzip.open(path, 'rt', encoding='utf8') as results:
        for line in results:
            row = json.loads(line)
            h, p = row['hero'], row['plan']
            for reward in row['offers']:
                must, pick = reward['mustPick'], reward['pick']
                seen += 1
                if must:
                    forced += 1
                if pick and pick in CATS[h] and pick[0] in 'CUR' and pick not in allow[h,p]:
                    assert must, (h, p, row['seed'], reward)
                    off += 1
    return seen, forced, off


def together(rows, h, p):
    """End deck plus actual plays. No inference about secondary mechanic activation."""
    targets = on_route(h, p)
    sides = {other: on_route(k, other) for k, other in ROUTES if k == h and other != p}
    cards = Counter()
    pairs = Counter()
    active = matched = 0
    for x in rows:
        if not x['linkedBoss']:
            continue
        active += 1
        history = {i.rstrip('@+') for t in x['replay']['history'] for i in t[7]}
        deck = [i.rstrip('+') for i in x['replay']['deck']]
        counted = set()
        for other, possible in sides.items():
            held = [i for i in deck if i in possible]
            if len(held) < 4 or len(set(held)) < 3:
                continue
            roles = DEFS[h, other]
            if any(not set(held).intersection(roles[k]) or not history.intersection(roles[k])
                   for k in ('setup', 'payoff')):
                continue
            borrowed = (history & possible & set(held)) - targets
            if not borrowed:
                continue
            pairs[other] += 1
            counted.update(borrowed)
        if counted:
            matched += 1
            cards.update(sorted(counted))
    return active, matched, pairs, cards


def publish(free, limited, folder):
    check_pairs(free, limited)
    assert limited.meta['TeaParty'] == free.meta['TeaParty']
    assert limited.meta['TeaProbe'] != free.meta['TeaProbe']
    seen, forced, off = audit(limited.folder / 'runs.jsonl.gz')
    rows = []
    for (h, p), flex, strict in zip(ROUTES, free.stats, limited.stats):
        a = free.groups[h,p]
        b = limited.groups[h,p]
        up, down, both, neither = pair_counts(b, a)
        active, matched, mixes, cards = together(a, h, p)
        route = '、'.join(f'{label} {v}' for label, v in mixes.most_common())
        names = '、'.join(f'《{CATS[h][key][1]}》{v}' for key, v in cards.most_common(2))
        rows.append([NAMES[h], p, len(choices(h,p)), flex['n'], flex['first'], strict['first'],
                     flex['linkFloor'], strict['linkFloor'], flex['gate'], strict['gate'],
                     flex['met'], strict['met'], flex['win'], strict['win'], up, down, both, neither,
                     active, matched, route, names])
        assert up-down == flex['win']-strict['win']
    folder.mkdir(parents=True, exist_ok=True)
    limited.keep(folder/'results/focused')
    savecsv(folder/'混搭对照.csv', [
        '角色','优先路线','限抓可选本色常规牌数','每组出发','自由一幕成型','限抓一幕成型',
        '自由联动层中位数','限抓联动层中位数','自由过三幕','限抓过三幕','自由见帕里','限抓见帕里',
        '自由胜','限抓胜','仅自由胜','仅限抓胜','都赢','都输','自由组终战联动','兼用其他路线',
        '另一条路线及局数','终战常借牌及局数'], rows)
    a, b = free.total, limited.total
    change = compare(limited, free)
    n = len(free.seed)
    lines = [
        '# 混搭对照 · 只拿本流派的牌会怎样', '',
        f'普通难度每条路线各 {n} 个种子。自由选牌的 {a["n"]:,} 局来自[正式报告](实测.md)，'
        f'限抓组另跑 {b["n"]:,} 局。两组使用同一份模组、同种子、同角色、同目标路线，核对了开场地区及前三幕首领。', '',
        f'允许混搭时通过第三幕 {a["gate"]:,} 局，击败帕里 {a["win"]:,} 局（{pct(a["win"],a["n"])}）。'
        f'限抓时分别有 {b["gate"]:,} 和 {b["win"]:,} 局（{pct(b["win"],b["n"])}）。'
        f'逐局配对，{change["up"]} 局只有自由选牌赢，{change["down"]} 局只有限抓赢，{change["both"]} 局两边都赢。', '',
        '- **自由**仍会优先找本流派的牌，缺攻防或群攻时也能选其他流派的牌。',
        '- **限抓**在可跳过的奖励与商店里，只拿带目标路线或「通用」标签的本角色常规牌。'
        '跨流派牌只要带目标标签就能拿。起始牌、无色、强制取牌、事件直接加牌和变牌照常处理。牌组并非完全单一流派。',
        f'- 核对了限抓组 {seen:,} 次奖励选牌，包含 {forced:,} 次不可跳过的奖励。'
        + (f'其中有 {off} 次选到了范围外的本角色常规牌，均来自不可跳过的奖励。'
           if off else '没有选择范围外的本角色常规牌。')
        + '商店只记录货架与余额，不计在这些次数里。', '',
        '## 成型和通关', '',
        '可选是 80 张常规奖励中符合限抓条件的种数。每对数字按自由 / 限抓排列。成型与胜场记局数，联动记首次联动层的中位数。', '',
        '| 角色 | 路线 | 可选 | 第一幕成型 | 联动层 | 过三幕 | 见帕里 | 通关 |',
        '|---|---|---:|---:|---:|---:|---:|---:|',
    ]
    for row in rows:
        pairs = [val(row[i])+' / '+val(row[i+1]) for i in (4,6,8,10,12)]
        lines.append('| '+' | '.join([*row[:2], str(row[2]), *pairs])+' |')
    lines.extend(['', '## 帕里战里实际借了哪些牌', '',
        '这里只看自由组。分母是终战观察到目标流派联动的局数。分子还要求最终牌组满足另一流派的四张牌条件，'
        '帕里战也打出过另一流派的启动牌和收益牌，包括至少一张不带目标流派标签的另一流派牌。'
        '一局可以兼用两条路线，分子只计一次。这里只能确认出牌，未单独追踪第二种机制有没有触发。', '',
        '| 角色 | 主路线 | 兼用其他路线 | 另一条路线及局数 | 终战常借的牌及局数 |',
        '|---|---|---:|---|---|'])
    for row in rows:
        lines.append(f'| {row[0]} | {row[1]} | {row[19]}/{row[18]} | {row[20] or "—"} | {row[21] or "—"} |')
    lines.extend(['',
        '常借牌只计入满足上面条件的局，同一张牌每局最多计一次。样本里打过这张牌，不等于它直接带来了胜利。'
        '限制候选还会改变跳牌频率、商店消费、牌组大小和后续路径。这组试验量的是整套选牌规则的差异。', '',
        '[对照数据](混搭对照.csv)　·　[限抓组逐局记录](results/focused/runs.jsonl.gz)　·　'
        '[构建信息](results/focused/config.json)　·　[选牌规则](../../scripts/focused.py)　·　[复跑说明](README.md)', ''])
    (folder/'混搭对照.md').write_text('\n'.join(lines), encoding='utf8')
    print(lines[4])


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='核对两组普通难度选牌规则，并生成实战混搭对照')
    ap.add_argument('--free', type=Path, default=HERE/'results/after')
    ap.add_argument('--limited', type=Path, default=HERE/'results/focused')
    ap.add_argument('--folder', type=Path, default=HERE)
    args = ap.parse_args()
    publish(Cohort(args.free,0), Cohort(args.limited,0), args.folder)
