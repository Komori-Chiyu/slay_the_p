"""Delay accepting the optional invitation until the first or final act III boss."""
import argparse
from pathlib import Path

from focused import copy_project

JOIN = '''                if(run.Acts.Count==3)Probe.Accept(p);
                if(run.Acts.Count!=4) throw new Exception("join");'''

DEFER = '''                if(act==3 && run.CurrentMapPoint==(run.Map.SecondBossMapPoint??run.Map.BossMapPoint))
                {
                    if(run.Acts.Count!=3 || lateFloor!=0)throw new Exception("early invitation");
                    lateFloor=floor;
                    var old=run.Acts.ToArray();
                    Probe.Accept(p);
                    Probe.Accept(p);
                    if(run.Acts.Count!=4 || !run.Acts.Take(3).SequenceEqual(old))
                        throw new Exception("replacement or duplicate act");
                }
                if(run.Acts.Count!=(lateFloor>0?4:3))throw new Exception("unexpected invitation");'''


def stage(dest, first=False):
    project=copy_project(dest)
    folder=project/'tests/Engine'
    target='(run.Map.SecondBossMapPoint??run.Map.BossMapPoint)'
    if DEFER.count(target)!=1:
        raise ValueError('请复核第三幕首领坐标')
    accept=DEFER.replace(target,'run.Map.BossMapPoint') if first else DEFER
    for name, anchor, new in [
        ('Campaign.cs',JOIN,accept),
        ('CampaignLog.cs','    readonly List<FinaleTurn> finale=[];','    int lateFloor;\n    readonly List<FinaleTurn> finale=[];'),
        ('CampaignLog.cs','reachedSolar,finale,deck=Deck(),','reachedSolar,finale,lateFloor,deck=Deck(),')]:
        path=folder/name
        code=path.read_text(encoding='utf8')
        if code.count(anchor)!=1:
            raise ValueError('请复核延迟接取的测试位置 '+name)
        path.write_text(code.replace(anchor,new),encoding='utf8')
    return project


if __name__=='__main__':
    parser=argparse.ArgumentParser(description='把自动玩家接受请柬的时间推迟到第三幕首领战')
    parser.add_argument('directory', type=Path)
    parser.add_argument('--first',action='store_true',help='在第三幕第一位首领战接取，默认等到最后一位')
    args=parser.parse_args()
    print(stage(args.directory,args.first))
