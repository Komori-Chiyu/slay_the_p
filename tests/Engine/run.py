#!/usr/bin/env python3
"""Run the TeaParty engine tests with a disposable game, profile and mod list.

Examples (run from the project root on Linux):
    python3 tests/Engine/run.py Komori
    python3 tests/Engine/run.py --mode all --jobs 3 --logs output/engine --raw
    python3 tests/Engine/run.py --project /path/to/trial --mode combo
    python3 tests/Engine/run.py --mode sleep --no-build

The default build is isolated. --no-build uses both bin/Release/net9.0
assemblies in the selected project, so its planner sees the same card effects.
"""
import argparse
import concurrent.futures
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time

ROOT = Path(__file__).resolve().parents[2]
HEROES = ("Nano", "Komori", "Rin", "Aine", "Oto", "Uru", "Shiori")
FLAGS = {
    "family": ("TEA_FAMILY",), "family-mixed": ("TEA_FAMILY","TEA_FAMILY_MIXED"), "family-invite": ("TEA_FAMILY_INVITE",),
    "mkk": ("TEA_MKK",),
    "rooms": ("TEA_ROOMS",),
    "edges": ("TEA_EDGES",),
    "cues": ("TEA_CUES",),
    "hair": ("TEA_HAIR",),
    "native": ("TEA_NATIVE",),
    "architect": ("TEA_ARCHITECT",), "ending": ("TEA_ARCHITECT","TEA_DECLINE"), "architect10": ("TEA_ARCHITECT","TEA_A10"),
    "examples": ("TEA_EXAMPLES",),
    "glass": ("TEA_GLASS",),
    "forms": ("TEA_FORMS",),
    "mask": ("TEA_MASK",),
    "unmasked": ("TEA_UNMASKED",),
    "cards": ("TEA_CARDS",),
    "resume": ("TEA_BOSS", "TEA_GATE", "TEA_RESUME"),
    "a10": ("TEA_BOSS", "TEA_GATE", "TEA_A10"),
    "gate": ("TEA_BOSS", "TEA_GATE"), "select": ("TEA_SELECT",), "normal": (), "boss": ("TEA_BOSS",), "upgraded": ("TEA_UPGRADE",),
    "spend": ("TEA_SPEND",), "combo": ("TEA_COMBO",), "sleep": ("TEA_BOSS", "TEA_SLEEP"),
}
SPECIAL = {"hair":"Nano","native":"Komori","architect":"Komori","ending":"Aine","architect10":"Rin","examples":"Nano","glass":"Nano","forms":"Komori","mask":"Oto","unmasked":"Oto","resume":"Aine","a10":"Rin","gate":"Nano","select":"Nano","spend":"Oto","combo": "Oto", "sleep": "Shiori"}
EXE = "SlayTheSpire2"
SPECIAL["edges"] = "Aine"
SPECIAL["mkk"] = "Uru"
SPECIAL["family"] = "Uru"
SPECIAL["family-mixed"] = "Uru"
SPECIAL["family-invite"] = "Uru"
DATA = "data_sts2_linuxbsd_x86_64"
BIN = Path("bin/Release/net9.0")


def failed(line):
    # The installed client reports the same native FMOD bank warning with
    # no mods under the Dummy audio driver. Preserve the line in --raw logs.
    return (line.startswith(("TEATEST FAIL", "[ERROR]", "ERROR: System"))
            and not line.startswith("[ERROR] Act music bank failed to load after 3 attempts;"))


def positive(value):
    number = int(value)
    if number < 1:
        raise argparse.ArgumentTypeError("请输入大于零的整数")
    return number


def arguments():
    roots = [Path.home() / ".local/share/Steam/steamapps", Path.home() / ".steam/steam/steamapps"]
    steam = next((p for p in roots if (p / "common/Slay the Spire 2" / EXE).is_file()), roots[0])
    parser = argparse.ArgumentParser(description="在独立临时目录中运行 Linux 版《杀戮尖塔 2》引擎测试。")
    parser.add_argument("hero", nargs="?", type=str.capitalize, choices=HEROES, help="只测试指定角色")
    parser.add_argument("--game", type=Path, default=steam / "common/Slay the Spire 2",
                        help="游戏根目录或 SlayTheSpire2 可执行文件")
    parser.add_argument("--base", type=Path, default=steam / "workshop/content/2868840/3737335127/BaseLib",
                        help="含 BaseLib.dll、BaseLib.pck、BaseLib.json 的目录")
    parser.add_argument("--project", type=Path, default=ROOT, help="模组工程目录，也支持 baseline.py 的输出目录")
    parser.add_argument("--mode", choices=[*FLAGS, "all"], default="normal", help="默认 normal，all 运行全部游戏内回归测试")
    parser.add_argument("--jobs", type=positive, default=1, help="并发游戏进程数，默认 1")
    parser.add_argument("--timeout", type=positive, default=120, help="每局超时秒数，默认 120")
    parser.add_argument("--logs", type=Path, default=ROOT / "output/engine", help="总榜 summary.log 的保存目录")
    parser.add_argument("--raw", action="store_true", help="额外保留每局的原始标准输出和引擎日志")
    parser.add_argument("--portraits", type=Path, help="将指定目录的外置立绘放入临时游戏目录")
    parser.add_argument("--require-portraits", action="store_true", help="要求本次检查的人物有立绘，回退到旧图时报错")
    parser.add_argument("--xvfb", type=Path, help="用独立的 Xvfb 渲染并在日志目录保存截图")
    parser.add_argument("--dotnet", default="dotnet", help=".NET 9 SDK 的 dotnet 可执行文件")
    parser.add_argument("--no-build", "--skip-build", action="store_true", help="直接使用现有的 Release 构建")
    args = parser.parse_args()
    if args.xvfb:
        args.xvfb=args.xvfb.resolve()
        if not args.xvfb.is_file():parser.error("未找到 Xvfb")
        args.timeout=max(args.timeout,300)
    if args.portraits and not args.portraits.is_dir():
        parser.error("未找到立绘目录")
    if args.mode in SPECIAL and args.hero and args.hero != SPECIAL[args.mode]:
        parser.error(f"{args.mode} 只支持 {SPECIAL[args.mode]}")
    for attr in ("game", "base", "project", "logs"):
        setattr(args, attr, getattr(args, attr).expanduser().resolve())
    if args.game.is_file():
        args.game = args.game.parent
    if args.base.is_file():
        args.base = args.base.parent
    if (args.base / "BaseLib/BaseLib.dll").is_file():
        args.base /= "BaseLib"
    protected = [args.game, args.base, Path.home() / ".local/share/SlayTheSpire2",
                 Path.home() / ".config/SlayTheSpire2"]
    if any(args.logs.is_relative_to(p.resolve()) for p in protected):
        parser.error("日志目录必须独立于游戏、BaseLib 和用户存档目录。")
    return args


def environment(home):
    # Do not inherit Steam IDs, test flags, profile overrides or an existing XDG tree.
    env = {"PATH": os.environ.get("PATH", os.defpath), "LANG": "C.UTF-8",
           "DOTNET_PROCESSOR_COUNT": "4", "DOTNET_CLI_TELEMETRY_OPTOUT": "1",
           "DOTNET_NOLOGO": "1", "DOTNET_CLI_HOME": str(home), "HOME": str(home)}
    for key, sub in (("XDG_DATA_HOME", "share"), ("XDG_CONFIG_HOME", "config"),
                     ("XDG_CACHE_HOME", "cache"), ("XDG_STATE_HOME", "state"),
                     ("XDG_RUNTIME_DIR", "runtime"), ("TMPDIR", "tmp")):
        path = home / sub
        path.mkdir(mode=0o700, parents=True, exist_ok=True)
        env[key] = str(path)
    return env


def build(args, tmp):
    if args.no_build:
        return args.project / BIN / "TeaParty.dll", args.project / "tests/Engine" / BIN / "TeaProbe.dll"
    dotnet = shutil.which(os.path.expanduser(args.dotnet))
    if not dotnet:
        raise RuntimeError("未找到 dotnet。请用 --dotnet 指定 .NET 9 SDK，或用 --no-build 指向已编译项目。")
    dotnet = str(Path(dotnet).resolve())
    env = environment(tmp / "compiler-home")

    def compile_project(folder, file):
        result = subprocess.run([dotnet, "build", file, "-c", "Release", "--disable-build-servers",
                                 f"-p:GameData={args.game / DATA}", f"-p:BaseDir={args.base}"],
                                cwd=folder, env=env, stdout=subprocess.PIPE,
                                stderr=subprocess.STDOUT, text=True, errors="replace")
        if result.returncode:
            raise RuntimeError(f"编译 {file} 失败\n{result.stdout[-5000:]}")

    def compile_mod(source, folder):
        # The generator writes obj/TeaModels.g.cs. Keep this and all SDK outputs
        # inside the scratch tree, even if another build is running concurrently.
        for name in ("Tea.csproj", "TeaParty.json", "scripts/*.py", "assets/*.png", "assets/portraits/*.png", "assets/portraits/*.webp", "data/heroes.json",
                     "data/*.txt", "src/**/*.cs"):
            for path in source.glob(name):
                dest = folder / path.relative_to(source)
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(path, dest)
        compile_project(folder, "Tea.csproj")
        return folder / BIN / "TeaParty.dll"

    main = tmp / "main"
    mod = compile_mod(args.project, main)
    probe = main / "tests/Engine"
    probe.mkdir(parents=True)
    for path in (args.project / "tests/Engine").iterdir():
        if path.suffix in (".cs", ".csproj"):
            shutil.copyfile(path, probe / path.name)
    (probe.parent / "Campaign").mkdir()
    shutil.copyfile(args.project / "tests/Campaign/routes.txt", probe.parent / "Campaign/routes.txt")
    compile_project(probe, "TeaProbe.csproj")
    return mod, probe / BIN / "TeaProbe.dll"


def stage_mods(args, tmp):
    mod, probe = build(args, tmp)
    files = {
        "TeaParty": (args.project / "TeaParty.json", mod),
        "TeaProbe": (args.project / "tests/Engine/TeaProbe.json", probe),
        "BaseLib": tuple(args.base / ("BaseLib." + ext) for ext in ("json", "dll", "pck")),
    }
    for name, sources in files.items():
        folder = tmp / "mods" / name
        folder.mkdir(parents=True)
        for src in sources:
            shutil.copyfile(src, folder / src.name)
    if args.portraits:
        folder=tmp/"mods/TeaParty/portraits"
        folder.mkdir()
        for src in args.portraits.iterdir():
            if src.is_file() and src.suffix in (".png",".webp"):
                shutil.copyfile(src,folder/src.name)


def run_case(args, tmp, case, campaign=None, detail=False):
    mode, hero = case
    label = f"{mode}-{hero}"
    start = time.monotonic()
    with tempfile.TemporaryDirectory(prefix=label + "-", dir=tmp) as folder:
        work = Path(folder)
        home, game = work / "home", work / "game"
        env = environment(home)
        env["TEA_TEST_HERO"] = hero
        if args.require_portraits:
            env["TEA_REQUIRE_PORTRAITS"]="1"
        if campaign is not None:
            env["TEA_CAMPAIGN"] = campaign
            env["TEA_OPENING"] = args.opening
            env["TEA_ASCENSION"] = str(args.ascension)
            env["TEA_DETAIL"] = str(int(detail))
            env["TEA_OUTPUT"] = str(args.logs / (label + ".jsonl"))
        else:
            env.update({flag: "1" for flag in FLAGS[mode]})
        settings = home / "share/SlayTheSpire2/default/1/settings.save"
        settings.parent.mkdir(parents=True)
        settings.write_text(json.dumps({"schema_version": 8, "language": "zhs", "skip_intro_logo": True,
                                        "volume_master": 0, "volume_bgm": 0, "volume_sfx": 0, "volume_ambience": 0,
                                        "seen_ea_disclaimer": True,
                                        "mod_settings": {"mods_enabled": True}}), encoding="utf-8")
        # Copy the executable: Godot resolves the mod directory relative to the
        # real executable, so a symlink to the original binary would break isolation.
        shutil.copytree(tmp / "mods", game / "mods")
        shutil.copy(args.game / EXE, game / EXE)
        for item in [args.game / DATA, args.game / (EXE + ".pck"), args.game / "release_info.json",
                     *args.game.glob("lib*.so*")]:
            if item.exists():
                (game / item.name).symlink_to(item)
        stdout, engine = work / "stdout.log", work / "engine.log"
        cmd = ["./" + EXE, "--force-steam=off", "--headless", "--audio-driver", "Dummy",
               "--max-fps", "90", "--log-file", str(engine)]
        display=None
        try:
            if args.xvfb:
                display=subprocess.Popen([args.xvfb,"-displayfd","1","-screen","0","1440x900x24",
                                         "-nolisten","tcp","-noreset"], stdout=subprocess.PIPE,env=env)
                number=display.stdout.readline().decode().strip()
                if not number.isdecimal(): raise RuntimeError("Xvfb 启动失败")
                env.update(DISPLAY=":"+number,TEA_RENDER="1",LIBGL_ALWAYS_SOFTWARE="1",LP_NUM_THREADS="4")
                cmd[2:3]=["--rendering-method","gl_compatibility","--display-driver","x11",
                          "--windowed","--resolution","1280x720"]
            with stdout.open("wb") as stream:
                result = subprocess.run(cmd, cwd=game, env=env, stdout=stream, stderr=subprocess.STDOUT,
                                        timeout=args.timeout)
            if mode == "resume" and not result.returncode and b"TEATEST checkpoint ready" in stdout.read_bytes():
                env["TEA_COLD"] = "1"
                with stdout.open("ab") as stream:
                    result = subprocess.run(cmd, cwd=game, env=env, stdout=stream, stderr=subprocess.STDOUT,
                                            timeout=args.timeout)
            code = result.returncode
        except subprocess.TimeoutExpired:
            code = "timeout"
        finally:
            if display:
                display.terminate()
                display.wait(timeout=10)
                for screenshot in (home/"share/SlayTheSpire2").glob("*.png"):
                    shutil.copyfile(screenshot,args.logs/(label+"-"+screenshot.name))
        if args.raw:
            for log in (stdout, engine):
                if log.is_file():
                    shutil.copyfile(log, args.logs / (label + "." + log.name))
        lines = stdout.read_text(encoding="utf-8", errors="replace").splitlines()
        fails = [line for line in lines if failed(line)]
        passes = [line for line in lines if line.startswith("TEATEST PASS")]
        ok = bool(passes) and not fails and code == 0
        if fails:
            detail = fails[0] if fails[0].startswith("TEATEST") else "TEATEST FAIL " + fails[0]
        elif ok:
            detail = passes[-1]
        else:
            errors = [line for line in lines if line.startswith(("[ERROR]", "ERROR:", "TEATEST "))]
            reason = errors[-1] if errors else (lines[-1] if lines else "无输出")
            detail = f"TEATEST FAIL exit={code} · {reason}"
        return ok, f"{label:<19} {time.monotonic() - start:6.1f}s  {detail[:500]}"


def main():
    # The Linux launcher disables core dumps. Log auditing is cross-platform.
    import resource
    args = arguments()
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    for path in (args.game / EXE, args.game / (EXE + ".pck"), args.game / DATA / "sts2.dll",
                 args.base / "BaseLib.dll", args.project / "TeaParty.json"):
        if not path.is_file():
            raise FileNotFoundError(path)
    cases = [(mode, hero) for mode in FLAGS if args.mode in (mode, "all")
             for hero in HEROES if args.hero in (None, hero) and SPECIAL.get(mode, hero) == hero]
    args.logs.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="slay-engine-") as scratch:
        tmp = Path(scratch)
        stage_mods(args, tmp)
        manifest = json.loads((tmp / "mods/TeaParty/TeaParty.json").read_text(encoding="utf-8"))
        header = f"TeaParty {manifest['version']} · {args.mode} · {len(cases)} 局"
        print(header, flush=True)
        rows = {}
        passed = 0
        with concurrent.futures.ThreadPoolExecutor(max_workers=args.jobs) as pool:
            tasks = {pool.submit(run_case, args, tmp, case): case for case in cases}
            for task in concurrent.futures.as_completed(tasks):
                ok, line = task.result()
                passed += int(ok)
                rows[tasks[task]] = line
                print(line, flush=True)
        total = f"PASS {passed}/{len(cases)} · FAIL {len(cases) - passed}"
        summary = "\n".join([header, *(rows[case] for case in cases), total, ""])
        (args.logs / "summary.log").write_text(summary, encoding="utf-8")
        print(total, flush=True)
        return 0 if passed == len(cases) else 1


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, RuntimeError, ValueError) as exc:
        sys.exit(f"引擎测试未能运行 · {exc}")
