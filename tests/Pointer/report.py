"""Verify pointer hits, screenshots and native engine results from staged probes."""
from pathlib import Path
import argparse
import json
import re
import struct

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = json.loads((ROOT/'TeaParty.json').read_text(encoding='utf8'))
VERSION = MANIFEST['version']
if not __debug__:
    raise RuntimeError('检查日志需要启用 Python 断言，请勿使用 -O')


def check(folder, label, actions, snapshots, count=1):
    summary=(folder/'summary.log').read_text()
    assert summary.startswith('TeaParty '+VERSION+' ·')
    assert any(line.split()[0]==label and 'TEATEST PASS' in line for line in summary.splitlines() if line)
    assert summary.rstrip().endswith(f'PASS {count}/{count} · FAIL 0')
    stdout=(folder/(label+'.stdout.log')).read_text(errors='replace')
    assert f"[TeaParty] {MANIFEST['name']} {VERSION.lstrip('v')} · " in stdout
    assert 'TEATEST FAIL' not in stdout and 'TEATEST PASS' in stdout, label
    clicks=re.findall(r'^TEAPOINTER click (\S+) at \(([^,]+), ([^)]+)\) hover=(.+)$',stdout,re.M)
    actual=[x[0] for x in clicks]
    if label=='select-Nano':
        actual.sort()  # BaseLib can lay out character buttons in a different order.
    assert actual==actions,(label,actual,actions)
    assert all(0<=float(x)<1920 and 0<=float(y)<1080 for _,x,y,_ in clicks)
    for name in snapshots:
        with (folder/(label+'-'+name+'.png')).open('rb') as stream:
            header=stream.read(24)
        assert header.startswith(b'\x89PNG') and struct.unpack('>II',header[16:])==(1280,720)
    print(label,len(clicks),'clicks',len(snapshots),'screens')
    return stdout


if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('menu',type=Path)
    ap.add_argument('uru',type=Path,nargs='?',help='升级星熊的 upgraded Uru 日志')
    ap.add_argument('forms',type=Path,nargs='?',help='古守形态的 forms 日志')
    ap.add_argument('--native',type=Path,help='原生手牌选择和储肉的 native 日志')
    ap.add_argument('--architect',type=Path,help='建筑师接受邀请的 architect 日志')
    ap.add_argument('--architect10',type=Path,help='进阶 10 两位首领后的 architect10 日志')
    ap.add_argument('--ending',type=Path,help='建筑师拒绝邀请的 ending 日志')
    ap.add_argument('--normal',type=Path,help='七人基础遗物开局的 --raw --logs 目录')
    ap.add_argument('--gate',type=Path,help='第四幕完整地图的 --raw --logs 目录')
    ap.add_argument('--hands',type=Path,help='临时工程启用 --openings 时的 examples 日志')
    args=ap.parse_args()
    heroes=sorted(json.loads((ROOT/'data/heroes.json').read_text()))
    select=check(args.menu,'select-Nano',heroes,['selection','details',*('portrait-'+h for h in heroes)])
    assert 'native relic restored' in select and 'at relic TeaRelicDetails' in select and 'PASS select 7/7' in select
    assert all('short relic '+h+' ' in select and 'portrait menu TeaPortrait/'+h in select for h in heroes)
    if args.uru:
        text=check(args.uru,'upgraded-Uru',[],['battle'])
        assert 'inventory + route restored' in text and 'starter upgraded ' in text and 'TEATEST PASS Uru ' in text
    if args.forms:
        text=check(args.forms,'forms-Komori',[],['komori','mori','penguin'])
        assert 'inventory + route restored' in text and 'TEATEST PASS forms Komori' in text
    if args.native:
        text=check(args.native,'native-Komori',['skip','second-strike','confirm','guard'],['hand','chosen','orders'])
        assert 'TEATEST PASS native hand skip, exact copy, exhaust, choose guard' in text
    for folder,label,ascension,decline in [
        (args.architect,'architect-Komori',0,False),
        (args.architect10,'architect10-Rin',10,False),
        (args.ending,'ending-Aine',0,True)]:
        if not folder: continue
        actions=['decline'] if decline else ['accept','finish']
        text=check(folder,label,actions,['architect'])
        assert f'TEATEST PASS architect acts={3 if decline else 4} ascension={ascension}' in text
        assert ('TEATEST architect map checkpoint restored' in text)==(not decline)
        # Third-act boss(es) before the decision, then Paryi only on acceptance.
        before,after=text.split('TEAPOINTER click '+actions[0]+' at ')
        assert before.count('TEATEST architect boss ')==(2 if ascension==10 else 1)
        assert after.count('TEATEST architect boss ')==(0 if decline else 1)
    if args.normal:
        for hero in heroes:
            text=check(args.normal,'normal-'+hero,[],['battle'],len(heroes))
            assert 'inventory + route restored' in text
            assert 'TEATEST indicators '+hero+' ' in text
            assert 'TEATEST PASS '+hero+' ' in text
            if args.hands:
                names={fields[0]:fields[1] for fields in
                       (line.split('|') for line in (ROOT/'data'/(hero+'.txt')).read_text().splitlines())}
                opening=['B01','B01','B01','B04','B02']+{'Nano':['T01'],'Komori':['T03']}.get(hero,[])
                hand=','.join(names[code] for code in opening)
                assert 'TEATEST initial hand '+hand+'\n' in text,hero
    if args.hands:
        text=check(args.hands,'examples-Nano',[],[])
        assert 'TEATEST PASS examples 7' in text
        plays=re.findall(r'^TEAEXAMPLE (\w+) \S+ attack=(\d+) other=0 guard=(\d+) energy=(\d+) hp=\d+ gold=99 ',text,re.M)
        assert sorted(key for key,_,_,_ in plays)==heroes
        assert all(int(energy)==(1 if key=='Shiori' else 0) for key,_,_,energy in plays)
        assert ('Komori','9','9','0') in plays
        assert ('Aine','19','5','0') in plays
        assert ('Uru','20','5','0') in plays
        print(len(plays),'opening hands verified')
    if args.gate:
        text=check(args.gate,'gate-Nano',[],['act4','act4-RestSite','act4-Shop','act4-Elite','paryi','solar'])
        assert re.findall(r'^TEATEST travel (\S+) Travelable$',text,re.M)==['RestSite','Shop','Elite','Boss']
        for token in ['fourth map restored','gate hp 185 165','Paryi hp 700','reached ending']:
            assert 'TEATEST '+token in text
        assert '太阳神帕里 · 击破画稿' in text
