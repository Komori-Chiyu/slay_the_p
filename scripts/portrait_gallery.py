"""Publish the unmodified PNG captures from TeaProbe rendering runs."""
import argparse
from html import escape
import json
from pathlib import Path
import shutil
import struct

ROOT = Path(__file__).resolve().parents[1]
HEROES = ("Nano", "Komori", "Rin", "Aine", "Oto", "Uru", "Shiori")


def captures(args, hero):
    yield "选角立绘", args.select / f"select-Nano-portrait-{hero}.png"
    battle = args.battle / f"normal-{hero}-battle.png"
    if hero == "Komori":
        yield "战斗 · 古守", battle if battle.exists() else args.forms / "forms-Komori-komori.png"
        yield "战斗 · 小森", args.forms / "forms-Komori-mori.png"
        yield "战斗 · 企鹅", args.forms / "forms-Komori-penguin.png"
    else:
        yield "战斗形象", battle
        if hero == "Oto" and args.unmasked:
            yield "开战 239 金 · 常服，亮五鳞", args.unmasked / "unmasked-Oto-unmasked.png"
        if hero == "Oto" and args.mask:
            yield "开战 240 金 · 劫匪头套，亮满六鳞", args.mask / "mask-Oto-mask.png"


def screenshot(path, name, label):
    with path.open("rb") as f:
        header = f.read(24)
    if len(header) != 24 or header[:16] != b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR":
        raise ValueError(f"无法识别 PNG 截图 {path}")
    width, height = struct.unpack(">II", header[16:])
    return f"""<figure>
      <a href="{path.name}" title="放大查看{name} · {label}">
        <img alt="{name} · {label}" src="{path.name}" width="{width}" height="{height}" loading="lazy">
      </a>
      <figcaption>{label}<span aria-hidden="true">↗</span></figcaption>
    </figure>"""


def build(args):
    data = json.loads((ROOT / "data/heroes.json").read_text(encoding="utf8"))
    version = json.loads((ROOT / "TeaParty.json").read_text(encoding="utf8"))["version"]
    nav, sections, files = [], [], []
    for i, hero in enumerate(HEROES, 1):
        name, _, tint, relic = data[hero][:4]
        name, relic = escape(name), escape(relic)
        color = f'style="--tone:#{int(tint, 16):06x}"'
        nav.append(f'<a href="#{hero}" {color}>{name}</a>')
        pictures = []
        for label, path in captures(args, hero):
            pictures.append(screenshot(path, name, label))
            files.append(path)
        sections.append(f"""<section id="{hero}" {color}>
    <h2><i>{i:02}</i>{name}<small>初始遗物 · {relic}</small></h2>
    <div class="pair">{''.join(pictures)}</div>
  </section>""")
    page = (PAGE.replace("@VERSION@", escape(version))
            .replace("@NAV@", "\n".join(nav)).replace("@SCENES@", "\n".join(sections)))
    args.output.mkdir(parents=True, exist_ok=True)
    for src in files:
        target = args.output / src.name
        if target.resolve() != src.resolve():
            shutil.copyfile(src, target)
    index = args.output / "index.html"
    index.write_text(page, encoding="utf8")
    print(f"{index} · {version} · {len(sections)} 位角色 · {len(files)} 张实机截图")


PAGE = """<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>P塔高手 · 七人立绘</title>
<style>
*{box-sizing:border-box}
:root{color-scheme:dark;--gold:#f7d396;--line:#40565d;--ink:#102127;--mist:#afc5c6}
body{margin:0;color:#fff4df;font:15px/1.6 system-ui,"Noto Sans CJK SC",sans-serif;
  background:radial-gradient(ellipse at 5% 0,#294650,transparent 58%) fixed,var(--ink)}
main{width:94%;max-width:1600px;margin:auto}
a,button{color:inherit;text-decoration:none;touch-action:manipulation}
a:focus-visible,button:focus-visible{outline:3px solid var(--gold);outline-offset:2px}
header,h1,h2,figcaption,footer,.controls{display:flex;align-items:center;gap:1rem}
header,figcaption,footer{justify-content:space-between}
header{padding:26px 0 18px;flex-wrap:wrap;gap:6px}
h1,h2{font:600 26px/1.45 "Noto Serif CJK SC","Songti SC",serif;margin:0;letter-spacing:.05em}
h1 span{border-left:1px solid #809793;padding-left:16px;font-size:.78em;color:var(--gold)}
header small,footer,h2 small{font:14px/1.65 system-ui,sans-serif;color:var(--mist);letter-spacing:0}
nav{display:grid;grid-template-columns:repeat(7,1fr);position:sticky;top:0;z-index:1;
  background:var(--ink);border-block:1px solid var(--line);box-shadow:0 6px 18px #0b191938}
nav a{text-align:center;padding:12px 0;position:relative;white-space:nowrap}
nav a::before{content:"";display:inline-block;background:var(--tone);width:7px;height:7px;
  transform:rotate(45deg);margin:0 10px 2px 0}
nav a[aria-current],nav a:hover{background:#ffffff0b;box-shadow:inset 0 -2px var(--tone)}
section{padding:24px 0 26px;scroll-margin-top:52px;border-bottom:1px solid var(--line)}
h2{font-size:clamp(20px,2vw,25px);margin-bottom:16px}
h2 i{font:italic 1.1em Georgia,serif;color:var(--gold);border-bottom:3px solid var(--tone)}
h2 small{margin-left:auto;text-align:right}
.pair{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px}
figure{margin:0}
figure a{display:block;background:#09171b;cursor:zoom-in;box-shadow:0 0 0 1px #e9c89945,0 8px 22px #0002}
figure a:hover{box-shadow:0 0 0 2px var(--tone)}
img{display:block;width:100%;height:auto}
figcaption{font-size:14px;padding-top:9px;color:#dbeae6}
figcaption span,footer a{color:var(--gold)}
footer{padding:20px 0 32px}
footer a{white-space:nowrap}
dialog{border:none;padding:0;background:transparent;max-width:98vw;max-height:100dvh;color:inherit}
dialog::backdrop{background:#051115f7}
dialog img{max-width:96vw;max-height:calc(100dvh - 70px);object-fit:contain}
.controls{height:64px;justify-content:center;gap:10px}
.controls a{color:var(--gold);text-decoration:underline;text-underline-offset:4px}
button{background:#23383d;border:1px solid var(--line);border-radius:4px;font:inherit;
  cursor:pointer;min-width:40px;min-height:40px}
button:hover{border-color:var(--gold)}
@media(max-width:820px){
  .pair{grid-template-columns:1fr;gap:13px}
  nav{grid-template-columns:repeat(4,1fr);font-size:14px}
  nav a{padding:9px 0}nav a::before{width:6px;height:6px;margin-right:6px}
  section{scroll-margin-top:86px;padding:20px 0}
  h1{font-size:23px}h2{gap:9px;margin-bottom:13px}
  header{padding:16px 0 12px}header small,footer,h2 small{font-size:12px}
  figcaption{padding-top:6px}
  .controls{font-size:13px;gap:6px}
}
@media(max-width:400px){nav a::before{display:none}.controls{font-size:12px;gap:4px}h2 small{max-width:10em}}
@media(max-height:460px){nav{position:static}section{scroll-margin-top:0}}
</style>
</head>
<body id="top">
<main>
<header><h1>P塔高手<span>七人立绘</span></h1>
<small>@VERSION@　选角与战斗实机对照　·　点画面看大图</small></header>
<nav aria-label="跳到角色">@NAV@</nav>
@SCENES@
<footer><span>单人模式 · 隔离存档实机截图　古守变身使用指定手牌，乙女音的换装演示设置了开战金币。</span>
<a href="#top">回到顶部 ↑</a></footer>
</main>
<dialog aria-labelledby="caption">
  <img id="preview" alt="">
  <div class="controls">
    <button id="prev" aria-label="上一张">←</button>
    <span id="caption" aria-live="polite"></span>
    <button id="next" aria-label="下一张">→</button>
    <a id="original" target="_blank" rel="noopener">原图</a>
    <button id="close" aria-label="关闭">✕</button>
  </div>
</dialog>
<script>
const nav = document.querySelector("nav");
const sections = Array.from(document.querySelectorAll("section"));
function highlight(){
  const line = Math.max(nav.getBoundingClientRect().bottom + 30, innerHeight * .3);
  let active = 0;
  sections.forEach((section, i) => { if(section.getBoundingClientRect().top <= line) active = i; });
  if(scrollY + innerHeight >= document.documentElement.scrollHeight - 1) active = sections.length - 1;
  Array.from(nav.children).forEach((link, i) => {
    if(i === active) link.setAttribute("aria-current","location");
    else link.removeAttribute("aria-current");
  });
}
highlight();
addEventListener("scroll", highlight, {passive:true});
addEventListener("resize", highlight);
const dialog = document.querySelector("dialog");
const pictures = Array.from(document.querySelectorAll("figure a"));
let index = 0;
function show(i){
  index = (i + pictures.length) % pictures.length;
  const link = pictures[index];
  const img = document.querySelector("#preview");
  img.src = link.href;
  img.alt = link.querySelector("img").alt;
  document.querySelector("#caption").textContent = img.alt;
  document.querySelector("#original").href = link.href;
  if(!dialog.open) dialog.showModal();
}
if(dialog.showModal){
  pictures.forEach((link, i) => link.addEventListener("click", e => {
    if(e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
    e.preventDefault();
    show(i);
  }));
  document.querySelector("#prev").onclick = () => show(index-1);
  document.querySelector("#next").onclick = () => show(index+1);
  document.querySelector("#close").onclick = () => dialog.close();
  dialog.onclick = e => { if(e.target === dialog) dialog.close(); };
  dialog.onkeydown = e => {
    if(e.key === "ArrowRight") show(index+1);
    if(e.key === "ArrowLeft") show(index-1);
  };
}
</script>
</body>
</html>
"""


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="用 TeaProbe 渲染截图生成离线角色图册。")
    for flag in ("select", "battle", "forms"):
        mode = "normal" if flag == "battle" else flag
        parser.add_argument("--" + flag, type=Path, required=True, help=f"--mode {mode} 的截图目录")
    for flag in ("mask", "unmasked"):
        parser.add_argument("--" + flag, type=Path, help=f"--mode {flag} 的截图目录")
    parser.add_argument("--output", type=Path, default=ROOT / "output/portraits", help="图册目录")
    try:
        build(parser.parse_args())
    except (OSError, ValueError) as e:
        parser.error(str(e))
