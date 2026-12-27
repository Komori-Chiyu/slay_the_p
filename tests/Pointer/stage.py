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


def inject(path, *replacements):
    code = path.read_text(encoding='utf8')
    for old, new in replacements:
        if code.count(old) != 1:
            raise ValueError(f'请复核测试位置 {path.name} {old}')
        code = code.replace(old, new)
    path.write_text(code, encoding='utf8')


def main():
    parser = argparse.ArgumentParser(description='为 Xvfb 的鼠标检查创建独立测试目录')
    parser.add_argument('target', type=Path)
    parser.add_argument('--installed', type=Path, help='可同时核对已安装的 TeaParty 目录')
    parser.add_argument('--openings',action='store_true',help='在临时工程的 examples 模式里只复测新版七手牌')
    args = parser.parse_args()
    target = args.target.resolve()
    if target.is_relative_to(ROOT) or args.installed and target.is_relative_to(args.installed.resolve()):
        parser.error('须为项目和安装目录以外的新目录')
    version = json.loads((ROOT/'TeaParty.json').read_text())['version'].lstrip('v')
    dll = target/'bin/Release/net9.0/TeaParty.dll'
    with zipfile.ZipFile(ROOT/f'output/TeaParty-{version}.zip') as z:
        files = {path:z.read('TeaParty/'+path.name) for path in (dll, target/'TeaParty.json')}
    if json.loads(files[target/'TeaParty.json'])['version'].lstrip('v') != version:
        parser.error('发行包清单版本与工程不一致')
    if args.installed:
        for path, data in files.items():
            installed = args.installed/path.name
            if not installed.is_file() or installed.read_bytes() != data:
                parser.error(f'已安装的 {path.name} 缺失或与发行包不一致')
        print('已核对安装目录的 TeaParty.dll 和 TeaParty.json',flush=True)
    target.mkdir(parents=True,exist_ok=False)
    dll.parent.mkdir(parents=True)
    for path,data in files.items():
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
    inject(project/'Probe.cs',
           ('choice.Select();','await Click(choice,hero.Info.Key,screen.GetNode<Control>("CharSelectButtons"));'))
    inject(project/'ArchitectChecks.cs',
           ('NEventRoom.Instance!.OptionButtonClicked(invite,1);',
            'await Probe.ClickEventOption(invite,"accept");'),
           ('NEventRoom.Instance!.OptionButtonClicked(host.CurrentOptions[0],0);',
            'await Probe.ClickEventOption(host.CurrentOptions[0],decline?"decline":"finish");'))
    inject(project/'NativeSelection.cs',
           ('void Confirm()=>AccessTools.Method(typeof(NPlayerHand),"OnSelectModeConfirmButtonPressed").Invoke(hand,[null]);',
            'Task Confirm(string action)=>Click(hand.GetNode<Control>("%SelectModeConfirmButton"),action);'),
           ('await Capture("hand");\n        Confirm();','await Capture("hand");\n        await Confirm("skip");'),
           ('AccessTools.Method(typeof(NPlayerHand),"OnHolderPressed").Invoke(hand,[card]);',
            'await Click(card.Hitbox,"second-strike");'),
           ('await Capture("chosen");\n        Confirm();','await Capture("chosen");\n        await Confirm("confirm");'),
           ('AccessTools.Method(typeof(NChooseACardSelectionScreen),"SelectHolder").Invoke(screen,[guard]);',
            'await Click(guard.Hitbox,"guard");'))
    subprocess.run(['dotnet','build','TeaProbe.csproj','-c','Release','-v','q'],cwd=project,check=True)


if __name__ == '__main__':
    main()
