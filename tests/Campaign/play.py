#!/usr/bin/env python3
"""Run paired, fresh-deck single player campaigns inside the installed game."""
import argparse
import concurrent.futures
import gzip
import hashlib
import json
import os
from pathlib import Path
import resource
import sys
import tempfile
import time
import shutil
import collections

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
sys.path.insert(0,str(ROOT/"tests/Engine"))
import run as engine

ROUTES=[tuple(row.split("|")[:2]) for row in (HERE/"routes.txt").read_text().splitlines() if row and not row.startswith("#")]
assert len(ROUTES)==len(set(ROUTES))==21
def read_json(path):
    return [json.loads(line) for line in path.read_text().splitlines() if line.strip()]
def key(r):
    return r["hero"],r["plan"],r["seed"]
def save(obj,path):
    temp=path.with_suffix(".tmp")
    temp.write_text(json.dumps(obj,ensure_ascii=False,indent=1)+"\n")
    temp.replace(path)
def encode(obj):
    return (json.dumps(obj,ensure_ascii=False,separators=(',',':'))+'\n').encode()
def assert_valid(r):
    assert r["floor"]==len(r["path"]) and r["hp"]>=0
    assert r["won"]==(r["hp"]>0)
    assert r["act"]==len(r["finishes"])+(not r["won"])
    expected=list(r["bosses"])+([r["secondBoss"]] if r["secondBoss"] else [])
    battles=[b for b in r["fights"] if b["act"]<4 and b["kind"]=="Boss"]
    assert [b["id"] for b in battles]==expected[:len(battles)]
    assert r["act"]<4 or len(battles)==len(expected) and all(b['hp']>0 for b in battles)
    assert [(b['act'],b['floor']) for b in r['fights'] if b['kind']=='Boss' and b['hp']>0
            and not (r["secondBoss"] and b["act"]==3 and b["id"]==r["bosses"][2])]==list(enumerate(r['finishes'],1))
    assert [b["kind"] for b in r["path"] if b["act"]==4]==(
        (["RestSite","Shop","Elite","Boss"] if r["paryiStart"] else ["RestSite","Shop","Elite"]) if r["act"]==4 else [])
    assert not r['won'] or r['paryiStart']>0 and r['paryiHp']==0
    assert not r['paryiStart'] or r['gateEnd']>0 and (r["paryiTurns"]>=1 or
        r["fights"][-1]["firstTurnHp"]==r["hp"]==0 and r["fights"][-1]["plays"]==0)
    assert (r["hero"],r["plan"]) in ROUTES
    assert all(k["entry"]>0 for k in r["path"])
    assert r["formed"] is None or 1<=r["formed"]<=r["floor"]
    assert all(k["entry"]>0 and k["firstTurnHp"]>=0 and k['turns']>=0 for k in r["fights"])
    combat_floors={f["floor"] for f in r["fights"]}
    assert set(r["signals"])<=combat_floors and set(r["combos"])<=combat_floors
    assert set(r["linked"])<=set(r["signals"]) & set(r["combos"])
    assert not r["linked"] or r["formed"] is not None and min(r["linked"])>=r["formed"]
    assert (r["firstCombo"] is None and not r["combos"]) or r["firstCombo"]==min(r["combos"])
    if "finale" in r:
        assert not r['finale'] or r['paryiStart']>0
        turns=[s['turn'] for s in r['finale']]
        assert turns==sorted(set(turns)) and (turns[-1] if turns else 0)==r['paryiTurns']
        assert any(s['solar'] for s in r['finale'])==r['reachedSolar']
        assert all(s['hp']>0 and s['enemy']>=0 and s['paper']>=0 for s in r['finale'])

def fingerprint(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
def main():
    cli=argparse.ArgumentParser(description='从初始牌组自动完成单人三幕和第四幕挑战，使用临时游戏目录和独立存档。')
    cli.add_argument('--out',type=Path,required=True)
    cli.add_argument('--start',type=engine.positive,default=1)
    cli.add_argument('--count',type=engine.positive,default=5)
    cli.add_argument('--prefix',default='TEACUP')
    cli.add_argument('--opening',choices=['native','Overgrowth','Underdocks'],default='native')
    cli.add_argument('--ascension',type=int,choices=range(11),default=0)
    cli.add_argument('--hero',action='append',choices=engine.HEROES)
    cli.add_argument('--plan')
    cli.add_argument('--jobs',type=engine.positive,default=2)
    cli.add_argument('--batch',type=engine.positive,default=14)
    cli.add_argument('--timeout',type=engine.positive,default=150)
    cli.add_argument('--project',type=Path,default=ROOT)
    cli.add_argument('--game',type=Path)
    cli.add_argument('--base',type=Path)
    cli.add_argument('--dotnet',default='dotnet')
    cli.add_argument('--no-build',action='store_true')
    cli.add_argument('--detail',action='store_true')
    cli.add_argument('--preserve-logs',action='store_true')
    cli.add_argument('--seeds',type=Path,help='逐行指定 角色代号,路线,种子（UTF-8）')
    q=cli.parse_args()
    sys.argv=['run.py','--logs',str(q.out),'--project',str(q.project),'--dotnet',q.dotnet,'--timeout',str(q.timeout),'--raw']
    if q.no_build:sys.argv+=['--no-build']
    for opt in ('game','base'):
        if getattr(q,opt):sys.argv+=['--'+opt,str(getattr(q,opt))]
    arg=engine.arguments()
    if fingerprint(arg.project/"tests/Campaign/routes.txt")!=fingerprint(HERE/"routes.txt"):
        cli.error('当前复跑脚本和所选项目的流派定义不同。')
    arg.opening=q.opening
    arg.ascension=q.ascension
    if q.seeds:
        tasks=[tuple(x.split(',')) for x in q.seeds.read_text().splitlines() if x.strip()]
    else:
        tasks=[(h,p,f'{q.prefix}{seed:03d}') for seed in range(q.start,q.start+q.count)
               for h,p in ROUTES if (not q.hero or h in q.hero) and (not q.plan or p==q.plan)]
    task_set=set(tasks)
    if not tasks or not all((h,p) in ROUTES and seed.isalnum() for h,p,seed in tasks) or len(tasks)!=len(task_set):
        cli.error('需要唯一、有效的路线及种子编号')
    root=arg.logs
    root.mkdir(parents=True,exist_ok=True)
    bat=root/'batches'
    bat.mkdir(exist_ok=True)
    resource.setrlimit(resource.RLIMIT_CORE,(0,0))
    started=time.monotonic()
    with tempfile.TemporaryDirectory(prefix='tea-campaign-') as folder:
        temp=Path(folder)
        engine.stage_mods(arg,temp)
        arg.logs=bat
        names={name: fingerprint(temp/'mods'/name/(name+'.dll')) for name in ['TeaParty','TeaProbe','BaseLib']}
        summary=dict(version=json.loads((arg.project/'TeaParty.json').read_text())['version'],routes=fingerprint(HERE/'routes.txt'),
                     opening=q.opening,ascension=q.ascension,
                     game=fingerprint(arg.game/engine.DATA/'sts2.dll'),**names)
        meta=root/'config.json'
        if meta.exists() and json.loads(meta.read_text())!=summary:
            raise ValueError('二进制文件或路线定义已改变，请使用新的输出目录。')
        save(summary,meta)
        target=root/'runs.jsonl'
        results={key(r):r for r in read_json(target)} if target.exists() else {}
        if any(k not in task_set for k in results):
            raise ValueError('结果目录含本次范围外的任务。')
        for r in results.values():assert_valid(r)
        print(f"{summary['version']} · {len(tasks)} runs · completed {len(results)} · {q.jobs} workers",flush=True)
        def process(batch,number):
            label=f'b{number:05d}'
            dest=bat/f'campaign-{label}.jsonl'
            if dest.exists():dest.unlink()
            cfg=';'.join(','.join(t) for t in batch)
            ok,status=engine.run_case(arg,temp,('campaign',label),cfg,detail=q.detail)
            lines=(bat/f'campaign-{label}.stdout.log').read_text(errors='replace').splitlines()
            errors=[l for l in lines if engine.failed(l)]
            bad=set()
            current=None
            for line in lines:
                if line.startswith('TEASTART '):current=tuple(line[9:].split(','))
                if engine.failed(line):bad.add(current)
            raw=read_json(dest) if dest.exists() else []
            good=[]
            for r in raw:
                try:
                    assert_valid(r)
                    assert r["ascension"]==q.ascension and (q.opening=="native" or r["opening"]==q.opening.upper())
                    if key(r) in batch and key(r) not in bad:good.append(r)
                except AssertionError:
                    errors.append('invalid outcome '+str(key(r)))
            if ok and len(good)==len(batch) and not errors and not q.preserve_logs:
                for path in bat.glob(f'campaign-{label}.*'):path.unlink()
            return label,good,errors[:2],status
        retry=collections.Counter()
        missing=[t for t in tasks if t not in results]
        num=max((int(f.name.split('-b')[1].split('.')[0]) for f in bat.glob('campaign-b*.*')),default=-1)+1
        for batchsize in [q.batch,max(1,q.batch//3),1]:
            if not missing:break
            chunks=[missing[i:i+batchsize] for i in range(0,len(missing),batchsize)]
            with concurrent.futures.ThreadPoolExecutor(max_workers=q.jobs) as pool:
                futures={}
                for batch in chunks:
                    futures[pool.submit(process,batch,num)]=batch
                    num+=1
                for future in concurrent.futures.as_completed(futures):
                    name,good,errors,status=future.result()
                    with target.open('ab') as out:
                        for r in good:
                            uid=key(r)
                            if uid not in results:
                                out.write(encode(r))
                                results[uid]=r
                    nr=len(results)
                    counts=collections.Counter((r['act']+int(r['won'])) for r in results.values())
                    rows=' '.join(f'{k}={counts.get(k,0)}' for k in range(1,6))
                    if errors or len(good)!=len(futures[future]):
                        print(name,'ERROR',status,errors,flush=True)
                    print(f'{name}  {nr}/{len(tasks)}  {rows}  {time.monotonic()-started:.1f}s',flush=True)
            missing=[t for t in tasks if t not in results]
            for t in missing:retry[t]+=1
        if missing:
            (root/'incomplete.txt').write_text(''.join(','.join(t)+'\n' for t in missing))
            print(f'{len(missing)} runs incomplete. See {bat}',flush=True)
            return 1
        (root/'incomplete.txt').unlink(missing_ok=True)
        archive=b''.join(encode(results[t]) for t in tasks)
        (root/'runs.jsonl.gz').write_bytes(gzip.compress(archive,mtime=0))
        print(f'{len(tasks)} completed · {len(retry)} retried · {time.monotonic()-started:.1f}s',flush=True)
        return 0
if __name__=='__main__':
    sys.exit(main())
