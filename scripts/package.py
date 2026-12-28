"""Build the playable release. Only the mod DLL and its manifest belong in mods/."""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT=Path(__file__).resolve().parents[1]
BINARY=Path("bin/Release/net9.0/TeaParty.dll")
ART=("tea-room","tea-guests","tea-sky","tea-finale-crown","tea-supports","companions","compendium","tea-camp","tea-camp-games","tea-mkk","opening","second","rare","strike","guard","route1","route2","route3","visits","drinks","keepsakes","promises")
PORTRAITS=("Nano","Komori","Komori.mori","Komori.penguin","Rin","Rin.rush","Aine","Oto","Oto.mask","Uru","Shiori")

def fingerprint(data):
    return hashlib.sha256(data).hexdigest()

def package(source,output,check=None):
    manifest=(source/"TeaParty.json").read_bytes()
    metadata=json.loads(manifest)
    version=metadata["version"].removeprefix("v")
    assert metadata["id"]=="TeaParty" and version.replace(".","").isdigit()
    dll=(source/BINARY).read_bytes()
    if not dll.startswith(b'MZ') or any((source/f"assets/{key}.png").read_bytes() not in dll for key in ART):
        raise RuntimeError("模组缺少内嵌图片")
    if tuple(map(int,version.split("."))) >= (0,2,5):
        folder=source/"assets/portraits"
        images={p.stem:p for p in folder.iterdir() if p.suffix in (".png",".webp")}
        for name in PORTRAITS:
            if name not in images or not images[name].stat().st_size or images[name].read_bytes() not in dll:
                raise RuntimeError(f"模组缺少内嵌立绘 {name}")
    if check is not None:
        config=json.loads(check.read_text(encoding="utf-8"))
        if config["version"]!=metadata["version"] or fingerprint(dll)!=config["TeaParty"]:
            raise RuntimeError("发行包与指定的实测版本不一致")
    name=f"TeaParty-{version}.zip"
    archive=output/name
    files={"TeaParty/TeaParty.dll":dll,"TeaParty/TeaParty.json":manifest}
    with tempfile.TemporaryDirectory(dir=output) as tmp:
        stage=Path(tmp)/name
        with zipfile.ZipFile(stage,"w") as z:
            for key,data in files.items():
                item=zipfile.ZipInfo(key,(2026,12,27,0,0,0))
                item.external_attr=0o100644<<16
                z.writestr(item,data,compress_type=zipfile.ZIP_DEFLATED,compresslevel=6)
        with zipfile.ZipFile(stage) as z:
            if z.testzip() or {n:z.read(n) for n in z.namelist()}!=files:
                raise RuntimeError("安装包回读失败")
        stage.replace(archive)
        # Keep the stable ID-based path for historical verification tools.
        if metadata["name"] == "P塔高手":
            named=output/f"P塔高手-{version}.zip"
            stage.write_bytes(archive.read_bytes())
            stage.replace(named)
    print(f"{archive} · {len(dll):,} bytes · DLL SHA-256 {fingerprint(dll)}")
    return archive

def main():
    parser=argparse.ArgumentParser(description="生成 P塔高手 试玩包")
    parser.add_argument("--output",type=Path,default=ROOT/"output")
    parser.add_argument("--dotnet",default="dotnet")
    parser.add_argument("--game-data",type=Path)
    parser.add_argument("--base",type=Path)
    parser.add_argument("--check",type=Path,help="用爬塔实测的 config.json 校验成品散列")
    args=parser.parse_args()
    flags=[]
    if args.game_data: flags+=["-p:GameData="+str(args.game_data.resolve())]
    if args.base: flags+=["-p:BaseDir="+str(args.base.resolve())]
    output=args.output.resolve()
    output.mkdir(parents=True,exist_ok=True)
    subprocess.run([sys.executable,"scripts/docs.py"],cwd=ROOT,check=True)
    subprocess.run([args.dotnet,"build","Tea.csproj","-c","Release",*flags],cwd=ROOT,check=True)
    package(ROOT,output,args.check)
    (output/"SHA256SUMS").write_text("".join(
        f"{fingerprint(p.read_bytes())}  {p.name}\n" for p in sorted([*output.glob("TeaParty-*.zip"), *output.glob("P塔高手-*.zip")])))

if __name__=="__main__": main()
