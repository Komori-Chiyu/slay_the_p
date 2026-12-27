"""Prepare an isolated campaign probe for the act IV targeting comparison."""
from pathlib import Path
import argparse
import shutil

from focused import ROOT, copy_project

POLICIES = {
    'free': '',
    'boss': '''if(j>=0 && c.Type==CardType.Attack && Foes[j].Source.Monster is Tea.Sketch
                    && Foes.Any(f=>f.IsAlive && f.Source.Monster is Tea.Paryi))continue;''',
    'sketch': '''if(j>=0 && c.Type==CardType.Attack && Foes[j].Source.Monster is Tea.Paryi
                    && Foes.Any(f=>f.IsAlive && f.Source.Monster is Tea.Sketch))continue;''',
}


def edit(path, before, after):
    s = path.read_text(encoding='utf8')
    if s.count(before) != 1:
        raise ValueError(f'{path.name} 结构有变，请检查试验位置')
    path.write_text(s.replace(before, after), encoding='utf8')


def stage(destination, policy):
    dest = copy_project(destination)
    engine = dest/'tests/Engine'
    shutil.copyfile(ROOT/'tests/Campaign/SketchTrace.cs', engine/'SketchTrace.cs')
    anchor = 'if(j>=0 && Foes[j].IsDead)continue;'
    edit(engine/'Planner.cs', anchor, anchor+'\n                '+POLICIES[policy])
    edit(engine/'Campaign.cs', 'int SketchHp()=>', '''if(boss!=null)WatchSketch(combat.Enemies.FirstOrDefault(e=>e.IsAlive && e.Monster is Sketch),turns);
            int SketchHp()=>''')
    edit(engine/'Campaign.cs', 'var t=finale[^1];', '''var t=finale[^1];
                RecordSketchTarget(turns,SketchHp(),play,move?.Target);''')
    edit(engine/'Campaign.cs', 'if(boss!=null){paryiHp=boss.CurrentHp;',
         'if(boss!=null){StopWatchingSketches();paryiHp=boss.CurrentHp;')
    edit(engine/'CampaignLog.cs', 'reachedSolar,finale,deck=Deck(),',
         f'reachedSolar,finale,policy="{policy}",sketchState,sketchChoices,sketchDamage,deck=Deck(),')
    return dest


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='只在测试玩家中调整画稿存在时的单体攻击目标')
    ap.add_argument('directory', type=Path)
    ap.add_argument('policy', choices=POLICIES)
    args = ap.parse_args()
    print(stage(args.directory, args.policy))
