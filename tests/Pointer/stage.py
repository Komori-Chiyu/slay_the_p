"""Build a temporary copy of the input probe against the release archive."""
import argparse
from pathlib import Path
import hashlib
import json
import shutil
import subprocess
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]


def main():
    parser = argparse.ArgumentParser(description='为 Xvfb 的鼠标检查创建独立测试目录')
    parser.add_argument('target', type=Path)
    parser.add_argument('--installed', type=Path, help='可同时核对已安装的 TeaParty 目录')
    parser.add_argument('--openings',action='store_true',help='在临时工程的 examples 模式里只复测实机图集的七手牌')
    args = parser.parse_args()
    target = args.target.resolve()
    if target.is_relative_to(ROOT):
        parser.error('须为项目外的新目录')
    target.mkdir(parents=True,exist_ok=False)
    version = json.loads((ROOT/'TeaParty.json').read_text())['version'].lstrip('v')
    dll = target/'bin/Release/net9.0/TeaParty.dll'
    dll.parent.mkdir(parents=True)
    with zipfile.ZipFile(ROOT/f'output/TeaParty-{version}.zip') as z:
        for path in (dll, target/'TeaParty.json'):
            data = z.read('TeaParty/'+path.name)
            if args.installed:
                data = (args.installed/path.name).read_bytes()
                assert data == z.read('TeaParty/'+path.name)
            path.write_bytes(data)
    print('TeaParty', version, hashlib.sha256(dll.read_bytes()).hexdigest(), flush=True)
    for pattern in ('src/*.cs','tests/Engine/TeaProbe.*','tests/Engine/*.cs',
                    'tests/Campaign/routes.txt','scripts/plan_sources.py'):
        for f in ROOT.glob(pattern):
            dest = target/f.relative_to(ROOT)
            dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(f,dest)
    project = target/'tests/Engine'
    shutil.copyfile(HERE/'Mouse.cs',project/'Mouse.cs')
    if args.openings:
        shutil.copyfile(HERE/'Openings.cs',project/'Openings.cs')
        examples = project/'Examples.cs'
        source = examples.read_text(encoding='utf8')
        start = source.index('    static readonly Example[] Examples=[')
        end = source.index('    public static async Task CheckExamples',start)
        examples.write_text(source[:start]+'    static Example[] Examples => OpeningExamples;\n\n'+source[end:],encoding='utf8')
    path = project/'Probe.cs'
    code = path.read_text(encoding='utf8')
    start = code.index('            route.EmitSignal(Button.SignalName.Pressed);')
    end = code.index('            Check((p.RunState.Acts',start)
    code = code[:start]+'''            await Answer(route,false);
            Check(p.RunState.Acts.Count==3 && !route.Disabled,"invitation deferred");
            await Answer(route,true);
'''+code[end:]
    replacements = [
        ('public static class Probe','public static partial class Probe'),
        ('choice.Select();','await Click(choice,hero.Info.Key,screen.GetNode<Control>("CharSelectButtons"));'),
        ('!=Flag("UPGRADE"),"route selection"','==true,"route selection"'),
        ('p.RunState.Acts.Count==(Flag("UPGRADE")?3:4)','p.RunState.Acts.Count==4'),
        ('            button.EmitSignal(Button.SignalName.Pressed);\n            await Delay(.4);',
         '            await Click(button,title);\n            await Delay(.4);'),
    ]
    for old, new in replacements:
        if code.count(old) != 1:
            raise ValueError('请复核测试位置 '+old)
        code = code.replace(old,new)
    path.write_text(code,encoding='utf8')
    subprocess.run(['dotnet','build','TeaProbe.csproj','-c','Release','-v','q'],cwd=project,check=True)


if __name__ == '__main__':
    main()
