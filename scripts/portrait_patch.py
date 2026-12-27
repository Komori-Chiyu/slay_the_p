"""Recreate the source-only reverse patch from a saved v0.2.4 source tree."""
import argparse
import json
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[1]
PATTERNS = ("Tea.csproj", "TeaParty.json", "src/**/*.cs", "tests/Engine/*.cs", "tests/Engine/run.py",
            "data/*.txt", "data/heroes.json", "scripts/generate.py", "scripts/terms.py", "scripts/upgrade.py",
            "tests/Cards/*.cs", "tests/Cards/*.csproj", "tests/Balance/*.cs", "tests/Balance/*.csproj")


def files(root):
    return {p.relative_to(root) for pattern in PATTERNS for p in root.glob(pattern)}


def generate(current, archived):
    if json.loads((archived / "TeaParty.json").read_text(encoding="utf8"))["version"] != "v0.2.4":
        raise ValueError("请提供 v0.2.4 的源码备份")
    originals = files(archived)
    if not {Path(p) for p in ("Tea.csproj", "src/BattleArt.cs", "tests/Engine/Probe.cs", "tests/Engine/run.py",
            "data/Komori.txt", "data/heroes.json", "scripts/generate.py", "scripts/terms.py", "scripts/upgrade.py",
            "tests/Cards/Kit.cs", "tests/Balance/Kit.cs")} <= originals:
        raise ValueError("请提供包含 src 和 tests/Engine 的完整备份")
    pieces = []
    for rel in sorted(files(current) | originals):
        new, old = current / rel, archived / rel
        left = "a/" + rel.as_posix() if new.is_file() else "/dev/null"
        right = "b/" + rel.as_posix() if old.is_file() else "/dev/null"
        result = subprocess.run(["diff", "-u", "--suppress-blank-empty", "--label", left, "--label", right,
                                 new if new.is_file() else "/dev/null", old if old.is_file() else "/dev/null"],
                                stdout=subprocess.PIPE)
        if result.returncode not in (0, 1):
            result.check_returncode()
        pieces.append(result.stdout)
    if not any(pieces):
        raise ValueError("两个工程没有差异")
    return b"".join(pieces)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="从 v0.2.4 的备份重建立绘版逆补丁，不包含图片或可执行文件。")
    parser.add_argument("archived", type=Path)
    parser.add_argument("--output", type=Path, default=ROOT / "tests/Campaign/portraits.patch")
    args = parser.parse_args()
    args.output.write_bytes(generate(ROOT, args.archived))
    print(args.output)
