"""Compare every retained campaign from before the character selection fix."""
from collections import Counter
from pathlib import Path
import argparse
import gzip
import json
import hashlib
import sys
import zipfile

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
CAMPAIGN=ROOT/'tests/Campaign'
sys.path.insert(0,str(CAMPAIGN))
from play import key, assert_valid, ROUTES


def checked_files(path, version):
    cfg=json.loads((path/'config.json').read_text())
    assert cfg['version']==version and cfg['ascension']==0 and cfg['opening']=='native'
    with zipfile.ZipFile(ROOT/'output'/f'TeaParty-{version[1:]}.zip') as archive:
        assert hashlib.sha256(archive.read('TeaParty/TeaParty.dll')).hexdigest()==cfg['TeaParty']
        assert json.loads(archive.read('TeaParty/TeaParty.json'))['version']==version
    return cfg


def rows(path):
    src=path/'runs.jsonl.gz'
    stream=gzip.open(src,'rt',encoding='utf8') if src.exists() else (path/'runs.jsonl').open(encoding='utf8')
    with stream:
        for line in stream:
            r=json.loads(line)
            assert_valid(r)
            yield r


def encode(row):
    return json.dumps(row,ensure_ascii=False,sort_keys=True,separators=(',',':')).encode()+b'\n'


def keep(folder, group, dest, n):
    before=checked_files(folder,'v0.2.3')
    records={key(r):r for r in rows(folder)}
    expected=[(h,p,'TEACUP'+str(num)) for num in range(101,101+n) for h,p in ROUTES]
    assert set(records)==set(expected)
    out=dest/group
    out.mkdir(parents=True,exist_ok=True)
    (out/'config.json').write_text(json.dumps(before,indent=1)+'\n')
    (out/'runs.jsonl.gz').write_bytes(gzip.compress(b''.join(encode(records[k]) for k in expected),mtime=0))


def verify(old, new, n):
    a,b=checked_files(old,'v0.2.3'),checked_files(new,'v0.2.4')
    assert all(a[k]==b[k] for k in ['BaseLib','game','routes','ascension','opening'])
    reference={key(r):r for r in rows(old)}
    assert len(reference)==len(ROUTES)*n
    matched=0
    mismatch=Counter()
    samples=[]
    for r in rows(new):
        k=key(r)
        if k not in reference:
            continue
        x=reference.pop(k)
        if x==r:
            matched+=1
        else:
            changed=sorted(f for f in set(x)|set(r) if x.get(f)!=r.get(f))
            mismatch.update(changed)
            samples.append(f'- {" · ".join(k)}　{"、".join(changed)}')
    if reference:
        raise ValueError(f'仍有 {len(reference)} 个对应种子未完成')
    return matched,mismatch,samples


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--archive',type=Path,nargs=2,metavar=('FREE','FOCUSED'))
    parser.add_argument('--before',type=Path,default=HERE/'reference')
    parser.add_argument('--after',type=Path,nargs=2,default=[CAMPAIGN/'results/after',CAMPAIGN/'results/focused'])
    parser.add_argument('--output',type=Path,default=HERE/'复核.md')
    args=parser.parse_args()
    cohorts=[('free',104,'自由选牌'),('focused',64,'限定选牌')]
    if args.archive:
        for (group,n,_),path in zip(cohorts,args.archive):
            keep(path,group,args.before,n)
    else:
        note=['# 选角修复前后逐局复核','',
              '用已保存的 v0.2.3 对局复核 v0.2.4。两版的模组文件均与各自发布包核对，使用相同本体、BaseLib、流派定义和普通难度。'
              '按角色、路线、种子配对，逐字段比较走图、选牌、遗物、每战结果、金币、生命和帕里逐回合操作。'
              '两个版本用了相同的种子，旧局只用于检测差异，未重复计入正式统计。','',
              '| 选牌方式 | 每条路线的种子 | 原有局数 | 全部字段一致 | 出现差异 |',
              '|---|---|---:|---:|---:|']
        details=[]
        for (group,n,name),path in zip(cohorts,args.after):
            matched,change,examples=verify(args.before/group,path,n)
            print(name,matched,dict(change))
            note.append(f'| [{name}](reference/{group}/runs.jsonl.gz) | TEACUP101 至 TEACUP{100+n} | {n*21:,} | {matched:,} | {len(examples)} |')
            details.extend(examples)
        if details:
            note.extend(['','## 有差异的局','',*details])
        note.extend(['','[鼠标测试](README.md)　·　[正式战报](../Campaign/实测.md)　·　[限抓组](../Campaign/混搭对照.md)',''])
        args.output.write_text('\n'.join(note),encoding='utf8')
