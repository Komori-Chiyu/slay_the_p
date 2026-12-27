"""Run extra event scenarios against the DLL inside the trial zip."""
import hashlib
import json
from pathlib import Path
import re
import resource
import shutil
import subprocess
import sys
import tempfile
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ENGINE = ROOT / 'tests/Engine'
sys.path.insert(0, str(ENGINE))
import run


def report(version, dll, lines, output):
    visits = {}
    for line in lines:
        title, i, result = re.fullmatch(r'TEAVISIT (.+?) ([012]) (.+)', line).groups()
        visits.setdefault(title, {})[int(i)] = result
    assert len(visits) == 7 and all(set(v) == {0, 1, 2} for v in visits.values())
    assert len({v[2] for v in visits.values()}) == 1
    rows = [
        f'# 七场茶会事件 · v{version}', '',
        '在 Linux Steam 版 v0.115.0 和 BaseLib 3.4.10 中，取发行压缩包内的 DLL 运行。'
        '七场事件各选过左项、右项和离开，共 21 项通过。', '',
        '| 事件 | 选择第一项 | 选择第二项 |', '|---|---|---|',
    ]
    rows.extend(f'| {title} | {v[0]} | {v[1]} |' for title, v in visits.items())
    rows.extend([
        '', '七次离开均确认牌组、遗物、当前生命、生命上限和金币不变。'
        '金币为零时，预售和薯片的付费选项锁定。仅剩 7 血时不能撬开宠物箱。', '',
        '另用七位角色逐一进入七场事件，核对开场和离开时的叙述视角。'
        '「走失的 MKK」还核对每位角色让它带路、撬开箱子后的专属文本。', '',
        '## 测试条件', '',
        '每个选项都在独立对局中调用游戏事件的选择逻辑。指定菜羽，99 金，生命低于上限 22 点，另发一张普通攻击牌。'
        '延迟生效的遗物会经过序列化检查。需要跨战斗时，用测试命令进入房间并在观察后结束战斗。'
        '披萨用《八分音符》测试首段加成，接一张打击检查能否重复触发。'
        '这是针对结算的检查，未逐项点击图形按钮，结果不计入[整局统计](../Campaign/实测.md)。', '',
        '在项目根目录复跑，依赖见[引擎测试](../Engine/README.md)。[检查程序](check.py)会在临时目录编译单独的测试组件，'
        '复用普通示例测试的入口，替换为[事件场景](Visits.cs)。在指定日志目录查看报告和原始输出。', '',
        '```sh', 'python3 tests/Events/check.py --logs /tmp/tea-visits --timeout 180', '```', '',
        f'模组 DLL 的 SHA-256 为 `{hashlib.sha256(dll).hexdigest()}`。', '',
    ])
    output.write_text('\n'.join(rows), encoding='utf8')


def main():
    args = run.arguments()
    version = json.loads((ROOT / 'TeaParty.json').read_text())['version'].removeprefix('v')
    archive = ROOT / 'output' / f'TeaParty-{version}.zip'
    args.logs.mkdir(exist_ok=True, parents=True)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    with tempfile.TemporaryDirectory(prefix='tea-visits-') as tmp:
        home = Path(tmp)
        args.raw = args.no_build = True
        args.project = home / 'project'
        probe = args.project / 'tests/Engine'
        probe.mkdir(parents=True)
        dest = args.project / run.BIN
        dest.mkdir(parents=True)
        with zipfile.ZipFile(archive) as z:
            data = z.read('TeaParty/TeaParty.dll')
            (dest / 'TeaParty.dll').write_bytes(data)
            (args.project / 'TeaParty.json').write_bytes(z.read('TeaParty/TeaParty.json'))
        print('TeaParty', version, hashlib.sha256(data).hexdigest(), flush=True)
        # Build a second, isolated probe with event fixtures in place of
        # the 24 example hands. The scored campaign binary stays untouched.
        for path in ENGINE.iterdir():
            if (path.suffix == '.cs' and path.name != 'Examples.cs') or path.name in ('TeaProbe.csproj','TeaProbe.json'):
                shutil.copyfile(path, probe / path.name)
        shutil.copyfile(HERE / 'Visits.cs', probe / 'Visits.cs')
        for pattern in ('tests/Campaign/routes.txt', 'scripts/plan_sources.py', 'src/*.cs'):
            for path in ROOT.glob(pattern):
                out = args.project / path.relative_to(ROOT)
                out.parent.mkdir(exist_ok=True, parents=True)
                shutil.copyfile(path, out)
        subprocess.run([args.dotnet, 'build', 'TeaProbe.csproj', '-c', 'Release', '-v', 'q',
                        '-p:GameData=' + str(args.game / run.DATA), '-p:BaseDir=' + str(args.base)],
                       cwd=probe, check=True)
        run.stage_mods(args, home)
        ok, status = run.run_case(args, home, ('examples', 'Nano'))
        output = (args.logs / 'examples-Nano.stdout.log').read_text(errors='replace')
        lines = [s for s in output.splitlines() if s.startswith('TEAVISIT ')]
        stories = {s.split()[1] for s in output.splitlines() if s.startswith('TEASTORY ')}
        print(*lines, status, sep='\n')
        if (not ok or 'TEATEST PASS visits 21' not in status or len(lines) != 21
                or stories != {h.upper() for h in run.HEROES}):
            return 1
        report(version, data, lines, args.logs / '事件检查.md')
        return 0


if __name__ == '__main__':
    sys.exit(main())
