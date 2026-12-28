#!/usr/bin/env python3
"""Build every Markdown card list and both offline indexes from game data."""

from collections import Counter
from html import escape
import json
import re
from pathlib import Path
import sys

sys.dont_write_bytecode = True
from generate import DATA, ROOT, heroes, read
from terms import TIPS

HERE = Path(__file__).resolve().parent
OUTPUT = "小菜茶会图鉴.html"
TYPES = ("攻击", "技能", "能力")
RARITIES = {"B": "基础", "C": "普通", "U": "罕见", "R": "稀有", "A": "特殊", "T": "衍生"}
# Keep sheet order and featured cards aligned with src/CardArt.cs.
ART = {"Nano": (0,"R04"), "Komori": (1,"R04"), "Rin": (2,"R02"), "Aine": (3,"R01"),
       "Oto": (4,"R02"), "Uru": (5,"R02"), "Shiori": (6,"A02")}
ILLUSTRATIONS = [
    ["C13","C01","C01","C13","C04","C12","C16"],
    ["C06","C02","C02","C02","C02","C13","C06"],
    ["C08","C15","C12","C06","C07","C07","C03"],
]
SCHOOLS = {
    "Nano": ["养蝠", "离场", "合奏"],
    "Komori": ["情绪", "企鹅", "肉肉"],
    "Rin": ["酿酒连击", "残血", "回血追击"],
    "Aine": ["冷藏", "热端", "温差"],
    "Oto": ["存钱", "花钱", "物理"],
    "Uru": ["自动", "轮换", "蓄力"],
    "Shiori": ["催眠", "物理", "持续"],
}



def catalog(key):
    out = []
    cell, feature = ART[key]
    art = {"B01": ("strike",cell), "B02": ("guard",cell),
           "B03": ("opening",cell), "B04": ("second",cell), feature: ("rare",cell)}
    for i,sheet in enumerate(ILLUSTRATIONS,1):
        art[sheet[cell]] = (f"route{i}",cell)
    if key == "Oto":
        art["C03"] = ("second",7)
    order = SCHOOLS[key] + ["通用"]
    for uid, name, cost, kind, labels, text, upgrade, _, _ in read(key):
        prefix = uid[0]
        pool = {"B": "基础", "A": "先古", "M": "多人", "T": "衍生"}.get(prefix, "常规")
        rarity = RARITIES.get(prefix) or ("罕见" if uid < "M04" else "稀有")
        # The campaign fixtures still identify this route by its original key.
        if key == "Rin":
            labels = labels.replace("卖血连击", "酿酒连击")
        tags = sorted(labels.split("/"), key=order.index)
        out.append(dict(id=uid, name=name, type=kind, rarity=rarity, pool=pool,
                        tags=tags, cost=cost, text=text, upgrade=upgrade))
        if uid in art:
            out[-1]["art"] = art[uid]
    assert sum("art" in card for card in out) == len(art), key
    return out


def shared_pool():
    """Read all seven colorless cards and their illustrations from the live definitions."""
    source = (ROOT / "src/Neutral.cs").read_text(encoding="utf8")
    art = (ROOT / "src/CardArt.cs").read_text(encoding="utf8")
    appendix = (ROOT / "卡牌附录.md").read_text(encoding="utf8")
    pattern = (r'public sealed class (Tea\w+)\(\) : NeutralTeaCard\((\d+), CardType\.(\w+), '
               r'CardRarity\.(\w+), TargetType\.\w+,\s*HeroCatalog\.\w+, "([^"]+)", "([^"]+)"(, true)?\)')
    changes = re.compile(r'\{IfUpgraded:show:(\d+)\|(\d+)\}')
    cards = []
    for i, (key, cost, kind, quality, name, raw, exhaust) in enumerate(re.findall(pattern, source), 1):
        rarity = {"Rare":"稀有", "Uncommon":"罕见", "Event":"事件"}[quality]
        card_type = {"Attack":"攻击", "Skill":"技能"}[kind]
        portrait = "R_shop" if quality=="Rare" else "U_"+key
        sheet, cell = re.findall(r'"'+portrait+r'"\s*=>\s*\("(\w+)",(\d)\)',art)[0]
        (up, base), = changes.findall(raw)
        assert f"| {name} | {cost} {card_type[0]} | {rarity} |" in appendix
        assert f"{base}（{up}）" in next(s for s in appendix.splitlines() if s.startswith(f"| {name} |"))
        text = changes.sub(base,raw) + ("消耗。" if exhaust else "")
        effect = next(t for t in ("伤害","格挡","抽牌") if t in text or t=="抽牌" and "抽" in text)
        tags = [label for term,label in (("伤害","伤害"),("抽","抽牌"),("格挡","格挡"),
                ("能量","能量"),("虚弱","虚弱"),("回复","回血")) if term in text]
        cards.append(dict(id=f"N{i:02}", name=name, cost=cost, type=card_type, rarity=rarity,
                          pool="事件" if quality=="Event" else "无色", tags=tags,
                          text=text, upgrade=f"{effect} {base} → {up}。", art=(sheet, int(cell))))
    assert len(cards)==7 and sum(c['pool']=="事件" for c in cards)==2
    return dict(name="无色牌", number="✦", color="#96cabb", accent="#276255", cards=cards,
        badge='<svg width="50" height="50" viewBox="0 0 50 50" fill="none" stroke="#276255" '
              'stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'
              '<path d="M6 20h30v4c0 19-30 19-30 0z" fill="#c8e1d5"/>'
              '<path d="M36 21c12-4 12 12-2 10M5 41h35M15 15c4-4-4-6 0-10M24 15c5-4-4-6 0-10"/></svg>',
        relic="共同牌池", summary="五张可以在无色奖励和商店里拿到。另两张只在事件里获得。打开规则速查查看来源。",
        tips=[("提前报点", "在「鈴的毛毯」中选择第二项。"),
              ("第八块蛋糕", "在「每月二十七日」中选择第一项，回复 7 生命并拿到这张牌。"),
              ("七色气泡水", "随机展示三张不同的非事件无色牌。选一张加入手牌，本回合费用为 0，打出后消耗。")])


def table(rows):
    lines = ["| 编号 | 牌名 | 费用 | 类型 | 稀有度 | 基础效果 | 升级变化 | 适配 |",
             "| --- | --- | ---: | --- | --- | --- | --- | --- |"]
    for card in rows:
        fields = [card[k] for k in ("id", "name", "cost", "type", "rarity", "text", "upgrade")]
        lines.append("| " + " | ".join(fields + ["＋".join(card["tags"])]) + " |")
    return "\n".join(lines)


def stats(rows):
    by = Counter((c["rarity"], c["type"]) for c in rows)
    nums = ["| 常规奖励 | 攻击 | 技能 | 能力 | 合计 |", "| --- | ---: | ---: | ---: | ---: |"]
    for r in ["普通", "罕见", "稀有", "总计"]:
        values = [by[r,t] if r != "总计" else sum(c["type"] == t for c in rows) for t in TYPES]
        nums.append("| " + r + " | " + " | ".join(str(n) for n in values + [sum(values)]) + " |")
    pairs = Counter("＋".join(c["tags"]) for c in rows if len(c["tags"]) > 1)
    mix = "，".join(f"{pair} {n} 张" for pair,n in pairs.items())
    return "\n".join(nums) + f"\n\n常规池有 **{sum(pairs.values())} 张跨流派牌**。{mix}。每张牌只归入一个组合，流派标签只作抓牌参考。"


def write_doc(key, cards):
    name, _, _, relic, description, tooth = heroes[key]
    title = f"# {name}的完整卡池"
    preamble = (DATA / f"{key}.md").read_text(encoding="utf8").strip()
    if preamble.startswith("# "):
        title, _, preamble = preamble.partition("\n")
    preamble, _, after = preamble.partition('<!-- after-list -->')
    heading = "## 初始遗物 · " + relic
    assert preamble.count(heading) == 1
    preamble = preamble.replace(heading, heading + "\n\n> " + description)
    names = {c["id"]: c["name"] for c in cards}
    counts = Counter(c["pool"] for c in cards)
    main_count = len(cards) - counts["衍生"]
    sections = [
        title, f"[返回茶会简案](小菜茶会.md) · [打开七人图鉴]({OUTPUT}#{key}) · [卡牌附录](卡牌附录.md)",
        preamble.strip(), "## 牌池规模",
        f"共 **{main_count} 种牌**，含 {counts['基础']} 种基础牌、{counts['常规']} 种常规奖励、"
        f"{counts['先古']} 种先古专属牌和 {counts['多人']} 种多人专属牌。打击和防御各只算一种。升级栏只列变化，未提及的效果保留。",
        stats([c for c in cards if c["pool"] == "常规"]),
    ]
    for prefix in "BCURAMT":
        group = [c for c in cards if c["id"].startswith(prefix)]
        if not group:
            continue
        title = {"A": "先古专属", "M": "多人专属", "T": "战斗衍生"}.get(prefix, group[0]["rarity"])
        sections.append(f"## {title}牌 · {len(group)} 种")
        if key == "Nano" and prefix in "BCUR":
            sections.append({
                "B": "四种牌组成十张起始牌组。",
                "C": "缺伤害选《低音重锤》或《空拍》，缺格挡选《护住发梢》或《替补上场》。三条路线都能从普通牌起步。",
                "U": "这一档有 9 张能力牌。若拿到《临时替补》，就适合同时选离场触发和合奏奖励。",
                "R": "能稳定养大一只蝠时，《Nano Punch》可以反复打单体，《断弦》则能一次清掉一群敌人。",
            }[prefix])
        if prefix in "CUR":
            for t in TYPES:
                subset = [c for c in group if c["type"] == t]
                if subset:
                    sections.extend([f"### {title}{t} · {len(subset)} 种", table(subset)])
            continue
        if prefix == "A":
            sections.append(f"按模组设计，[古老牙齿](https://sts2.huijiwiki.com/wiki/古老牙齿)把《{names[tooth]}》替换为《{names['A01']}》。[尘封魔典](https://sts2.gg/zh/relics/dusty-tome)提供《{names['A02']}》。这两张牌不进入常规奖励。")
        if prefix == "M":
            sections.append("仅在多人对局中追加。队友指另一名存活的玩家。多人专属牌尚未完成跨设备联机验证。")
        if prefix == "T":
            sections.append(f"只在战斗中生成，不进入奖励和永久牌库，另列在 {main_count} 种牌之外。")
        sections.append(table(group))
    if after.strip():
        sections.append(after.strip())
    (ROOT / f"{name}卡池.md").write_text("\n\n".join(sections)+"\n", encoding="utf8")


def nano_index(cards):
    """Keep the original printable, JS-optional Nano table current too."""
    rows = []
    for n, card in enumerate(cards):
        row = {field:escape(val) for field,val in card.items() if isinstance(val,str)}
        row.update(tags=escape(" ".join(card["tags"])),
                   labels=escape(" · ".join(card["tags"])), stripe="stripe" if n%2 else "")
        rows.append(('<tr class="{stripe}" data-id="{id}" data-cost="{cost}" data-type="{type}" '
                     'data-rarity="{rarity}" data-pool="{pool}" data-tags="{tags}">'
                     '<th scope="row" class="name"><small>{id}</small>{name}</th>'
                     '<td class="type">{cost} 费 {type}</td><td class="rarity">{rarity}</td>'
                     '<td class="text">{text}</td><td class="upgrade">{upgrade}</td>'
                     '<td class="tags">{labels}</td><td class="source">{pool}</td></tr>').format(**row))
    rules = "\n".join(f"<dt>{escape(k)}</dt><dd>{escape(v)}</dd>" for k,v in TIPS["Nano"])
    template = (HERE/"nano.html").read_text(encoding="utf8")
    html = template.replace("%%rows%%","\n".join(rows)).replace("%%tips%%", rules)
    (ROOT/"椎名菜羽卡池.html").write_text(html.replace("%%starter%%",escape(heroes["Nano"][4])), encoding="utf8")


def write_appendix(data):
    """The sample tables and item effects must change alongside gameplay."""
    items=(ROOT/"src/Items.cs").read_text(encoding="utf8")
    def sample(match):
        hero,*ids=match[1].split()
        by_id={row["id"]:row for row in data[hero]["cards"]}
        assert Counter(card[0] for card in ids)==Counter(B=2,C=6,U=3,R=3)
        assert len(set(ids))==14
        return table([by_id[uid] for uid in ids])
    def gear(match):
        labels=[]
        for kind,title in (("Keepsake","罕见遗物"),("Drink","药水")):
            pattern=r'Tea'+kind+r'\(HeroCatalog\.'+match[1]+r',\s*"([^"]+)",\s*"([^"]+)"'
            name,effect=re.search(pattern,items).groups()
            labels.append(f"- **{title} · {name}**　{effect}")
        return "\n".join(labels)
    # The template sits one directory below the published Markdown.
    source=(DATA/"appendix.md").read_text(encoding="utf8").replace("](../","](")
    source,n=re.subn(r"<!-- cards (.+?) -->",sample,source)
    source,m=re.subn(r"<!-- items (\w+) -->",gear,source)
    assert m==n==len(data)
    (ROOT/"卡牌附录.md").write_text(source,encoding="utf8")


def main():
    badges = json.loads((HERE / "badges.json").read_text(encoding="utf8"))
    data = {}
    for index, (key, (name, hp, color, relic, summary, tooth)) in enumerate(heroes.items(), 1):
        cards = catalog(key)
        write_doc(key, cards)
        if key == "Nano":
            nano_index(cards)
        accent, badge = badges[key]
        tips = TIPS[key] + [("先古牌", f"古老牙齿替换《{next(c['name'] for c in cards if c['id']==tooth)}》，获得 A01。尘封魔典提供 A02。")]
        data[key] = dict(name=name, number=f"{index:02}", hp=hp, color="#"+color, relic=relic, summary=summary,
                         accent=accent, badge=badge, tips=tips, cards=cards, schools=SCHOOLS[key])
        print(f"{name} · {len(cards)} 条 · {sum(c['pool']=='常规' for c in cards)} 种常规奖励")
    write_appendix(data)
    data["Colorless"] = shared_pool()
    template = (HERE / "reader.html").read_text(encoding="utf8")
    raw = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")
    (ROOT / OUTPUT).write_text(template.replace("%%data%%", raw), encoding="utf8")


if __name__ == "__main__":
    main()
