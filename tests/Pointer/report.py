"""Check rendered menu and invitation tests using the real pointer dispatch."""
from pathlib import Path
import argparse
import json
import re
import struct

ROOT = Path(__file__).resolve().parents[2]
VERSION = json.loads((ROOT/'TeaParty.json').read_text())['version']


def check(folder, label, actions, snapshots, count=1):
    summary=(folder/'summary.log').read_text()
    assert summary.startswith('TeaParty '+VERSION+' ·')
    assert any(line.split()[0]==label and 'TEATEST PASS' in line for line in summary.splitlines() if line)
    assert summary.rstrip().endswith(f'PASS {count}/{count} · FAIL 0')
    stdout=(folder/(label+'.stdout.log')).read_text(errors='replace')
    assert '[TeaParty] 小菜茶会 '+VERSION[1:]+' · 单人试玩' in stdout
    clicks=re.findall(r'^TEAPOINTER click (\S+) at \(([^,]+), ([^)]+)\) hover=(.+)$',stdout,re.M)
    assert [x[0] for x in clicks]==actions,clicks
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
    ap.add_argument('uru',type=Path)
    ap.add_argument('forms',type=Path)
    ap.add_argument('--normal',type=Path,help='七人基础遗物开局的 --raw --logs 目录')
    ap.add_argument('--gate',type=Path,help='第四幕完整地图的 --raw --logs 目录')
    ap.add_argument('--hands',type=Path,help='临时工程启用 --openings 时的 examples 日志')
    args=ap.parse_args()
    heroes=sorted(json.loads((ROOT/'data/heroes.json').read_text()))
    select=check(args.menu,'select-Nano',heroes,['selection','details'])
    assert 'native relic restored' in select and 'at relic TeaRelicDetails' in select
    assert all('short relic '+h+' ' in select for h in heroes)
    route=['open','later','open','accept']
    for folder,label,actions,shots in [
        (args.uru,'upgraded-Uru',route,['invite','battle']),
        (args.forms,'forms-Komori',route+['切到小森','变企鹅'],['invite','komori','mori','penguin'])]:
        text=check(folder,label,actions,shots)
        assert 'inventory + route restored' in text and 'TEATEST route 帕里' in text
    if args.normal:
        for hero in heroes:
            text=check(args.normal,'normal-'+hero,route,['invite','battle'],len(heroes))
            assert 'inventory + route restored' in text and 'TEATEST route 帕里' in text
            assert 'TEATEST indicators '+hero+' ' in text
            assert 'TEATEST PASS '+hero+' ' in text
            if args.hands:
                names={fields[0]:fields[1] for fields in
                       (line.split('|') for line in (ROOT/'data'/(hero+'.txt')).read_text().splitlines())}
                hand=','.join(names[code] for code in ['B01','B01','B01','B04','B02'])
                assert 'TEATEST initial hand '+hand+'\n' in text,hero
    if args.hands:
        text=check(args.hands,'examples-Nano',[],[])
        assert 'TEATEST PASS examples 7' in text
        captions=(ROOT/'output/preview/index.html').read_text()
        plays=re.findall(r'^TEAEXAMPLE (\w+) \S+ attack=(\d+) other=0 guard=(\d+) energy=0 hp=\d+ gold=99 ',text,re.M)
        assert sorted(key for key,_,_ in plays)==heroes
        for key,dmg,block in plays:
            assert f'{key}:[{dmg},{block},' in captions,key
        print(len(plays),'opening hands matched to gallery')
    if args.gate:
        text=check(args.gate,'gate-Nano',[],['act4','act4-RestSite','act4-Shop','act4-Elite','paryi','solar'])
        assert re.findall(r'^TEATEST travel (\S+) Travelable$',text,re.M)==['RestSite','Shop','Elite','Boss']
        for token in ['fourth map restored','gate hp 185 165','Paryi hp 700','reached ending']:
            assert 'TEATEST '+token in text
        assert '太阳神帕里 · 击破画稿' in text
