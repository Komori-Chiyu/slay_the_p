"""Derive final in-game card descriptions from the same rows as the reader.

Only the printed effects are returned. Cost and keyword changes are also applied
by TeaCard.OnUpgrade. Ambiguous or unfamiliar changes stop the build with a card
ID, rather than replacing unrelated numbers or leaving patch notes on a card.
"""
import re

_NUMBER = re.compile(r"[0-9]+")
_COST = re.compile(r"费用 ([0-9]+) → ([0-9]+)。")
_DELTA = re.compile(r"([^0-9]+?)\s*([0-9]+) → ([0-9]+)(?: [层次只])?。")
_TWO_DELTAS = re.compile(r"[^0-9]+([0-9]+) → ([0-9]+)[，、][^0-9]*([0-9]+) → ([0-9]+)。")

# A repeated number may be the price, condition or limit in one place and damage
# in another. Match the affected phrase, and require exactly the expected hits.
# Each pattern captures just the amount. No unconditional global replacements.
_FIELDS = {
    "伤害": r"造成 ([0-9]+) 伤害",
    "自身伤害": r"造成 ([0-9]+) 伤害",
    "基础伤害": r"造成 ([0-9]+) 伤害",
    "首段伤害": r"造成 ([0-9]+) 伤害",
    "每段伤害": r"([0-9]+) 伤害",
    "每次伤害": r"([0-9]+) 伤害",
    "格挡": r"([0-9]+) 格挡",
    "基础格挡": r"获得 ([0-9]+) 格挡",
    "两次格挡各": r"([0-9]+) 格挡",
    "双方格挡": r"([0-9]+) 格挡",
    "抽牌": r"抽 ([0-9]+) 张",
    "额外抽牌": r"(?:再|额外)抽 ([0-9]+) 张",
    "虚弱": r"([0-9]+) 层虚弱",
    "力量": r"([0-9]+) 力量",
    "临时力量": r"([0-9]+) 临时力量",
    "牵丝": r"牵丝 ([0-9]+)",
    "每次蝠击": r"蝠击 ([0-9]+)",
    "所需交替": r"交替至少 ([0-9]+) 次",
    "变身值": r"([0-9]+) 点变身值",
    "次数": r"前 ([0-9]+) 次",
}

# Rows where a single change applies to several separately printed hits.
_MULTI_HIT = {"NanoU05": 2, "AineR14": 2, "RinU07": 2, "RinR06": 3, "RinM01": 2}

# Non-numeric effects, Chinese numerals and exceptional wording. Check both the
# upgrade instruction and the original phrase before replacing it. A change in
# the data outside the affected phrase (e.g. base damage) remains intact.
_PATCHES = {
    "NanoT01": ("额外抽 1 张。", "虚无。", "抽 1 张。虚无。"),
    "AineT01": ("额外抽 1 张。", "虚无。", "抽 1 张。虚无。"),
    "KomoriT04": ("掩护张数 1 → 2。", "1 张《肉肉掩护》", "2 张《肉肉掩护》"),
    "NanoU16": ("每失去 1 生命改得 2 格挡。", "获得等同于实际失去生命的格挡", "每实际失去 1 生命，获得 2 格挡"),
    "NanoU22": ("可保留的牌数 1 → 2。", "保留一张其他手牌", "保留至多 2 张其他手牌"),
    "NanoR03": ("两次蝠击各加 3。", "按后蝠生命蝠击一次，换位，再按新的后蝠生命蝠击一次。",
                "按后蝠生命加 3 蝠击一次，换位，再按新后蝠生命加 3 蝠击一次。"),
    "NanoR11": ("另抽 1 张。", "消耗。", "抽 1 张。消耗。"),
    "NanoR12": ("执行次数 X → X＋1。", "执行 X 次", "执行 X＋1 次"),
    "NanoR15": ("移除离场要求。", "本轮有蝠离场时才可用。", ""),
    "NanoR19": ("另在打出时立即给蝠击加 1，持续本场。", "每回合首次", "本场蝠击伤害加 1。每回合首次"),
    "NanoR22": ("打出时额外抽 2 张。", "每回合前两次", "打出时抽 2 张。每回合前两次"),
    "NanoM05": ("移除离场要求。", "本轮有蝠离场时才能打出。", ""),

    "KomoriU21": ("额外抽 1 张。", "消耗。", "抽 1 张。消耗。"),
    "KomoriU25": ("再抽 1 张。", "加入手牌。", "加入手牌。抽 1 张。"),
    "KomoriU30": ("额外获得 3 格挡。", "加入手牌。", "加入手牌，并获得 3 格挡。"),
    "KomoriR02": ("每张加 2 → 3，最多加 45。", "额外加 2，最多加 30", "额外加 3，最多加 45"),
    "KomoriR11": ("张数 3 → 4。", "将三张", "将 4 张"),
    "KomoriR20": ("额外抽 1 张。", "获得 1 能量和 1 力量。", "获得 1 能量和 1 力量，抽 1 张。"),

    "RinU23": ("两种格挡各加 4。", "获得 13 格挡，否则获得 6 格挡", "获得 17 格挡，否则获得 10 格挡"),
    "RinU25": ("再获得 1 能量。", "消耗。", "获得 1 能量。消耗。"),

    "AineU23": ("额外冷藏 1 张。", "可冷藏 1 张", "可冷藏至多 2 张"),
    "AineU33": ("打出时另获得 1 力量。", "每回合首次", "打出时获得 1 力量。每回合首次"),
    "AineR21": ("打出时另获得 1 敏捷。", "每回合制造", "打出时获得 1 敏捷。每回合制造"),
    "AineR24": ("改为升级版《锅铲》。", "一张《锅铲》", "一张升级版《锅铲》"),
    "AineA02": ("打出时立刻再加 1。", "每回合制造温差时，本场料理台每次奖励的格挡或伤害增加 1。",
                "本场料理台每次奖励的格挡或伤害增加 1。每回合制造温差时，再增加 1。"),

    **{"Oto" + uid: ("改为升级版《龙爪》。", "一张《龙爪》", "一张升级版《龙爪》")
       for uid in ("C15", "U18", "U31", "R21")},
    "OtoR22": ("每枚亮鳞改为造成 2 固定伤害。", "按亮鳞数对全体造成等量固定伤害", "对全体造成亮鳞数两倍的固定伤害"),

    "UruC19": ("额外获得 4 格挡。", "消耗。", "获得 4 格挡。消耗。"),
    "UruU21": ("额外行动 1 → 2 次。", "额外行动一次", "额外行动 2 次"),
    "UruU22": ("额外获得 3 格挡。", "抽 1 张。", "抽 1 张，获得 3 格挡。"),
    "UruR17": ("抽 2 张。", "消耗。", "抽 2 张。消耗。"),
    "UruM03": ("额外让该队友抽 2 张。", "队友获得 1 能量。", "队友获得 1 能量并抽 2 张。"),

    "ShioriU15": ("额外抽 1 张。同名牌的抽牌效果每回合最多触发 2 次。", "获得 2 层困意。",
                  "获得 2 层困意，抽 1 张。同名牌的抽牌效果每回合最多触发 2 次。"),
    "ShioriU24": ("该牌本回合免费。", "拿回手中。", "拿回手中。该牌本回合免费。"),
    "ShioriR05": ("每次伤害 10 → 13。", "造成 10 伤害。若目标已入眠，再打 10", "造成 13 伤害。若目标已入眠，再打 13"),
    "ShioriR10": ("额外抽 2 张。", "消耗。", "抽 2 张。消耗。"),
    "ShioriA02": ("加入的两张牌均升级。", "一张《晚安》和一张《枕头重击》", "一张升级版《晚安》和一张升级版《枕头重击》"),
}


def _numeric(card, text, label, old, new):
    hits = [m for m in _NUMBER.finditer(text) if m[0] == old]
    expected = _MULTI_HIT.get(card, 1)
    if len(hits) == 1 and expected == 1:
        return text[:hits[0].start()] + new + text[hits[0].end():]
    if label in _FIELDS:
        spans = [m.span(1) for m in re.finditer(_FIELDS[label], text) if m[1] == old]
        if label in ("首段伤害", "基础格挡"):
            spans = spans[:1]
        if len(spans) == expected:
            for start, end in reversed(spans):
                text = text[:start] + new + text[end:]
            return text
    raise ValueError(f"{card} 无法定位 {label} {old} → {new}，请核对 {text!r}")


def upgraded_text(key, row):
    """Return the final effect of one upgraded nine-column card row."""
    uid, _, cost, _, _, text, change, _, flags = row
    card = key + uid
    if match := _COST.fullmatch(change):
        if match[1] != cost:
            raise ValueError(f"{card} 的原费用与升级说明不符")
        return text
    if card in _PATCHES:
        expected, old, new = _PATCHES[card]
        if change == expected and text.count(old) == 1:
            return text.replace(old, new, 1)
    elif change == "移除消耗。":
        if "exhaust" in flags.split(",") and text.endswith("消耗。"):
            return text.removesuffix("消耗。")
    elif match := _TWO_DELTAS.fullmatch(change):
        # Substitute both on the original tokens. In particular, 4 and 40 are
        # unrelated numbers and the first replacement must not feed the second.
        a, b, c, d = match.groups()
        values = _NUMBER.findall(text)
        if a != c and values.count(a) == values.count(c) == 1:
            changes = {a: b, c: d}
            return _NUMBER.sub(lambda m: changes.get(m[0], m[0]), text)
    elif match := _DELTA.fullmatch(change):
        return _numeric(card, text, *match.groups())
    raise ValueError(f"{card} 升级规则需要核对。效果 {text!r}，升级 {change!r}")
