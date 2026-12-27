"""Audit the exact former card text and relic effects for both sides of the report."""
from pathlib import Path
import argparse
import csv
import json

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
HEADER = ['角色','编号','名称','类别','费用','路线','调平前效果','调平前升级','调平后效果','调平后升级']


def cards(root, hero):
    return [line.split('|') for line in (root/f'data/{hero}.txt').read_text(encoding='utf8').splitlines() if line]


def roster(root):
    return json.loads((root/'data/heroes.json').read_text(encoding='utf8'))


def generate(before, output):
    old, now = roster(before), roster(ROOT)
    assert json.loads((before/'TeaParty.json').read_text())['version'] == 'v0.2.0'
    assert set(old) == set(now)
    rows = []
    for hero, info in now.items():
        past = old[hero]
        assert past[:4] == info[:4] and past[5:] == info[5:] and past[4] != info[4]
        rows.append([info[0],'START',info[3],'初始遗物','','',past[4],'',info[4],''])
        for prev, cur in zip(cards(before,hero),cards(ROOT,hero),strict=True):
            if prev == cur:
                continue
            assert prev[:5] == cur[:5] and prev[7:] == cur[7:], (hero,cur[0])
            rows.append([info[0],cur[0],cur[1],cur[3],cur[2],cur[4],*prev[5:7],*cur[5:7]])
    with output.open('w', encoding='utf-8-sig', newline='') as handle:
        table = csv.writer(handle)
        table.writerow(HEADER)
        table.writerows(rows)
    print(f'{len(now)} 件初始遗物 · {len(rows)-len(now)} 张牌')


def read(file):
    heroes = roster(ROOT)
    by_name = {v[0]:k for k,v in heroes.items()}
    current = {k:{c[0]:c for c in cards(ROOT,k)} for k in heroes}
    result = {k:{} for k in heroes}
    with file.open(encoding='utf-8-sig', newline='') as handle:
        table = csv.reader(handle)
        assert next(table) == HEADER
        for name, code, title, kind, cost, tags, old, upgrade, new, plus in table:
            h = by_name[name]
            assert code not in result[h] and [old,upgrade] != [new,plus]
            if code == 'START':
                assert [title,new] == heroes[h][3:5] and not upgrade and not plus
            else:
                assert [title,cost,kind,tags,new,plus] == current[h][code][1:7]
            result[h][code] = [old,upgrade]
    assert all('START' in x for x in result.values())
    return result


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='从已还原的对照版本提取牌面与初始遗物变化')
    ap.add_argument('before',type=Path)
    ap.add_argument('--output',type=Path,default=HERE/'改动明细.csv')
    args = ap.parse_args()
    generate(args.before, args.output)
    read(args.output)
