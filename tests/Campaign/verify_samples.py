"""Replay audit. Keep the selected examples separate from the scored campaigns."""
from collections import Counter
from pathlib import Path
import argparse
import gzip
import json
import shutil

from play import HERE, ROOT, ROUTES, assert_valid, key


def read(folder, selected):
    result = {}
    with gzip.open(folder / 'runs.jsonl.gz', 'rt', encoding='utf8') as file:
        for line in file:
            row = json.loads(line)
            k = key(row)
            if k not in selected:
                continue
            assert_valid(row)
            assert k not in result
            result[k] = row
    assert set(result) == set(selected), '缺少示例记录'
    return result


def main():
    parser = argparse.ArgumentParser(description='对照试跑手册的 21 个示例与相同版本复跑结果')
    parser.add_argument('folder', type=Path, nargs='?')
    parser.add_argument('--late', action='store_true', help='核对第三幕首领战才接请柬的测试组')
    parser.add_argument('--source', type=Path, default=HERE / 'results/after')
    parser.add_argument('--seeds', type=Path, default=HERE / '复跑种子.txt')
    parser.add_argument('--output', type=Path)
    parser.add_argument('--keep', type=Path, help='单独保留复跑的 config.json 和压缩记录')
    args = parser.parse_args()
    if args.folder is None:
        args.folder = HERE / ('results/late' if args.late else 'results/replay')
    samples = [tuple(s.split(',')) for s in args.seeds.read_text(encoding='utf8').splitlines() if s]
    assert [k[:2] for k in samples] == list(ROUTES) and len(samples) == 21
    assert not (args.folder / 'incomplete.txt').exists()
    config = json.loads((args.source / 'config.json').read_text())
    probe = json.loads((args.folder / 'config.json').read_text())
    if args.late:
        assert config['TeaProbe'] != probe['TeaProbe']
        probe['TeaProbe'] = config['TeaProbe']
    assert config == probe, '构建或难度不一致'
    before, after = [read(f, set(samples)) for f in [args.source, args.folder]]
    names = json.loads((ROOT / 'data/heroes.json').read_text())
    delta = Counter()
    joined = {}
    body = []
    for k in samples:
        h, t, seed = k
        x, y = before[k], after[k]
        assert x['won'] and x['floor'] in x['linked'] and x['reachedSolar']
        if args.late:
            at = y.pop('lateFloor')
            if at:
                node = y['path'][at-1]
                assert node['act'] == 3 and node['floor'] == at and node['kind'] == 'Boss'
                assert y['act'] == 3 or at == y['finishes'][2]
            else:
                assert y['act'] < 4
            joined[k] = at
        diff = sorted(j for j in set(x) | set(y) if x.get(j) != y.get(j))
        delta.update(diff)
        timing = f'{joined[k] or "—"}' if args.late else f'{x["formed"]} / {y["formed"] or "—"}'
        body.append(f'| {names[h][0]} | {t} | {seed} | {timing} | '
                    f'{x["paryiTurns"]} / {y["paryiTurns"] or "—"} | {x["hp"]} / {y["hp"]} | '
                    f'{"、".join(diff) if diff else "一致"} |')
    count = sum(before[k] == after[k] for k in samples)
    wins = sum(r['won'] for r in after.values())
    print('all fields', count, 'wins', wins, 'different', dict(delta))
    if args.output:
        header = [
            '# 21 个示例的复跑核对', '',
            f'从[试跑手册](试跑手册.md)每条路线各取一局，在新游戏进程用同一版本、角色、路线和种子重新开始。'
            f'第二次有 {wins} 局获胜，{count} 局的全部记录字段一致。'
            '比较内容包括走图、奖励、选择、战斗记录、牌组、金币和帕里逐回合行动。', '',
            '这些局专门从符合示例条件的胜局中选出，只检查能否复现，不加入通关率。'
            '表中斜杠前为原局，后为复跑。最后一列列出发生变化的字段。', '',
            '| 角色 | 路线 | 种子 | 成型层 | 帕里回合 | 剩余生命 | 逐字段对照 |',
            '|---|---|---|---:|---:|---:|---|',
        ]
        end = ['', '[第一次完整记录](results/after/runs.jsonl.gz)　·　[复跑记录](results/replay/runs.jsonl.gz)'
               '　·　[测试方法](README.md)', '']
        if args.late:
            header = ['# 等到第三幕首领战才接请柬', '',
                      '取[试跑手册](试跑手册.md)中的 21 个普通难度样本，用同样的游戏和模组重新开局。'
                      '原局在第一场战斗接受邀请，这次由[测试玩家](../../scripts/late.py)等到第三幕首领战开场才接受。'
                      '在同一场战斗再调用一次接取逻辑，检查前三幕保持原样，且只追加一幕。', '',
                      f'有 {sum(bool(v) for v in joined.values())} 局接下请柬，{sum(r["act"]==4 for r in after.values())} 局进入第四幕，'
                      f'{wins} 局获胜。除另记的接取楼层外，{count} 局与原记录的全部字段一致。'
                      '同一局的两次余血、回合数按原局 / 复跑排列。这些胜局是刻意选出的示例，不参加通关率统计。', '',
                      '| 角色 | 路线 | 种子 | 延后接取楼层 | 帕里回合 | 剩余生命 | 逐字段对照 |',
                      '|---|---|---|---:|---:|---:|---|']
            end = ['', '[原局](results/after/runs.jsonl.gz)　·　[第三幕接取](results/late/runs.jsonl.gz)　·　'
                   '[正常复跑](复跑核对.md)　·　[鼠标操作](../Pointer/README.md)', '']
        args.output.write_text('\n'.join(header + body + end), encoding='utf8')
    if args.keep:
        args.keep.mkdir(parents=True, exist_ok=True)
        for name in ('runs.jsonl.gz', 'config.json'):
            if (args.folder / name).resolve() != (args.keep / name).resolve():
                shutil.copyfile(args.folder / name, args.keep / name)


if __name__ == '__main__':
    main()
