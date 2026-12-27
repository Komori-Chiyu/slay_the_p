"""Restore either of the tested fourth-act builds in a fresh directory."""
import argparse
from hashlib import sha256
import json
from pathlib import Path
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
CAMPAIGN = ROOT / "tests/Campaign"
ART = ("tea-room", "tea-guests", "tea-sky", "tea-finale", "opening", "second", "rare", "strike", "guard")
AFTER_ART = ("tea-supports", "route1", "route2", "route3", "visits", "drinks", "keepsakes", "promises")
FILES = ("Tea.csproj", "TeaParty.json", "src/**/*.cs", "data/*.txt", "data/heroes.json", *(f"assets/{a}.png" for a in ART),
         "scripts/generate.py", "scripts/terms.py", "scripts/upgrade.py", "scripts/plan_sources.py", "tests/Engine/*.cs",
         "tests/Engine/*.csproj", "tests/Engine/TeaProbe.json", "tests/Engine/run.py", "tests/Campaign/*.py",
         "tests/Campaign/routes.txt", "tests/Cards/*.cs", "tests/Cards/*.csproj",
         "tests/Balance/*.cs", "tests/Balance/*.csproj")
AFTER_FILES = (*(f"assets/{a}.png" for a in AFTER_ART), "scripts/focused.py", "scripts/late.py", "scripts/paper.py",
               "tests/Campaign/SketchTrace.cs", "tests/Campaign/复跑种子.txt",
               "tests/Campaign/results/after/*", "tests/Campaign/results/late10/*")


def restore(directory, version="0.2.0"):
    if not shutil.which("patch"):
        raise RuntimeError("还原对照版需要安装 patch")
    if version not in ("0.2.0", "0.2.4"):
        raise ValueError("可还原的版本为 0.2.0 和 0.2.4")
    dest = directory.resolve()
    if dest.is_relative_to(ROOT):
        raise ValueError("请选择项目之外的新目录，保证现有版本不受影响")
    patches = [CAMPAIGN / "portraits.patch"]
    if version == "0.2.0":
        patches.append(CAMPAIGN / "baseline.patch")
    for patch in patches:
        if not patch.is_file():
            raise FileNotFoundError(patch)
    dest.mkdir(parents=True, exist_ok=False)
    for pattern in FILES + (AFTER_FILES if version == "0.2.4" else ()):
        for src in ROOT.glob(pattern):
            target = dest / src.relative_to(ROOT)
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(src, target)
    for patch in patches:
        subprocess.run(["patch", "-s", "-p1", "--batch", "--forward", "--fuzz=0", "-i", str(patch)],
                       cwd=dest, check=True)
    manifest = json.loads((dest / "TeaParty.json").read_text(encoding="utf-8"))
    if manifest["id"] != "TeaParty" or manifest["version"] != "v" + version:
        raise ValueError("对照版版本号校验失败")
    return dest


def verify(dest, version):
    group = "before" if version == "0.2.0" else "after"
    reference = json.loads((CAMPAIGN / "results" / group / "config.json").read_text(encoding="utf-8"))
    for folder, project, name in [(dest, "Tea.csproj", "TeaParty"), (dest / "tests/Engine", "TeaProbe.csproj", "TeaProbe")]:
        subprocess.run(["dotnet", "build", project, "-c", "Release", "-v", "q"], cwd=folder, check=True)
        dll = folder / "bin/Release/net9.0" / (name + ".dll")
        digest = sha256(dll.read_bytes()).hexdigest()
        if digest != reference[name]:
            raise RuntimeError(f"{name} 与 {group} 实测版不一致，实际 SHA-256 为 {digest}")
        print(f"v{version} {name} 与实测版一致")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description="在新目录还原调平前或调平后的实测工程。")
    parser.add_argument("directory", type=Path)
    parser.add_argument("--version", choices=["0.2.0", "0.2.4"], default="0.2.0")
    parser.add_argument("--verify", action="store_true", help="编译还原的工程，核对实测模组和测试组件的 SHA-256")
    args = parser.parse_args()
    dest = restore(args.directory, args.version)
    if args.verify:
        verify(dest, args.version)
    print(dest)
