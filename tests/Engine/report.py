"""Audit raw engine-test logs, then write a compact per-build report."""
import argparse
import json
import re
from pathlib import Path

from run import FLAGS, HEROES, SPECIAL, ROOT, failed

ARCHITECT = {"architect": (4, 0), "architect10": (4, 10), "ending": (3, 0)}
NEW_MODES = {"native", "hair", *ARCHITECT}
FAMILY = {"family": "Uru Aine Shiori Rin", "family-mixed": "Ironclad Oto Oto Defect"}
FAMILY_MODES = {*FAMILY, "family-invite"}

def audit_cues(hero, lines):
    checks=[s for s in lines if s.startswith("cue ")]
    for row in checks:
        cue=re.fullmatch(r"cue .+ (gold|red|normal) actual=(\S+) gold=(\w+) red=(\w+)",row)
        if not cue: raise ValueError(row)
        expected,actual,gold,red=cue.groups()
        if (actual,gold,red)!=(expected,str(expected=="gold"),str(expected=="red")):
            raise ValueError(row)
    if not checks or f"PASS cues {hero} checks={len(checks)}" not in lines:
        raise ValueError(f"{hero} 手牌边框检查记录不完整")
    return len(checks)

def card_cases(hero, modern, wine_build=False, strength_build=False):
    # Single-player pool plus generated cards. The Nano process also checks
    # the five shared cards and both event-only rewards.
    tokens = {"Nano": 1, "Komori": 4, "Aine": 1} if modern else {"Komori": 2}
    sizes = dict(B=4, C=20, U=35, R=25, A=2, T=tokens.get(hero, 0))
    if wine_build and hero == "Rin":
        sizes.update(U=38 if strength_build else 37, R=27)
    ids = {f"TEA-{hero.upper()}_{kind}{i:02d}"
           for kind, size in sizes.items() for i in range(1, size + 1)}
    if hero == "Nano":
        ids.update("TEA-TEA_" + name for name in
                   ("DUET", "MISREAD", "SWAP_PLATES", "JOINT_SHOP", "FRIENDLY_CHAT", "EARLY_CALL", "EIGHTH_SLICE"))
    return {name + suffix for name in ids for suffix in ("", "+")}

def main():
    parser=argparse.ArgumentParser(description="复核启用 --raw 的测试日志。可合并按模式分别运行的结果。")
    parser.add_argument("logs",nargs="+",type=Path)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    folders=args.logs
    names=json.loads((ROOT/"data/heroes.json").read_text(encoding="utf-8"))
    logs={}
    versions=set()
    pending=set()
    retried=[]
    exercised={}
    examples=[]
    for folder in folders:
        summary=(folder/"summary.log").read_text(encoding="utf-8").splitlines()
        if len(summary)<3: raise ValueError("不完整的报告 "+str(folder))
        versions.add(summary[0].split()[1])
        rows=summary[1:-1]
        failures={line.split()[0]:line for line in rows if " TEATEST FAIL" in line}
        passed={line.split()[0]:line for line in rows if " TEATEST PASS" in line}
        if (len(passed)+len(failures)!=len(rows) or passed.keys() & failures.keys() or
            summary[-1]!=f"PASS {len(passed)}/{len(rows)} · FAIL {len(failures)}"):
            raise ValueError("不完整的报告 "+str(folder))
        if missing:={label for label in passed if not (folder/f"{label}.stdout.log").is_file()}:
            raise ValueError(f"{folder} 缺少原始日志 {sorted(missing)}，运行时请加 --raw")
        for key,reason in failures.items():
            if "exit=timeout" not in reason: raise ValueError(reason)
            pending.add(key)
            retried.append(reason)
        for path in folder.glob("*.stdout.log"):
            label=path.name.split(".")[0]
            if label in failures: continue
            pending.discard(label)
            if label in logs: raise ValueError("重复的日志 "+label)
            lines=path.read_text(encoding="utf-8",errors="replace").splitlines()
            passes=[s for s in lines if s.startswith("TEATEST PASS ")]
            if len(passes)!=1 or not passed.get(label,"").endswith(passes[0]):
                raise ValueError("通过标记与汇总不符 "+label)
            for line in lines:
                if failed(line) or "[TeaParty] System." in line:
                    raise ValueError(f"{path} {line[:180]}")
                if line.startswith("TEACARD "):
                    exercised.setdefault(label,[]).append(line[8:])
                if line.startswith("TEAEXAMPLE "):
                    sample=re.match(r"TEAEXAMPLE (\w+) (\S+) attack=(\d+) other=(\d+) guard=(\d+) energy=(\d+) hp=(\d+) gold=(\d+) ",line)
                    if not sample: raise ValueError(line)
                    h,title,*values=sample.groups()
                    examples.append([names[h][0],title,*values])
            logs[label]=[line[8:] for line in lines if line.startswith("TEATEST ")]
    if pending: raise ValueError("仍需单独重试 "+str(pending))
    if len(versions)!=1: raise ValueError("请分开复核两个版本")
    version=versions.pop()
    release=tuple(map(int,version.lstrip("v").split(".")))
    portraits=release >= (0,2,5)
    modern=release >= (0,3,0)
    tip_cards,tips=(547,741) if modern else (540,729)
    # The published 0.3.0 predates the counter bar and the hair probe.
    counter_build=any(s.startswith("counter ") for rows in logs.values() for s in rows)
    cue_build=any(key.startswith("cues-") for key in logs)
    edge_build="edges-Aine" in logs
    rooms_build=any(key.startswith("rooms-") for key in logs)
    mkk_build="mkk-Uru" in logs or release >= (0,3,1)
    family_build=release >= (0,3,2)
    strength_build=any("faces 655 basic and upgraded" in rows for rows in logs.values())
    wine_build=strength_build or any("faces 654 basic and upgraded" in rows for rows in logs.values())
    face_check=f"faces {655 if strength_build else 654 if wine_build else 650} basic and upgraded"
    faces_build=any(face_check in rows for rows in logs.values()) or release >= (0,3,1)
    if edge_build: tip_cards,tips=539,740
    if mkk_build: tip_cards,tips=545,774
    if faces_build: tip_cards,tips=545,873
    rush_build=any(s.startswith("Rin HP=") for s in logs.get("cues-Rin", ())) or release >= (0,3,1)
    if rush_build: tip_cards,tips=546,879
    if wine_build: tip_cards,tips=560,904
    if strength_build: tip_cards,tips=561,905
    if family_build: tip_cards,tips=561,906
    checks=[(mode,h) for mode in FLAGS for h in HEROES if SPECIAL.get(mode,h)==h
            and (mode not in FAMILY_MODES or family_build)
            and (mode!="rooms" or rooms_build or mkk_build)
            and (mode!="mkk" or mkk_build)
            and (mode!="edges" or edge_build)
            and (mode!="cues" or cue_build)
            and (mode!="hair" or counter_build)
            and (portraits or mode not in ("mask","unmasked")) and (modern or mode not in NEW_MODES)]
    labels={f"{mode}-{h}" for mode,h in checks}
    if labels!=logs.keys():
        raise ValueError(f"检查项目不符，缺少 {sorted(labels-logs.keys())}，多出 {sorted(logs.keys()-labels)}")
    if exercised.keys()!={f"cards-{h}" for h in HEROES}: raise ValueError("单卡测试进程不完整")
    total_cases=sum(map(len,exercised.values()))
    result=[]
    def line_with(prefix):
        for x in lines:
            if x.startswith(prefix): return x
        raise ValueError(f"{key} 缺少 {prefix}")
    for mode,h in checks:
        key=f"{mode}-{h}"
        lines=logs[key]
        success=line_with("PASS ")
        required=[] if mode in ("cards","glass","examples") else ["catalog valid","illustrated cards 64","24 item icons",f"tips cards={tip_cards} tips={tips}"]
        if faces_build and required: required.append(face_check)
        if mode in FAMILY:
            required+=["fourth map restored",f"family stacked {FAMILY[mode]}",
                       "family broken 40+36",f"PASS {mode} 4"]
            if (lines.count("family faces and names 4")!=2 or
                sum(s.startswith("counter TeaDraft 1 ") for s in lines)!=2):
                raise ValueError("两次全家福的头像或悬浮提示记录不完整 "+key)
        if mode=="family-invite":
            required+=["family-invite advancing through act four","family-invite Paryi defeated",
                       "PASS family-invite act 4 complete, native ending"]
        if mode=="cues":
            audit_cues(h,lines)
            if rush_build and h=="Rin":
                required+=["Rin HP=38 pose=TeaPortrait/Rin.rush", "Rin HP=40 pose=TeaPortrait/Rin.rush",
                           "Rin HP=46 pose=TeaPortrait/Rin"]
                if wine_build:
                    required+=["wine burst 8 -> 4, heals 4, damage 7 + 5x7","wine victory 52 -> 56"]
                if strength_build:
                    required.append("wine strength 6/8/11/15/13 -> 2/2/3/5/4, artifact kept")
        if mode=="mkk":
            required+=["PASS mkk Uru 3 4 6 slots 5 breeds"]
        if mode=="rooms":
            line_with(f"camp TeaCamp/{h} ")
            required+=[f"shop TeaPortrait/{h}",f"PASS rooms {h} camp shop dialogues=9 Neow"]
        if mode=="edges":
            line_with("option 移到最左 ")
            line_with("option 移到最右 ")
            required+=["PASS edges Aine left right singleton"]
        if mode=="examples":
            required+=["PASS examples 24"]
            if len(examples)!=24 or len(set(tuple(r[:2]) for r in examples))!=24:
                raise ValueError("出牌示例不完整")
        if mode=="glass":required+=["PASS glass 49 pools 735 cards"]
        if mode=="forms": required+=["PASS forms Komori"]
        if mode=="hair":
            required+=["PASS hair Nano"]
            if edge_build:
                line_with("bat bars front=2 rear=3 ")
                line_with("bat bars front=0 rear=0 ")
                line_with("option 后蝠 ")
            line_with("counter TeaBatExit 3 ")
        if modern and mode=="forms":
            for name,value in (("打击",6),("防御",5),("打击",9),("拉上兜帽",9),("防御",8),("双人冰舞",15)):
                line_with(f"preview {name} {value} ")
        if modern and mode in ("forms","mask","unmasked"):
            required+=["inventory + route restored"]
        if mode=="native": required+=["PASS native hand skip, exact copy, exhaust, choose guard"]
        if mode in ARCHITECT:
            acts,ascension=ARCHITECT[mode]
            required+=[f"PASS architect acts={acts} ascension={ascension}"]
            bosses=[line.removeprefix("architect boss ") for line in lines if line.startswith("architect boss ")]
            finale="ENCOUNTER.TEA-TEA_FINALE"
            joined=acts==4
            third=bosses[:-1] if joined else bosses
            if (len(third)!=(2 if ascension==10 else 1) or len(set(third))!=len(third)
                or finale in third or (joined and bosses[-1:]!=[finale])
                or lines.count("architect map checkpoint restored")!=int(joined)):
                raise ValueError("建筑师分支与首领顺序不符 "+key)
        if mode=="mask": required+=["PASS mask Oto 240 -> 236"]
        if mode=="unmasked": required+=["PASS unmasked Oto 239 -> 240"]
        if mode not in ("select","cards","glass","examples") and mode not in FAMILY_MODES: required+=["visits 7/7"]
        if mode in ("normal","upgraded"):
            required+=["inventory + route restored","reward cards 54"]
            line_with(f"indicators {h} ")
            if mode=="upgraded": line_with("starter upgraded ")
            if not modern and ("帕里" in line_with("route ")) != (mode=="normal"): raise ValueError("首领路线 "+key)
            stats=re.fullmatch(rf'PASS {h} hp=(\d+) gold=(\d+) actions=(\d+) turns=(\d+) choices=(\d+)',success)
            if not stats:raise ValueError("初始牌组记录不完整 "+key)
            hp,gold,actions,turns,choices=stats.groups()
            result.append((mode,names[h][0],hp,gold,actions,turns,choices))
        elif mode in ("boss","sleep","gate","a10","resume"):
            required+=["fourth map restored",f"PASS boss {h}"]
            if mode in ("gate","a10","resume"):
                required+=["visited RestSite","visited Shop","visited Elite","reached ending",
                           "fur coat scoped","gate hp 185 165","Paryi hp 700"]
            if mode=="resume":
                required+=["checkpoint ready"]
                line_with("cold resume ")
            if mode=="a10":line_with("double boss ")
            if mode=="sleep":required+=["interrupted finish without penalty"]
            if not any("太阳神帕里" in s and "next=DRAFT_MOVE" in s for s in lines): raise ValueError("转阶段 "+key)
            if not any("next=FINISH_MOVE" in s for s in lines): raise ValueError("画稿 "+key)
            if mode=="sleep" and not any("gold Shiori automatic sleep" in s or "使目标入眠" in s for s in lines): raise ValueError("催眠 "+key)
        elif mode=="cards":
            expected=card_cases(h,modern,wine_build,strength_build)
            actual=exercised[key]
            if len(actual)!=len(expected) or set(actual)!=expected:
                raise ValueError(f"{key} 单卡结算不完整，缺少 {sorted(expected-set(actual))}，多出 {sorted(set(actual)-expected)}，重复 {len(actual)-len(set(actual))}")
            required+=[f"PASS cards {h} {len(expected)}"]
        elif mode=="combo": required+=["PASS combo Oto 3+6+5+6 gold=214"]
        elif mode=="spend": required+=["PASS spend Oto 202-4+9=207 bottle=5+9"]
        elif mode=="select":
            if len([s for s in lines if "visible=True" in s and "art=(1672, 941)" in s])!=7:
                raise ValueError("选角贴图")
            required+=["PASS select 7/7"]
            if release >= (0,2,3):
                required+=["native relic restored"]
                for hero in HEROES:
                    line_with("short relic "+hero+" ")
        for item in required:
            if item not in lines: raise ValueError(f"{key} 缺少 {item}")
    out=[f"# 引擎记录 · {version}","",f"共 {len(checks)} 项通过。[条件与复测方法](README.md)","",
         "## 初始牌组实战","",
         "| 初始遗物 | 角色 | 剩余生命 | 结算金币 | 出牌次数 | 回合 | 选择次数 |",
         "| --- | --- | ---: | ---: | ---: | ---: | ---: |"]
    for mode,*row in result: out.append("| "+("升级" if mode=="upgraded" else "基础")+" | "+" | ".join(row)+" |")
    choices="选择次数包含牌面弹窗和本体选牌。" if modern else "选择次数只计牌面弹窗。"
    route="开战时未出现常驻操作按钮，路线保持三幕。" if modern else ""
    out+=["",f"每局从满血、99 金开始，统计时还没领房间奖励。{choices}{route}14 局均验证了牌组、遗物和首领路线的存档往返，合计检查 756 张随机奖励候选。","",
          "## 单卡结算","",
          f"{total_cases//2-7} 张单人角色牌、5 张通用无色牌和 2 张事件奖励牌各测试基础与升级版。{total_cases:,} 个独立场景均在战斗记录中确认出牌结算。测试命令配发手牌、能量和目标，检查下一轮及胜利流程。35 张联机牌未做联机实测。",""]
    if cue_build:
        count=sum(sum(s.startswith("cue ") for s in logs["cues-"+h]) for h in HEROES)
        out+=["## 手牌边框", "",
              f"七名角色共检查 {count} 次。逐次对比牌面条件、红黄标记和原生手牌节点的实际颜色。",""]
    if modern:
        out+=["六张衍生牌都在覆盖范围内，包括菜羽的《交换位置》、古守的《肉肉进攻》《肉肉掩护》《翻面》《企鹅登场》和爱音的《转盘》。","",
              "## 建筑师的邀请","",
              "紫桃爱音选择「结束旅程」，第三幕正常结算。古守血遊在普通难度、鈴宮鈴在进阶 10 选择「参加茶会」，进入第四幕后均从磁盘读回地图存档。击败帕里后只保留本体结局。进阶 10 在第二名首领倒下后才出现邀请。三项检查均用测试命令击杀首领。",""]
    if family_build:
        out+=["## 多人邀请与全家福","",
              "在同一进程中使用本体的多人测试模式。铁甲战士和星熊均投票后，队伍只进入一次第四幕，两人均恢复生命。用测试命令击败帕里，确认再次见到建筑师时仅有原版对话和胜利选项。此项未测试跨设备同步。","",
              "两支四人队伍各遇到两次全家福，每次只有一张 76 生命的画稿，显示四个头像与四人说明。第一次保留到完稿，茶会队的星熊受到额外三段攻击、爱音两端牌加费、栞少抽两张、鈴使帕里回复 20 生命。混编队的两名乙女音共提供 48 格挡，故障机器人独自受到两段追加攻击，铁甲战士使帕里额外获得 3 力量。第二次由两人分别造成 40 和 36 伤害，击破后两队均只触发基础完稿。",""]
    out+=["## 第四幕地图和首领","",
          "另用测试命令直接追加第四幕，沿实际地图进入营火、商店、双精英和首领房，再到达结局。紫桃爱音另测退出进程后从主菜单继续，复核生命、金币、牌组和遗物。夢乃栞同时催眠画稿与帕里后，成功中断完稿并正常抽牌。","",
          "普通难度、进阶 10 和退出续局三次都在第三幕取得皮草大衣，并把两个标记安排在与第四幕作战点相同的坐标。原幕可读到标记，第四幕看不到。裁纸刀与调色盘开战时分别有 185 和 165 生命，帕里有 700 生命。","",
          "## 选角、首领与连招","",
          "选角的 7 个角色都可点击，徽章和茶室背景均已加载。七种角色分别测试了太阳神帕里的起稿、完稿和击败流程。夢乃栞另测转阶段催眠，醒来后仍为起稿。首领战用测试伤害控制进度。","",
          "乙女音的物理连招实测 3＋6＋5＋6，消耗 1 能量，胜利时余额从 202 增至 214。另一局先验证龙宫预售的即时选项，再设为 202 金，取得带购物记录的心形呆毛、喝瓶装龙宫，两张龙爪依次打 5、9。加购 4 金，亮鳞保留 5，胜利后为 207 金。",""]
    if release >= (0,2,3):
        out+=["选角时七人的初始遗物各用两行显示要点，悬停可看完整规则。切回本体角色后已核对说明与提示恢复。",""]
    if portraits:
        out+=["乙女音开战带 239 金时保持常服，240 金时戴上头套。改变余额并进入下一回合，仍保持开战时的形象。",""]
    if modern:
        out+=["古守用《翻面》切到小森，打击预览从 6 变成 9。切回古守后，防御从 5 变成 8。打出《企鹅登场》后，《双人冰舞》两段各打 15，下一张攻击恢复正常。企鹅受到一次 9 点穿透伤害只扣 1 生命，次回合回到古守。","",
              "原生选牌界面可以跳过指挥，也能精确选择两张同名打击中的第二张。选中牌进入消耗堆，另一张留在手中，选择《肉肉掩护》后该牌加入手牌。",""]
    out+=["## 牌面和界面","",
          f"已加载 64 张卡牌插画和 24 个物品图标。{tip_cards} 张牌有机制提示，共 {tips} 条。另检查七人战斗状态、古守三种形态切换和 49 种海玻璃组合，后者共生成 735 张牌。","",
          "## 24 手出牌示例","",
          "以下指定起手测试独立于随机爬塔。第一幕开局 3 能量、未升级，数字为出牌后的游戏状态。伤害分别记在两个目标上。星熊的例子包括回合末 MKK 行动，所有示例都在敌人反击前读数。","",
          "| 角色 | 出牌示例 | 主目标伤害 | 其他目标伤害 | 格挡 | 余能量 | 生命 | 金币 |",
          "|---|---|---:|---:|---:|---:|---:|---:|"]
    out+=["| "+" | ".join(row)+" |" for row in examples]
    out+=[""]
    if retried:
        out+=["## 启动超时记录",""]
        for r in retried:
            out+=[f"- `{r.split()[0]}` 首轮超时。最后一条测试进度是 `{r.split('·')[-1].strip()}`。使用同一游戏包在独立进程重试通过。"]
        out+=[""]
    args.output.write_text("\n".join(out),encoding="utf-8")
    print(f"{version} 通过 {len(checks)} 项实机检查")
if __name__=="__main__":
    main()
