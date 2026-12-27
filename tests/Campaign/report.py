#!/usr/bin/env python3
"""Validate full-game trajectories and generate the offline campaign report."""
from __future__ import annotations
from collections import Counter, defaultdict
from math import sqrt
from pathlib import Path
from statistics import median
import argparse
import csv
import gzip
import hashlib
import io
import json
import re
import shutil
import changes as card_changes

from play import HERE, ROOT, ROUTES, assert_valid, key, fingerprint
import draft
import guide

HEROES=json.loads((ROOT/"data/heroes.json").read_text())
NAMES={h:a[0] for h,a in HEROES.items()}
CATS={h:{r[0]:r for r in (line.split('|') for line in (ROOT/f"data/{h}.txt").read_text().splitlines() if line)}
      for h in HEROES}
OBSERVATIONS={
    "Nano": ["后蝠至少 6 血","本场有牵丝蝠离场","双蝠同时在场时完成一次攻击与技能交替"],
    "Komori": ["同回合至少变身两次","本场进入过企鹅形态","本场至少打出两张肉肉牌"],
    "Rin": ["当回合酿成至少一批红酒","处于莽宫莽形态且当回合命中过","同回合触发醉酒并命中"],
    "Aine": ["有上回合冷藏的牌","同回合至少两次触发炙热","当回合制造温差"],
    "Oto": ["至少亮 3 鳞","本场加购过","同回合两张零费攻击"],
    "Uru": ["结束回合时至少 3 只 MKK","本场激发至少两次","有攻击力至少 5 的蓄力型 MKK"],
    "Shiori": ["当回合使敌人入眠","同回合释梦并攻击，尚未使敌人入眠","结束回合时有至少 8 层困意且当回合未释梦"],
}
SIGNALS={r:OBSERVATIONS[r[0]][i%3] for i,r in enumerate(ROUTES)}
def read_definitions():
    info={}
    for line in (HERE/'routes.txt').read_text().splitlines():
        if not line or line.startswith('#'):continue
        h,p,a,b,pr=line.split('|')
        start,end=a.split(),b.split()
        cards=CATS[h]
        assert not set(start).intersection(end)
        assert all(c in cards and p in cards[c][4].split('/') for c in start+end),(h,p)
        info[(h,p)]=dict(setup=start,payoff=end,core=pr.split(),signal=SIGNALS[(h,p)])
    return info
DEFS=read_definitions()
def pct(n,total):
    if not total:
        return '—'
    # The offline view also rounds ties upward, e.g. 75/240 is 31.3%.
    whole,tenths=divmod((2000*n+total)//(2*total),10)
    return f'{whole}.{tenths}%'
def val(v):
    return '—' if v is None else f'{v:g}' if isinstance(v,float) else str(v)
def med(it):
    values=[v for v in it if v is not None]
    return median(values) if values else None
def interval(x,n):
    if not n:return '—'
    # Wilson score interval. Only used for one strategy at a time, never
    # pooling different strategies from the same seed into an independent n.
    z=1.95996
    p=x/n
    d=1+z*z/n
    c=(p+z*z/(2*n))/d
    h=z*sqrt(p*(1-p)/n+z*z/(4*n*n))/d
    return f'{max(0,c-h)*100:.1f}%–{min(1,c+h)*100:.1f}%'
def dump(o):
    return json.dumps(o,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
def savecsv(dest,headers,records):
    with dest.open("w",encoding="utf-8-sig",newline='') as f:
        out=csv.writer(f)
        out.writerow(headers)
        out.writerows(records)

def tea_path(r):
    """Keep room-entry effects, combat results and rewards separate."""
    rooms = [room for room in r['path'] if room['act'] == 4]
    if not rooms:
        assert not r['gateStart'] and len(r['finishes']) < 3
        return None
    met = bool(r['paryiStart'])
    assert [a['kind'] for a in rooms] == ['RestSite', 'Shop', 'Elite'] + ['Boss'] * met
    rest, shop, gate = rooms[:3]
    assert rest['floor'] == r['finishes'][2] + 1
    decisions = [d['choice'] for d in r['decisions'] if d['floor'] == rest['floor']]
    assert len(decisions) <= 1
    store, = [a for a in r['shops'] if a['floor'] == shop['floor']]
    # Gold may change on shop entry. A new relic in the elite reward
    # screen can change HP between the end of combat and the next room.
    assert shop['gold'] == store['left'] and shop['delta'] == store['left'] - store['initial']
    assert shop['entry'] == rest['exit']
    assert shop['exit'] == gate['entry'] == r['gateStart']
    if met:
        assert gate['exit'] == rooms[3]['entry'] == r['paryiStart']
    else:
        assert gate['exit'] == 0 and r['gateEnd'] == 0
    return [rest['entry'], rest['exit'], next(iter(decisions), ''), store['initial'], store['left']]


def reduce_run(r):
    """Keep the fields needed for the summary or a single run's replay."""
    h,p,s=key(r)
    turns=r['finale']
    gate=r['gateStart']>0
    met=r['paryiStart']>0
    if gate:
        assert [f['id'] for f in r['fights'] if f['act']==4]==(['TEA-TEA_GATE']+(['TEA-TEA_FINALE'] if met else []))
    assert (r['act']==4)==gate
    assert gate or not met
    assert not r['won'] or met
    assert (r['ascension']==10)==bool(r['secondBoss'])
    assert all(a['floor']==i+1 for i,a in enumerate(r['path']))
    assert r['formedAct']==(r['path'][r['formed']-1]['act'] if r['formed'] else None)
    assert all(r['formed'] and x>r['formed'] for x in r['linked'])
    assert not met or (r['paryiMax']>0 and 0<=r['paryiHp']<=r['paryiMax'])
    assert all(t['turn']>0 and (t['paperAtEnd'] is None or t['paperAtEnd']>=0) for t in turns)
    # Counting activated turns is stricter than just keeping the four cards.
    tags=[s.rstrip('+') for s in r['deck'] if s.rstrip('+') in CATS[h] and s[0] in 'CUR'
          and p in CATS[h][s.rstrip('+')][4].split('/')]
    fought={f['floor']:f for f in r['fights']}
    n=Counter()
    for t in turns:
        if t['paper']>0:
            n['paper']+=1
            if t['paperAtEnd']==0:n['clear']+=1
            elif t['interrupted']:n['interrupt']+=1
    # Last enemy HP comes from the boss itself, excluding the sketch.
    return dict(hero=h,plan=p,seed=s,opening=r['opening'],ascension=r['ascension'],won=r['won'],
        act=r['act'],floor=r['floor'],hp=r['hp'],gold=r['gold'],last=r['last'],finishes=r['finishes'],
        formed=r['formed'],fa=r['formedAct'],combo=r['firstCombo'],linked=next(iter(r['linked']),None),
        linkedBoss=met and r['floor'] in r['linked'],linkedCount=len(r['linked']),
        built=r['built'],tagged=len(tags),distinct=len(set(tags)),gate=r['gateStart'],gateEnd=r['gateEnd'],
        met=r['paryiStart'],enemy=r['paryiHp'] if met else None,turns=r['paryiTurns'] if met else None,
        solar=next((t['turn'] for t in turns if t['solar']),None),paryiMax=r['paryiMax'],
        paper=n['paper'],clear=n['clear'],interrupt=n['interrupt'],bosses=tuple(r['bosses']+[r['secondBoss']]),
        most=Counter(r['played']),purchases=r['commands'].get('purchase',0),entryGold=r['path'][-2]['gold'] if met else None,
        draft=draft.opening(r,CATS[h],DEFS[h,p]),coat='FUR_COAT' in r['relics'],
        replay=dict(deck=r['deck'],tea=tea_path(r),history=[[t['turn'],t['hp'],t['block'],t['enemy'],t['enemyBlock'],
            t['intent'],t['paper'],t['actions'],t['paperAtEnd'],t['interrupted']] for t in turns],
            fights=[[f['act'],f['floor'],f['entry'],f['hp'],f['turns'],f['id']] for f in fought.values()
                    if f['kind']=='Boss' or f['act']==4],potionCount=r['potionCount'],relicCount=len(r['relics']),
            hpCurve=[t['exit'] for t in r['path']]))
class Cohort:
    def __init__(self,path,ascension,subset=None):
        self.folder=path
        self.meta=json.loads((path/"config.json").read_text())
        self.sources={}
        cfg=self.meta
        assert cfg['ascension']==ascension and cfg['opening']=='native'
        assert cfg['routes']==fingerprint(HERE/'routes.txt')
        assert not (path/'incomplete.txt').exists()
        file=path/'runs.jsonl.gz'
        self.hash=fingerprint(file)
        self.rows={}
        self.seed=set()
        self.groups=defaultdict(list)
        with gzip.open(file,"rt",encoding="utf8") as stream:
            for line in stream:
                r=json.loads(line)
                k=key(r)
                if subset and k[2] not in subset:continue
                assert k not in self.rows and r['ascension']==ascension and 'finale' in r,k
                try:
                    assert_valid(r)
                    row=reduce_run(r)
                    if row['met']:
                        assert row['paryiMax']==(440 if cfg['version']=='v0.2.0' else 700)
                        if row['coat'] and r['finale']:
                            assert r['finale'][0]['enemy']>1, '检查第三幕皮草大衣在第四幕的坐标'
                except Exception as err:
                    raise ValueError(f"{file} 数据不一致 {k}") from err
                self.rows[k]=row
                self.groups[k[:2]].append(row)
                self.seed.add(k[2])
        assert set(self.groups)==set(ROUTES)
        assert len(self.seed)>0 and len(self.rows)==len(ROUTES)*len(self.seed)
        self.seed=sorted(self.seed)
        self.all=list(self.rows.values())
        self.stats=[summarize(self.groups[r]) for r in ROUTES]
        self.total=summarize(self.all)
        for values in self.groups.values():values.sort(key=lambda r:r['seed'])
        self.examples=[draft.example(self.groups[r]) for r in ROUTES]
    def keep(self,root):
        root.mkdir(exist_ok=True,parents=True)
        for name in ("config.json","runs.jsonl.gz"):
            if (self.folder/name).resolve()!=(root/name).resolve():shutil.copyfile(self.folder/name,root/name)
        return self.hash
def check_pairs(a,b):
    assert set(a.rows)==set(b.rows)
    for field in ['routes','game','BaseLib','opening','ascension']:assert a.meta[field]==b.meta[field],field
    for k,old in a.rows.items():
        new=b.rows[k]
        assert old['opening']==new['opening'] and old['bosses']==new['bosses'],(k,old['bosses'],new['bosses'])
STOP_LABELS=['第一幕','第二幕','第三幕途中','第三幕首领','第三幕第二首领','双精英','帕里变身前','太阳神阶段']
THIRD_BOSSES={'AEONGLASS_BOSS':'永世沙漏','QUEEN_BOSS':'女王','TEST_SUBJECT_BOSS':'实验体'}

def third_battles(rows,level=0):
    """Count attempts in encounter order rather than every map with this boss."""
    assert level in (0,10)
    scores=[defaultdict(list) for _ in range(1+(level==10))]
    for r in rows:
        assert r['ascension']==level
        fights=[f for f in r['replay']['fights'] if f[0]==3]
        expected=len(scores) if r['gate'] else {3:1,4:2}.get(stopped_at(r),0)
        assert len(fights)==expected
        for i,(_,floor,entry,end,turns,boss) in enumerate(fights):
            assert boss==r['bosses'][2+i] and boss in THIRD_BOSSES
            assert bool(end)==(i+1<len(fights) or bool(r['gate']))
            if i:
                assert floor==fights[i-1][1]+1
            scores[i][boss].append((entry,end))
    return scores

def stopped_at(r):
    if r['won']:
        return -1
    if r['act']<=2:
        return r['act']-1
    if r['act']==3:
        bosses=[f for f in r['replay']['fights'] if f[0]==3]
        if not bosses or bosses[-1][1]!=r['floor']:
            return 2
        assert 1 <= len(bosses) <= (2 if r['ascension']==10 else 1)
        return 2+len(bosses)
    if not r['met']:
        return 5
    return 7 if r['solar'] else 6

def summarize(rows):
    n=len(rows)
    def num(field):
        return sum(bool(r[field]) for r in rows)
    entrants=[r for r in rows if r['met']]
    winners=[r for r in entrants if r['won']]
    fallen=[r for r in entrants if not r['won']]
    gate=[r for r in rows if r['gate']]
    acts=[sum(len(r['finishes'])>=a for r in rows) for a in (1,2,3,4)]
    assert acts[2]==len(gate) and acts[3]==len(winners)
    stops=Counter(stopped_at(r) for r in rows)
    losses=[stops[i] for i in range(len(STOP_LABELS))]
    assert sum(losses)+len(winners)==n
    assert sum(losses[2:5])==acts[1]-acts[2] and losses[5]==len(gate)-len(entrants)
    assert sum(losses[6:])==len(fallen)
    worn=[r for r in entrants if r['gate']-r['gateEnd']>=20]
    before_first=[r['replay']['history'][0][1]-r['met'] for r in entrants if r['replay']['history']]
    nlink=num('linked')
    cnt=Counter()
    for r in rows:
        for k,v in r['most'].items():
            if k in CATS[r['hero']] and k[0] in 'CUR':cnt[k]+=v
    return dict(n=n,losses=losses,draft=draft.overview(rows),first=sum(r['fa']==1 for r in rows),formed=num('formed'),built=num('built'),formedFloor=med(r['formed']for r in rows),
        tagged=med(r['tagged']for r in rows),distinct=med(r['distinct']for r in rows),combo=num('combo'),
        link=nlink,linkFloor=med(r['linked']for r in rows),linkAct1=sum(bool(r['linked']) and r['linked']<=r['finishes'][0]
             for r in rows if r['finishes'])+sum(bool(r['linked']) for r in rows if not r['finishes']),
        reliable=sum(r['linkedCount']>=3 for r in rows),bossLink=num('linkedBoss'),
        survived=acts+[len(entrants)],gate=len(gate),met=len(entrants),win=len(winners),
        costs=med(r['gate']-r['gateEnd'] for r in gate),start=med(r['met'] for r in entrants),
        costAlive=med(r['gate']-r['gateEnd'] for r in entrants),
        loss20=len(worn),gainAtBoss=sum(n>0 for n in before_first),
        beats=med(r['turns'] for r in entrants),beaten=med(r['hp'] for r in winners),
        leftover=med(r['enemy'] for r in fallen),solar=num('solar'),phase=med(r['solar'] for r in entrants),
        paper=sum(r['paper'] for r in rows),clear=sum(r['clear'] for r in rows),interrupt=sum(r['interrupt'] for r in rows),
        interval=interval(len(winners),n) if len({(r["hero"],r["plan"]) for r in rows})==1 else None,purchases=med(r['purchases']for r in entrants),entryGold=med(r['entryGold']for r in entrants),
        played=cnt.most_common(5))

NEUTRAL={
    'TEA-TEA_DUET':'四手伴奏','TEA-TEA_SWAP_PLATES':'交换餐盘','TEA-TEA_EIGHTH_SLICE':'第八块蛋糕',
    'TEA-TEA_JOINT_SHOP':'合资开店','TEA-TEA_EARLY_CALL':'提前报点',
    'TEA-TEA_FRIENDLY_CHAT':'友好交流','TEA-TEA_MISREAD':'念错名字'
}
def result(r):
    if r['won']:return '击败帕里'
    if r['met']:return '止步帕里'
    if r['gate']:return '止步双精英'
    return '止步第'+'一二三'[r['act']-1]+'幕'

def compare(old,new):
    """Paired changes by seed, retaining the covariance between routes."""
    assert old.seed==new.seed
    changed=Counter()
    deltas=Counter()
    for key in old.rows:
        a,b=old.rows[key],new.rows[key]
        changed[a['won'],b['won']]+=1
        deltas[key[2]]+=int(b['won'])-int(a['won'])
    return dict(up=changed[False,True], down=changed[True,False],
                both=changed[True,True],neither=changed[False,False],
                better=sum(v>0 for v in deltas.values()), worse=sum(v<0 for v in deltas.values()),
                tied=sum(v==0 for v in deltas.values()))

def pair_counts(before,after):
    assert len(before)==len(after)
    assert all(a['seed']==b['seed'] for a,b in zip(before,after))
    return [sum(a['won']==x and b['won']==y for a,b in zip(before,after))
            for x,y in [(False,True),(True,False),(True,True),(False,False)]]

def exports(groups,folder):
    detail=[];rows=[];drafts=[]
    for label,title,g in groups:
        for (h,p),st in zip(ROUTES,g.stats):
            d=st['draft']
            drafts.append([title,NAMES[h],p,d['n'],d['eligible'],d['canPair'],d['pair'],d['canBuild'],d['four'],
                           *(pct(d[k],d['eligible']) for k in ('canPair','pair','canBuild','four'))])
            detail.append([title,g.meta['version'],g.meta['ascension'],NAMES[h],p,st['n'],st['first'],st['formed'],
                st['formedFloor'],st['built'],st['combo'],st['link'],st['linkFloor'],st['linkAct1'],st['reliable'],
                *st['survived'][:3],st['costs'],st['met'],st['start'],st['solar'],st['phase'],st['bossLink'],
                st['win'],pct(st['win'],st['met']),pct(st['win'],st['n']),st['interval'],st['beats'],st['beaten'],
                st['leftover'],st['paper'],st['clear'],st['interrupt'],st['purchases'],st['entryGold'],SIGNALS[h,p],*st['losses']])
            for r in g.groups[h,p]:
                rows.append([title,g.meta['version'],g.meta['ascension'],NAMES[h],p,r['seed'],r['opening'],r['floor'],
                    r['formed'],r['fa'],r['linked'],r['linkedCount'],int(r['built']),r['tagged'],r['distinct'],
                    *(r['finishes']+[None]*4)[:3],r['gate'] or None,r['gateEnd'] if r['gate'] else None,
                    r['met'] or None,r['entryGold'],r['turns'],r['solar'],r['enemy'],r['hp'],r['gold'],
                    result(r),r['last'],int(r['linkedBoss']),r['paper'],r['clear'],r['interrupt'],
                    *r['bosses'],r['purchases'],r['replay']['potionCount'],r['replay']['relicCount'],
                    *(r['replay']['tea'] or [None]*5)])
    savecsv(folder/'选牌机会.csv',[
        '分组','角色','流派','出发','一幕有五次奖励','有机会拿两类','拿到两类','有机会凑四张','拿够四张',
        '有机会拿两类占比','拿到两类占比','有机会凑四张占比','拿够四张占比'],drafts)
    savecsv(folder/'流派明细.csv',[
        '分组','版本','进阶','角色','流派','出发','第一幕成型','成型','首次成型层中位数','结束时仍成型','同场打出两类牌',
        '联动','首次联动层中位数','第一幕联动','至少三场联动','过第一幕','过第二幕','过第三幕','双精英净失血中位数',
        '见帕里','见帕里生命中位数','进入太阳神阶段','变身回合中位数','对帕里联动','击败帕里','见面胜率','全程胜率',
        '全程胜率95%区间','帕里战回合中位数','胜局剩余生命中位数','败局帕里剩余生命中位数','画稿出现回合',
        '交回合前画稿消失','画稿在场时打断帕里','见帕里局加购笔数中位数','入场前金币中位数','联动观察条件',
        *['止步'+s for s in STOP_LABELS]],detail)
    savecsv(folder/'逐局摘要.csv',[
        '分组','版本','进阶','角色','流派','种子','第一幕地图','结束层','首次成型层','成型幕','首次联动层','联动场数',
        '结束时仍成型','结束时流派牌张数','结束时流派牌种数','过第一幕层','过第二幕层','过第三幕层','双精英战前生命',
        '双精英战后生命','见帕里生命','见帕里前金币','帕里回合数','变身回合','帕里剩余生命','玩家剩余生命',
        '剩余金币','结果','最后房间','对帕里联动','画稿出现回合','交回合前画稿消失','画稿在场时打断帕里',
        '第一幕首领','第二幕首领','第三幕首领','第三幕第二首领','加购笔数','药水使用数','遗物数',
        '第四幕换幕后生命','第四幕离开营火生命','第四幕营火选择','第四幕商店可用金币','第四幕商店离店金币'],rows)
    assert all(len(row)==len(rows[0]) for row in rows)
    assert all(len(row)==len(detail[0]) for row in detail)

def stage(st):
    return ' → '.join(map(str,[st['n'],*st['survived'][:3],st['met'],st['win']]))
def playback(g):
    # Avoid repeating seed and hero strings in every replay. The two A0
    # versions share the same ordered seeds so a comparison is one click.
    def pack(r):
        replay=r['replay']
        return [r['act'],r['won'],r['opening'],r['formed'],r['linked'],r['linkedCount'],r['hp'],r['gold'],
            r['last'],r['gate'],r['gateEnd'],r['met'],r['enemy'],r['solar'],r['purchases'],r['built'],
            replay['deck'],replay['history'],replay['fights'],replay['potionCount'],replay['relicCount'],
            replay['hpCurve'],r['finishes'],r['linkedBoss'],r['entryGold'],r['draft']['choices'],stopped_at(r),replay['tea']]
    return dict(version=g.meta['version'],level=g.meta['ascension'],seeds=g.seed,stats=g.stats,total=g.total,
        examples=[g.seed.index(r['seed']) if r else None for r in g.examples],
        records=[[pack(r) for r in g.groups[route]] for route in ROUTES])
def html_report(groups,target,changes,folder):
    source=(HERE/'report.html').read_text()
    data=dict(heroes={k:dict(name=v[0],color=v[2],relic=v[3],desc=v[4]) for k,v in HEROES.items()},
        previous=card_changes.read(HERE/'改动明细.csv'),stops=STOP_LABELS,third=THIRD_BOSSES,
        routes=[dict(key=h,title=p,**DEFS[h,p]) for h,p in ROUTES],neutral=NEUTRAL,
        cards={h:{i:[card[1],card[4],card[5],card[6],card[2],card[3]] for i,card in CATS[h].items()} for h in HEROES},
        groups={label:dict(title=title,**playback(g)) for label,title,g in groups},changes=changes)
    paper=folder/'results/paper/detail.json'
    if paper.exists():
        study=json.loads(paper.read_text(encoding='utf8'))
        if study['source']==groups[1][2].hash:
            data['paper']=study
    assert source.count('/*DATASET*/')==1
    target.parent.mkdir(exist_ok=True,parents=True)
    target.write_text(source.replace('/*DATASET*/',dump(data)),encoding='utf8')

def markdown(groups,out,changes):
    old,new=groups[0][2],groups[1][2]
    a,b=old.total,new.total
    rows=[]
    def w(*args):
        rows.extend(args)
    w('# 云上茶会 · 21 条路线爬塔实测','',
      f'每条路线用同一批 **{len(new.seed)} 个普通难度种子** 出发，调平前后各 {b["n"]:,} 局。自动玩家从起始牌组开始，打完第三幕才有资格挑战帕里。落败的局全部计入。','',
      f'**调平后**，{b["gate"]:,} 局过了第三幕，{b["met"]:,} 局见到帕里，{b["win"]:,} 局取胜。全程通关率 {pct(b["win"],b["n"])}，见到帕里后的胜率 {pct(b["win"],b["met"])}。双精英战净失血中位数为 {val(b["costs"])} 点。','',
      '[交互战报](../../output/茶会爬塔实测.html)　·　[实战选牌示例](试跑手册.md)　·　[选牌机会](选牌机会.csv)　·　[流派明细](流派明细.csv)　·　[逐局摘要](逐局摘要.csv)　·　[测试与复跑说明](README.md)','',
      '## 前后对照','',
      '表中的数字依次为出发、通过第一幕、通过第二幕、通过第三幕、见到帕里、击败帕里的局数。','',
      '| 组别 | 出发 → 一幕 → 二幕 → 三幕 → 帕里 → 通关 | 全程胜率 | 见面胜率 |','|---|---|---:|---:|')
    for label,title,g in groups:
        s=g.total
        w(f'| {title} {g.meta["version"]} | {stage(s)} | {pct(s["win"],s["n"])} | {pct(s["win"],s["met"])} |')
    w('',f'按普通难度的角色、路线和种子一一配对，有 {changes["up"]} 局由败转胜，{changes["down"]} 局由胜转败，{changes["both"]} 局两版都赢，{changes["neither"]} 局两版都输。按种子分别合计 21 条路线，有 {changes["better"]} 个种子的胜场增加，{changes["worse"]} 个减少，{changes["tied"]} 个不变。','',
      '每组使用相同的自动玩家规则，自动玩家按当前版本的牌效预测出牌。同一种子的开场地区和前三幕首领都已逐局核对。升级、选牌、走路和消费会因战况而变化。两个版本同时改了角色与第四幕，差值反映整版变化。','',
      '## 普通难度的成型速度与通关表现','',
      '成型需要至少 4 张同路线的常规奖励牌，其中有至少 3 种牌，包含启动牌和收益牌。联动还要求带着成型牌组进入战斗，同场打出两类牌并观察到机制生效。表中楼层是首次达成条件的中位数。','',
      '| 角色 | 路线 | 一幕成型 | 成型层 | 联动层 | 至少三战联动 | 过三幕 | 见帕里 | 击败帕里 | 见面胜率 | 全程胜率 · 调前 → 调后 |',
      '|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|')
    for (h,p),x,s in zip(ROUTES,old.stats,new.stats):
        w(f'| {NAMES[h]} | {p} | {pct(s["first"],s["n"])} | {val(s["formedFloor"])} | {val(s["linkFloor"])} | {pct(s["reliable"],s["n"])} | {s["gate"]} | {s["met"]} | {s["win"]} | {pct(s["win"],s["met"])} | {pct(x["win"],x["n"])} → {pct(s["win"],s["n"])} |')
    w('','## 各角色最明显的差异','')
    for h in HEROES:
        variants=[(p,s) for (k,p),s in zip(ROUTES,new.stats) if k==h]
        fastest,fs=min(variants,key=lambda t:t[1]['linkFloor'] or float('inf'))
        best,bs=max(variants,key=lambda t:t[1]['win'])
        w(f'- **{NAMES[h]}**　「{fastest}」最早在第 {val(fs["linkFloor"])} 层打出联动（中位数）。「{best}」通关 {bs["win"]}/{bs["n"]} 局。')
    w('','若两条路线并列，上面只列出排在前面的一条。小差距要结合样本量和实际操作判断。','',
      '## 第四幕的消耗','',
      f'第四幕从休息处出发，经过商店，迎战裁纸刀与调色盘，最后挑战帕里。普通难度有 {b["gate"]-b["met"]} 局止步双精英。见到帕里时的生命中位数为 {val(b["start"])}。其中 {b["solar"]} 局看到了太阳神阶段。帕里战时长中位数为 {val(b["beats"])} 回合。','',
      '下表按所有进入双精英战的局统计净失血，包含战后回复和止步双精英的局。见面生命在帕里战开始前记录，胜局余血统计玩家，败局余血统计帕里。除联动次数外，各列均为调平后普通难度的中位数。','',
      '| 角色 | 路线 | 双精英净失血 | 见面生命 | 帕里战联动局数 | 变身回合 | 对局回合 | 胜局余血 | 败局帕里余血 |',
      '|---|---|---:|---:|---:|---:|---:|---:|---:|')
    for (h,p),s in zip(ROUTES,new.stats):
        w('| '+' | '.join([NAMES[h],p]+[val(s[k]) for k in ('costs','start','bossLink','phase','beats','beaten','leftover')])+' |')
    w('','## 乙女音的余额','',
      '按各路线成功见到帕里的局统计，金币取双精英结算后余额，加购次数含终战。','',
      '| 路线 | 局数 | 金币中位数 | 加购笔数中位数 |','|---|---:|---:|---:|')
    for (h,p),s in zip(ROUTES,new.stats):
        if h=='Oto':w(f'| {p} | {s["met"]} | {val(s["entryGold"])} | {val(s["purchases"])} |')
    if len(groups)>2:
        hard=groups[2][2]
        w('','## 进阶 10 压力测试','',
          f'每条路线另跑 {len(hard.seed)} 个种子。第三幕要连续击败两个首领。高进阶采用更宽的出牌搜索，样本与普通难度分开。','',
          '| 角色 | 路线 | 过一幕 | 过二幕 | 过三幕 | 见帕里 | 击败帕里 | 全程胜率 |',
          '|---|---|---:|---:|---:|---:|---:|---:|')
        for (h,p),s in zip(ROUTES,hard.stats):
            w('| '+' | '.join([NAMES[h],p]+[str(x) for x in [*s['survived'][:3],s['met'],s['win']]]+[pct(s['win'],s['n'])])+' |')
        w('','### 进阶 10 的第三幕双首领','',
          '依照实际挑战顺序分开计数。同一局过了第一位才会计入第二行。入场生命和获胜后的剩余生命均取中位数。','',
          '| 次序 | 交手 | 获胜 | 落败 | 入场生命 | 胜局余血 |','|---|---:|---:|---:|---:|---:|')
        last=None
        for i,group in enumerate(third_battles(hard.all,10)):
            samples=[s for attempts in group.values() for s in attempts]
            if last is not None:
                assert len(samples)==last
            won=[end for _,end in samples if end>0]
            last=len(won)
            assert len(samples)-last==hard.total['losses'][3+i]
            w(f'| 第{"一二"[i]}位 | {len(samples)} | {last} | {len(samples)-last} | {val(med(x for x,_ in samples))} | {val(med(won))} |')
        assert last==hard.total['gate']
        w('','想挑战第四幕，建议在第一位首领倒下前接请柬，确保能领到这场奖励。[对照不同接取时点](进阶请柬.md)。复跑未计入进阶 10 的通关率。')
    w('','## 输在了哪里','',
      '每场败局只记一次。进阶 10 的第三幕首领分两场统计。只在玩家回合首次可操作时确认太阳神形态，起手前已经阵亡的局归在变身前。'
      '逐局战报中可以按地点筛出同一流派的败局，分路线的数量也列在[流派明细](流派明细.csv)末尾。','',
      '| 组别 | '+' | '.join(STOP_LABELS)+' |','|---|'+'---:|'*len(STOP_LABELS))
    for label,title,g in groups:
        w('| '+title+' | '+' | '.join(str(n) if i!=4 or label=='a10' else '—' for i,n in enumerate(g.total['losses']))+' |')
    w('','## 普通难度遇到哪位第三幕首领','',
      '只看调平后实际进入首领房间的局。格内是通过局数 / 交手局数。末列是这条路线所有第三幕首领战的入场生命中位数。'
      '不同种子的牌组、遗物和入场生命有差异，交手少时很难判断是否克制。','',
      '| 角色 | 路线 | '+' | '.join(THIRD_BOSSES.values())+' | 入场生命 |',
      '|---|---|---:|---:|---:|---:|')
    for route in [None,*ROUTES]:
        group=new.groups[route] if route else new.all
        scores,=third_battles(group)
        title,plan=(NAMES[route[0]],route[1]) if route else ('全部','合计')
        columns=[]
        for k in THIRD_BOSSES:
            seen=scores[k]
            columns.append(f'{sum(end>0 for _,end in seen)} / {len(seen)}' if seen else '—')
        entry=med(x for seen in scores.values() for x,_ in seen)
        w('| '+' | '.join([title,plan,*columns,val(entry)])+' |')
    w('','## 最后的休息处和商店','',
      '按到达第四幕的局统计。自动玩家在营火优先考虑升级，生命低于上限的 94% 时优先休息。进店前若有预售返款，计入可用金币。支出取每局可用金币与离店余额之差，再取中位数。','',
      '| 组别 | 进入第四幕 | 升级 | 休息 | 其他 | 进店金币中位数 | 支出中位数 | 离店金币中位数 |','|---|---:|---:|---:|---:|---:|---:|---:|')
    for _,title,g in groups:
        rooms=[r['replay']['tea'] for r in g.rows.values() if r['gate']]
        actions=Counter(t[2] for t in rooms)
        other=len(rooms)-actions['SMITH']-actions['HEAL']
        totals=[len(rooms),actions['SMITH'],actions['HEAL'],other,med(t[3] for t in rooms),
                med(t[3]-t[4] for t in rooms),med(t[4] for t in rooms)]
        w('| '+title+' | '+' | '.join(val(v) for v in totals)+' |')
    w('','## 双精英消耗了多少生命','',
      '本表只看活着通过双精英的局。战前生命减战后生命得到净失血，包含战后回复。领奖时还可能再获得生命，例如拿到草莓。'
      '最后一列单独统计进帕里房间后、首次操作前生命增加的局。','',
      '| 组别 | 通过双精英 | 净失血中位数 | 至少损失 20 点 | 领奖后生命增加 | 帕里战开局净回血 |','|---|---:|---:|---:|---:|---:|')
    for label,title,g in groups:
        s=g.total
        rewards=sum(r['met']>r['gateEnd'] for r in g.rows.values() if r['met'])
        w(f'| {title} | {s["met"]} | {val(s["costAlive"])} | {s["loss20"]}（{pct(s["loss20"],s["met"])}） | {rewards} | {s["gainAtBoss"]} |')
    w('','## 如何读这些数字','',
      '- 第一幕成型率、三战联动率与全程胜率均以该路线全部出发局为分母。见面胜率只计算到达帕里的局。空白或「—」表示没有样本。',
      '- 同场观察到机制且打出两类牌，无法证明该联动直接带来了胜利。不同路线共用同一批种子，只在单条路线内计算 Wilson 95% 区间。',
      '- 测试使用游戏本体、BaseLib 和隔离测试存档。自动玩家会偏好路线牌，部分选牌、事件和出牌顺序有局限。数据用于找卡点，不能直接预测真人胜率。','',
      '## 原始记录','')
    for label,title,g in groups:
        w(f'- [{title}](results/{label}/runs.jsonl.gz)　{g.seed[0]} 至 {g.seed[-1]}，共 {len(g.rows):,} 局，[构建信息](results/{label}/config.json)，SHA-256 `{g.hash}`。')
    out.write_text('\n'.join(rows)+'\n',encoding='utf8')

def publish(before,after,hard,folder,target):
    check_pairs(before,after)
    changes=compare(before,after)
    groups=[('before','普通 · 调平前',before),('after','普通 · 调平后',after)]
    if hard:
        for k in ['game','BaseLib','TeaParty','TeaProbe','routes','version']:
            assert hard.meta[k]==after.meta[k],k
        assert not set(hard.seed).intersection(after.seed)
        groups.append(('a10','进阶 10',hard))
    folder.mkdir(exist_ok=True,parents=True)
    for key,title,g in groups:
        print(title,g.meta['version'],stage(g.total))
        g.keep(folder/'results'/key)
    markdown(groups,folder/'实测.md',changes)
    exports(groups,folder)
    guide.write(folder,after,ROUTES,NAMES,DEFS,CATS,val)
    html_report(groups,target,changes,folder)
    print(target)

if __name__=='__main__':
    ap=argparse.ArgumentParser(description='从完整的逐局记录重新生成对照表、交互战报和逐局摘要')
    ap.add_argument('--before',type=Path,default=HERE/'results/before')
    ap.add_argument('--after',type=Path,default=HERE/'results/after')
    ap.add_argument('--a10',type=Path,default=HERE/'results/a10')
    ap.add_argument('--a0-only',action='store_true')
    ap.add_argument('--folder',type=Path,default=HERE)
    ap.add_argument('--html',type=Path,default=ROOT/'output/茶会爬塔实测.html')
    args=ap.parse_args()
    publish(Cohort(args.before,0),Cohort(args.after,0),None if args.a0_only else Cohort(args.a10,10),
            args.folder,args.html)
