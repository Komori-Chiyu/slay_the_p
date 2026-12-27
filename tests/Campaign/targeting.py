"""Compare only reproducible runs that reached a decision with a living sketch."""
from __future__ import annotations
import argparse
from collections import Counter
import gzip
import json
from pathlib import Path
import shutil

from report import NAMES, dump, savecsv
from play import HERE, ROUTES, assert_valid, fingerprint, key

MODES = {'free': '自由选择', 'boss': '只点帕里', 'sketch': '优先画稿'}
EVENTS = ('hit', 'fixed', 'area', 'splash', 'mkk', 'evoke', 'other')
EXTRA = {'policy', 'sketchChoices', 'sketchState', 'sketchDamage'}


def read(folder):
    assert not (folder/'incomplete.txt').exists()
    with gzip.open(folder/'runs.jsonl.gz', 'rt', encoding='utf8') as stream:
        for line in stream:
            row = json.loads(line)
            assert_valid(row)
            assert row['ascension'] == 0
            yield row


def select(folder):
    """No filtering on how a player handled the draft, or the outcome."""
    eligible = {}
    count = 0
    for row in read(folder):
        count += 1
        if any(t['paper'] > 0 for t in row['finale']):
            assert row['paryiMax'] == 700 and row['reachedSolar']
            assert key(row) not in eligible
            eligible[key(row)] = row
    assert eligible
    return count, eligible


def first(row):
    return next((i for i, t in enumerate(row['finale']) if t['paper']), None)


def prefix(row):
    i = first(row)
    if i is None:
        return None
    turn = row['finale'][i]
    return dict(rooms=row['path'][:-1], fights=row['fights'][:-1], choices=row['decisions'],
                offers=row['offers'], shops=row['shops'], start=row['paryiStart'],
                turns=row['finale'][:i], before=row['sketchState'],
                first={k: turn[k] for k in ('turn', 'hp', 'block', 'enemy', 'enemyBlock', 'intent', 'paper', 'solar')})


def check(row, mode):
    assert row['policy'] == mode and EXTRA <= set(row)
    if first(row) is None:
        assert not (row['sketchState'] or row['sketchChoices'] or row['sketchDamage'])
        return
    turns = {t['turn']: t for t in row['finale'] if t['paper']}
    state = row['sketchState']
    assert state['turn'] == min(turns)
    assert state['hp'] == turns[min(turns)]['hp']
    for x in row['sketchChoices']:
        assert x['turn'] in turns and x['paper'] > 0
        if mode != 'free':
            assert x['sketch'] == (mode == 'sketch'), (key(row), x)
    current = {i: t['paper'] for i, t in turns.items()}
    for hit in row['sketchDamage']:
        n = hit['turn']
        assert hit['source'] in EVENTS and 0 <= hit['after'] < hit['before']
        assert current[n] == hit['before'], (key(row), hit)
        current[n] = hit['after']
        if hit['afterEnd']:
            assert turns[n]['paperAtEnd'] >= hit['before']
        if hit['source'] in ('mkk', 'evoke'):
            assert row['hero'] == 'Uru'


def records(folder, mode, source, keys):
    cfg = json.loads((folder/'config.json').read_text(encoding='utf8'))
    assert {k:v for k,v in cfg.items() if k!='TeaProbe'} == {k:v for k,v in source.items() if k!='TeaProbe'}
    data = {}
    for row in read(folder):
        check(row, mode)
        assert key(row) not in data
        data[key(row)] = row
    assert set(data) == keys, f'{mode} 样本范围不一致'
    return data, cfg['TeaProbe']


def pack(row):
    start = first(row)
    turns = []
    for t in row['finale'][start:]:
        hits = [[EVENTS.index(d['source']), d['before']-d['after'], int(d['afterEnd']), d['after']]
                for d in row['sketchDamage'] if d['turn'] == t['turn']]
        turns.append([t['turn'], t['hp'], t['enemy'], t['paper'], t['actions'], t['paperAtEnd'],
                      t['interrupted'], hits])
    choices = row['sketchChoices']
    return [row['hp'], row['paryiHp'], row['paryiTurns'],
            sum(x['sketch'] for x in choices), len(choices), turns]


def summarize(group):
    won = [sum(x[i]['won'] for x in group) for i in range(3)]
    changed = sum(len({r['won'] for r in x}) > 1 for x in group)
    boss = sum(x[1]['won'] and not x[2]['won'] for x in group)
    paper = sum(x[2]['won'] and not x[1]['won'] for x in group)
    assert boss-paper == won[1]-won[2]
    return [len(group), *won, changed, boss, paper]


def table(group, labels):
    result = ['| '+labels+' | 局数 | 自由胜 | 只点帕里胜 | 优先画稿胜 | 胜负有变化 | 只点帕里赢、打稿输 | 打稿赢、只点帕里输 |',
              '|---|---:|---:|---:|---:|---:|---:|---:|']
    for label, rows in group:
        result.append('| '+' | '.join([label, *map(str,summarize(rows))])+' |')
    return result


def link(k):
    hero, plan, seed = k
    return f'[{NAMES[hero]} · {plan} · {seed}](../../output/茶会爬塔实测.html#after/{ROUTES.index(k[:2])}/{seed})'


def write_note(count, selected, paired, excluded, folder):
    groups = list(paired.values())
    n, a, b, c, changes, pos, neg = summarize(groups)
    assert n and n+len(excluded) == len(selected)
    evidence = []
    for i, label in enumerate(MODES.values()):
        rs = [g[i] for g in groups]
        hits = [d for r in rs for d in r['sketchDamage']]
        choices = [x for r in rs for x in r['sketchChoices']]
        killed = Counter(x['source'] for x in hits if x['after'] == 0)
        auto = sum(x['source']=='mkk' and x['after']==0 and x['afterEnd'] for x in hits)
        evidence.append(f'| {label} | {sum(x["sketch"] for x in choices)}/{len(choices)} | '
                        f'{sum(t["paper"]>0 for r in rs for t in r["finale"])} | '
                        f'{killed["area"]+killed["splash"]} | {killed["mkk"]} | {auto} | {killed["evoke"]} |')
    rows = []
    for k in ROUTES:
        row = [NAMES[k[0]], k[1], *summarize([v for ref,v in paired.items() if ref[:2]==k])]
        rows.append(row)
    savecsv(folder/'画稿对照.csv',
            ['角色','路线','配对局数','自由胜','只点帕里胜','优先画稿胜','胜负变化','只点帕里赢且优先画稿输','优先画稿赢且只点帕里输'], rows)
    critical = []
    safe = []
    for runs in groups:
        turn = runs[0]['finale'][first(runs[0])]
        (critical if turn['hp'] + turn['block'] <= 38 else safe).append(runs)
    lines = [
        '# 太阳神帕里画出画稿后，该打谁', '',
        f'新版普通难度的 {count:,} 个出发局里，{len(selected):,} 局有机会在回合开始看到画稿。'
        f'每局用三种打法从第一幕重新开始。{n:,} 组通过配对，{len(excluded)} 组未计入。'
        '本页只回答看见画稿之后的问题，不能代表从第一幕出发的通关率。', '',
        f'自由选择赢了 **{a}/{n}**，只点帕里赢了 **{b}/{n}**，优先画稿赢了 **{c}/{n}**。'
        f'三种规则有 {changes} 组的胜负发生变化。比较后两种规则，{pos} 组只点帕里赢、优先画稿输，'
        f'{neg} 组情况相反。其余 {n-pos-neg} 组胜负相同，余血和回合数仍可能不同。', '',
        '## 各角色', '',
        '两者都在场时，只限制自己能选目标的单体攻击牌。自由组由自动玩家自己选。只点帕里组不能用这些牌指定画稿。'
        '优先画稿组则要等画稿消失后，才能用这些牌点帕里。三组都能用技能、群攻、宠物和药水，也能放弃攻击。'
        '自动玩家只换选目标的规则，之后选出的牌和顺序可能一起改变。', '',
        *table([(name, [v for k,v in paired.items() if k[0]==hero]) for hero,name in NAMES.items()], '角色'), '',
        '## 剩余生命少时，换目标会有多大影响', '',
        '按首次看见画稿时玩家的生命加格挡分组。38 是完稿的基础攻击值。敌人的力量、虚弱和玩家随后出的牌都会影响实伤，'
        '这个分界只便于比较，不能直接拿来判断会不会死。每局只计一次。', '',
        *table([('不超过 38',critical),('高于 38',safe)], '生命＋格挡'), '',
        '## 打到画稿的最后一下', '',
        '统计游戏实际扣掉的生命。单攻列的分子是手动点画稿的次数，分母是画稿在场时打出的可选目标单体攻击次数。'
        '画稿列计首次操作时仍可见的画稿。后面只列明确观察到画稿生命降到零且能确认来源的部分，未列单体出牌等其他来源。', '',
        '| 打法 | 单攻点画稿 | 画稿 | 群体伤害击破 | MKK 行动击破 | 其中交回合后 | MKK 激发击破 |',
        '|---|---:|---:|---:|---:|---:|---:|', *evidence, '',
        'MKK 行动包括提前行动和回合末行动，激发单列。由 MKK 引起的群体伤害优先归入 MKK。'
        '只记录从本回合首次操作开始能观察到的扣血。手动结束时仍有血的画稿，可能在自动结算阶段被打掉。'
        '未击破也可能通过入眠中断完稿，或直接击败帕里。', '',
    ]
    samples = [
        ('只点帕里胜出', lambda r: r[1]['won'] and not r[2]['won']),
        ('优先打稿胜出', lambda r: r[2]['won'] and not r[1]['won']),
        ('自动结算击破画稿', lambda r: any(x['afterEnd'] and not x['after'] and x['source']=='mkk'
                                   for x in r[0]['sketchDamage'])),
        ('群体伤害击破画稿', lambda r: any(not x['after'] and x['source'] in ('area','splash')
                                  for x in r[0]['sketchDamage'])),
    ]
    for label, condition in samples:
        k = next((k for k,v in paired.items() if condition(v)), None)
        if k:
            lines.append(f'- {label}可看{link(k)}。')
    lines += ['', '在逐局战报中展开「换一个攻击目标」，可查看这三次复跑的出牌和画稿扣血。'
              '上面每类展示种子和路线顺序中首个符合条件的例子。', '',
              '## 配对规则', '',
              '先复核自由组与正式记录中的全部原有字段。再核对三组此前的走图、战斗、选牌、商店、事件、帕里战已执行的操作，'
              '以及首次看见画稿时的生命、格挡、能量、金币、手牌、抽牌堆与弃牌堆顺序、消耗堆、能力、遗物和药水。'
              '这些对照数据只在游戏外使用。记录到的状态相同不保证所有隐藏状态都相同。', '',
              '结果混合了三条路线，路线间共用种子。见到画稿的局还受前面战斗的筛选。几局的差距不足以认定某种打法总是占优。', '']
    if excluded:
        lines += ['排除的组合如下。', '', *[f'- {link(k)}　{msg}' for k,msg in excluded.items()], '']
    lines += ['[21 条路线汇总](画稿对照.csv)　·　[逐局结果](画稿逐局.csv)　·　[实际种子](画稿种子.txt)　·　[复跑方法](README.md)', '',
              '　·　'.join(f'[{label}记录](results/paper/{m}/runs.jsonl.gz)' for m,label in MODES.items()), '']
    (folder/'画稿对照.md').write_text('\n'.join(lines), encoding='utf8')
    print(lines[4])


def publish(source, folder, paths, count, selected):
    cfg = json.loads((source/'config.json').read_text(encoding='utf8'))
    probes = {cfg['TeaProbe']}
    data = []
    for mode, path in paths.items():
        rows, probe = records(path, mode, cfg, set(selected))
        assert probe not in probes
        probes.add(probe)
        data.append(rows)
    paired, excluded, csv = {}, {}, []
    index = {'source': fingerprint(source/'runs.jsonl.gz'), 'events': EVENTS, 'runs': {}}
    for k, original in selected.items():
        runs = [group[k] for group in data]
        free = runs[0]
        if {x:v for x,v in free.items() if x not in EXTRA} != original:
            excluded[k] = '自由选择复跑未能逐项复现正式记录'
        elif any(prefix(other) != prefix(free) for other in runs[1:]):
            excluded[k] = '三组在第一次可以指定画稿时，已有记录不同'
        else:
            paired[k] = runs
            index['runs'][f'{ROUTES.index(k[:2])}/{k[2]}'] = [pack(r) for r in runs]
        csv.append([NAMES[k[0]], k[1], k[2], excluded.get(k, '通过'),
                    *(v for run in runs for v in [int(run['won']),run['hp'],run['paryiHp'],run['paryiTurns'],
                      len(run['sketchChoices']),sum(c['sketch'] for c in run['sketchChoices'])])])
    assert paired
    out = folder/'results/paper'
    for mode, path in paths.items():
        dest = out/mode
        dest.mkdir(parents=True, exist_ok=True)
        if dest.resolve()!=path.resolve():
            for name in ('config.json','runs.jsonl.gz'):
                shutil.copyfile(path/name, dest/name)
    savecsv(folder/'画稿逐局.csv', ['角色','路线','种子','配对结果']+
            [label+' · '+item for label in MODES.values() for item in ['获胜','玩家余血','帕里余血','回合','可选目标单攻次数','单攻点画稿次数']], csv)
    (out/'detail.json').write_text(dump(index)+'\n', encoding='utf8')
    print('selected',len(selected),'matched',len(paired),'excluded',len(excluded))
    write_note(count, selected, paired, excluded, folder)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='制作画稿对照用的种子列表，或核对三种目标选择的复跑')
    ap.add_argument('--source', type=Path, default=HERE/'results/after')
    ap.add_argument('--folder', type=Path, default=HERE)
    ap.add_argument('--seeds-only', action='store_true')
    for mode in MODES:
        ap.add_argument('--'+mode, type=Path, default=HERE/'results/paper'/mode)
    args = ap.parse_args()
    count, selected = select(args.source)
    args.folder.mkdir(parents=True, exist_ok=True)
    (args.folder/'画稿种子.txt').write_text(''.join(','.join(k)+'\n' for k in selected), encoding='utf8')
    print(f'{len(selected)} / {count}')
    if not args.seeds_only:
        publish(args.source, args.folder, {m: getattr(args,m) for m in MODES}, count, selected)
