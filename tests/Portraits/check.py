"""Review the actual TeaProbe screenshots, outfit transitions and packaged portraits."""
from pathlib import Path
import argparse
import json
import re
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[2]
HEROES = ("Nano", "Komori", "Rin", "Aine", "Oto", "Uru", "Shiori")
POSES = ("Komori.mori", "Komori.penguin", "Rin.rush", "Oto.mask")


def check(condition, detail):
    if not condition:
        raise ValueError(detail)


def art():
    release = (ROOT / "TeaParty.json").read_bytes()
    tag = json.loads(release)["version"]
    # Historical projects predate the combat atlas. Key the extra checks off
    # the project rather than the DLL, so a missing resource cannot hide itself.
    companions = "assets/companions.png" in (ROOT / "Tea.csproj").read_text(encoding="utf8")
    portraits = HEROES + POSES
    with ZipFile(ROOT / f"output/TeaParty-{tag.lstrip('v')}.zip") as archive:
        check(archive.read("TeaParty/TeaParty.json") == release, "安装包版本不一致")
        dll = archive.read("TeaParty/TeaParty.dll")
        if companions:
            atlas = (ROOT / "assets/companions.png").read_bytes()
            check(atlas.startswith(b"\x89PNG\r\n\x1a\n") and atlas in dll, "战斗伙伴图集缺失或损坏")
        for stem in portraits:
            choices = [ROOT / "assets/portraits" / (stem + ext) for ext in (".png", ".webp")]
            check(any(p.is_file() and p.stat().st_size and p.read_bytes() in dll for p in choices), stem)
    print(tag, f"{len(portraits)} 张立绘已内嵌" + ("，战斗伙伴图集已内嵌" if companions else ""))


def audit(folder, case, *required):
    lines = (folder / (case + ".stdout.log")).read_text(encoding="utf8", errors="replace").splitlines()
    check(not any("TEATEST FAIL" in s or "[TeaParty] 忽略立绘" in s for s in lines), case)
    messages = [s[8:] for s in lines if s.startswith("TEATEST ")]
    for prefix in ("PASS ", *required):
        check(any(s.startswith(prefix) for s in messages), f"{case} 缺少 {prefix}")
    print(case, next(s for s in messages if s.startswith("PASS ")))
    return [s.split()[2].split("/")[1] for s in messages if s.startswith("portrait battle TeaPortrait/")]


def verify(args):
    art()
    audit(args.select, "select-Nano", "PASS select 7/7", "native relic restored",
          *(f"portrait menu TeaPortrait/{key} " for key in HEROES))
    shots = []
    for key in HEROES:
        label = f"normal-{key}"
        poses = audit(args.battle, label, "inventory + route restored", "reward cards 54",
                      f"indicators {key} ", f"PASS {key} ")
        check(poses[0] == key, label)
        shots.extend([args.select / f"select-Nano-portrait-{key}.png", args.battle / f"{label}-battle.png"])
    forms = audit(args.forms, "forms-Komori", "PASS forms Komori")
    check(forms[-4:] == ["Komori", "Komori.mori", "Komori.penguin", "Komori"], forms)
    shots.extend(args.forms / f"forms-Komori-{k}.png" for k in ("mori", "penguin"))
    for mode, folder, balance, outfit in [("mask", args.mask, "240 -> 236", "Oto.mask"),
                                           ("unmasked", args.unmasked, "239 -> 240", "Oto")]:
        poses = audit(folder, mode + "-Oto", f"PASS {mode} Oto {balance}",
                      "picked 4 金 · 余 236 金" if mode=="mask" else "picked 不加购")
        check(len(poses)>=3 and set(poses)=={outfit}, poses)
        shots.append(folder / f"{mode}-Oto-{mode}.png")
    gallery = ROOT / "output/portraits"
    links = re.findall(r'<img [^>]*src="([^"]+)"', (gallery / "index.html").read_text(encoding="utf8"))
    check(sorted(links)==sorted(f.name for f in shots), "图册截图列表不一致")
    for f in shots:
        check(f.read_bytes()==(gallery/f.name).read_bytes(), f.name)
    print(f"图册 {len(shots)} 张均与引擎截图一致")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="检查模组立绘、七人实战与换装截图")
    for key in ("select", "battle", "forms", "mask", "unmasked"):
        parser.add_argument("--" + key, type=Path, required=True)
    verify(parser.parse_args())
