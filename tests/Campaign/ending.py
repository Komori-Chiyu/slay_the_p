"""Play without an invitation and check the native ending, separate from four-act runs."""
from pathlib import Path
import argparse
import gzip
import json
import resource
import shutil
import sys
import tempfile

from double import encounters, load, prefix
from report import NAMES, THIRD_BOSSES
from verify_samples import read
from play import HERE, ROOT, ROUTES, encode, engine, fingerprint, key, read_json, save

sys.path.insert(0, str(ROOT/'scripts'))
from late import JOIN, copy_project


def stage(dest):
    game = copy_project(dest)
    change = [
        ('Campaign.cs', JOIN, '                if(run.Acts.Count!=3)throw new Exception("uninvited act");'),
        ('Campaign.cs', '                await RM.EnterNextAct();', '''                if(act==3)
                {
                    if(run.Acts.Count!=3 || run.Acts.Any(a=>a is TeaAct))
                        throw new Exception("unexpected fourth act");
                    await RM.EnterNextAct();
                    if(run.CurrentRoom?.IsVictoryRoom!=true)
                        throw new Exception("did not enter victory room");
                    won=true;break;
                }
                await RM.EnterNextAct();'''),
        ('CampaignLog.cs', 'var info=new{hero=hero.Info.Key,', '''var info=new{
            ending=run.CurrentRoom?.IsVictoryRoom==true,acts=run.Acts.Count,hero=hero.Info.Key,''')
    ]
    for name, anchor, replacement in change:
        path = game/'tests/Engine'/name
        code = path.read_text()
        if code.count(anchor) != 1:
            raise ValueError(f'请复核三幕结局的调用位置 {name}')
        path.write_text(code.replace(anchor, replacement))
    return game


def reference():
    selected = [tuple(s.split(',')) for s in (HERE/'复跑种子.txt').read_text().splitlines()]
    assert len(selected) == 21 and [k[:2] for k in selected] == list(ROUTES)
    normal = read(HERE/'results/after', set(selected))
    # These players had no invitation until the second boss in the reference run.
    # Their first boss therefore produced the ordinary three-act rewards too.
    _, extreme = load(HERE/'results/late10', False)
    tasks = [(0, normal[k]) for k in selected] + [(10, r) for r in extreme.values() if r['won']]
    assert len(tasks)>21 and all(r['won'] for _, r in tasks)
    return tasks


def run(q, tasks):
    with tempfile.TemporaryDirectory(prefix='tea-ending-') as work:
        base = Path(work)
        project = stage(base/'source')
        sys.argv = ['run.py', '--logs', str(q.run), '--project', str(project),
                    '--timeout', '260', '--raw', '--dotnet', q.dotnet]
        for option in ('game', 'base'):
            if getattr(q, option):
                sys.argv += ['--'+option, str(getattr(q,option))]
        arg = engine.arguments()
        arg.opening = 'native'
        arg.logs.mkdir(exist_ok=False, parents=True)
        resource.setrlimit(resource.RLIMIT_CORE,(0,0))
        engine.stage_mods(arg,base)
        config = {n:fingerprint(base/'mods'/n/(n+'.dll')) for n in ('BaseLib','TeaParty','TeaProbe')}
        config.update(game=fingerprint(arg.game/engine.DATA/'sts2.dll'),
                      routes=fingerprint(project/'tests/Campaign/routes.txt'))
        save(config, arg.logs/'config.json')
        rows = []
        for level in (0, 10):
            arg.ascension = level
            keys = [key(r) for a,r in tasks if a==level]
            for i in range(0,len(keys),7):
                label = f'a{level}-{i}'
                batch = keys[i:i+7]
                cfg = ';'.join(','.join(t) for t in batch)
                ok, info = engine.run_case(arg,base,('campaign',label),cfg)
                print(info,flush=True)
                if not ok:
                    raise RuntimeError(f'请检查 {arg.logs}/campaign-{label}.stdout.log')
                records = read_json(arg.logs/f'campaign-{label}.jsonl')
                assert [key(r) for r in records] == batch
                rows.extend(records)
        saved = gzip.compress(b''.join(encode(r) for r in rows),mtime=0)
        (arg.logs/'runs.jsonl.gz').write_bytes(saved)


def audit(folder, tasks, keep):
    src = json.loads((HERE/'results/after/config.json').read_text())
    env = json.loads((folder/'config.json').read_text())
    assert all(src[k]==env[k] for k in ['BaseLib','TeaParty','game','routes'])
    assert src['TeaProbe']!=env['TeaProbe']
    with gzip.open(folder/'runs.jsonl.gz','rt',encoding='utf8') as stream:
        records = list(map(json.loads,stream))
    assert len(records)==len(tasks)
    body = []
    for (level, original), r in zip(tasks, records):
        h,p,s = key(r)
        assert key(original)==(h,p,s) and level==r['ascension']
        assert r['acts']==3 and r['act']==3 and len(r['finishes'])==3
        assert r['won'] and r['ending'] and r['hp']>0
        assert not any([r['paryiStart'],r['gateStart'],r['finale']])
        assert all(x['act']<=3 for x in r['path'])
        bosses = encounters(r)
        assert len(bosses)==1+(level==10)
        assert all(f['hp']>0 for f in bosses)
        end = bosses[-1]['floor']
        assert end==r['finishes'][-1]==len(r['path'])
        assert prefix(r,end)==prefix(original,end), (h,p,s)
        assert not any(o['floor']==end for o in r['offers'])
        names = ' → '.join(THIRD_BOSSES[x['id']] for x in bosses)
        body.append(f'| {level} | {NAMES[h]} · {p} | {s} | {names} | {end} | {r["hp"]} |')
    normal = sum(level==0 for level,_ in tasks)
    print('native endings',len(body),'A0',normal,'A10',len(body)-normal)
    if keep:
        out = HERE/'results/ending'
        out.mkdir(exist_ok=True,parents=True)
        for filename in ('runs.jsonl.gz','config.json'):
            if (folder/filename).resolve()!=(out/filename).resolve():
                shutil.copyfile(folder/filename, out/filename)
        lines = [
            '# 全程不接请柬会怎样', '',
            f'普通难度 {normal} 局，进阶 10 另有 {len(body)-normal} 局。从初始牌组开始，全程不接请柬。'
            '每局都只生成三幕，打完最后一位首领后调用本体的下一幕入口，并确认进入胜利房间。'
            '进阶 10 仍需打完两位首领。', '',
            '普通组取[手册示例](试跑手册.md)，高进阶取[第二位首领战才接请柬](进阶请柬.md)且获胜的种子。'
            '两组都按已知胜局选样。核对到第三幕最后一战结束时，走图、选牌和战斗记录与各自对应局相同。'
            '这次没有领取最后一战的卡牌奖励。只验证进入胜利房间，不计入胜率，也未检查片尾动画和平台成就。', '',
            '| 进阶 | 路线 | 种子 | 第三幕首领 | 最后战斗层 | 余血 |',
            '|---:|---|---|---|---:|---:|', *body, '',
            '[三幕记录](results/ending/runs.jsonl.gz)　·　[测试程序](ending.py)　·　[复测说明](README.md)', ''
        ]
        (HERE/'三幕结局.md').write_text('\n'.join(lines),encoding='utf8')


if __name__=='__main__':
    parser = argparse.ArgumentParser(description='不接请柬，验证完整三幕后的胜利房间')
    parser.add_argument('--run',type=Path,help='指定项目外的新目录，实际运行游戏')
    parser.add_argument('--game',type=Path)
    parser.add_argument('--base',type=Path)
    parser.add_argument('--dotnet',default='dotnet')
    parser.add_argument('--keep',action='store_true',help='写回已核对的记录和说明')
    args = parser.parse_args()
    chosen = reference()
    if args.run:
        run(args, chosen)
    audit(args.run or HERE/'results/ending', chosen, args.keep)
