"""Make a separate, test-only project that declines off-route draft picks."""
import argparse
from pathlib import Path
import shutil

ROOT = Path(__file__).resolve().parents[1]
GLOBS = ('Tea.csproj', 'TeaParty.json', 'src/**/*.cs', 'data/*.txt', 'data/heroes.json',
         'assets/*.png', 'assets/portraits/*.png', 'assets/portraits/*.webp',
         'scripts/*.py', 'tests/Engine/*.cs', 'tests/Engine/TeaProbe.csproj',
         'tests/Engine/TeaProbe.json', 'tests/Campaign/routes.txt')

# Draft is called only by the optional reward selector and the shop evaluator.
# Keep the original choices for mandatory rewards, basic cards, special pools,
# colourless cards, events and cards with the shared 通用 or target tag.
ANCHOR = '        if(c is not TeaCard tc)return v;'
FOCUS = '''
        if(!mustPick && tc.D.Hero==Info && key.Length==3 && key[0] is 'C' or 'U' or 'R'
            && tags.TryGetValue((Info.Key,key),out var style)
            && !Tagged(key) && !style.Split('/').Contains("通用"))
            return double.NegativeInfinity;'''


def copy_project(destination):
    root = destination.resolve()
    if root.is_relative_to(ROOT):
        raise ValueError('请指定项目之外的新目录，试验只改变测试组件')
    root.mkdir(parents=True, exist_ok=False)
    for pattern in GLOBS:
        for source in ROOT.glob(pattern):
            target = root / source.relative_to(ROOT)
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(source, target)
    return root


def stage(destination):
    root = copy_project(destination)
    draft = root / 'tests/Engine/CampaignDraft.cs'
    source = draft.read_text()
    if source.count(ANCHOR) != 1 or source.count('offers.Add(new {floor,ids=') != 1:
        raise ValueError('选牌逻辑已改变，请检查实验条件')
    source = source.replace(ANCHOR, ANCHOR + FOCUS)
    source = source.replace('offers.Add(new {floor,ids=', 'offers.Add(new {floor,mustPick,ids=')
    draft.write_text(source, encoding='utf8')
    return root


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description='创建限定普通奖励与商店选牌的对照项目，保留原始模组')
    parser.add_argument('directory', type=Path)
    print(stage(parser.parse_args().directory))
