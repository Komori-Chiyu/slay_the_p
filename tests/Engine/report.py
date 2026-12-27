"""Audit raw engine-test logs, then write a compact per-build report."""
import argparse
import json
import re
from pathlib import Path

from run import FLAGS, HEROES, SPECIAL, ROOT, failed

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
    exercised=[]
    examples=[]
    for folder in folders:
        summary=(folder/"summary.log").read_text(encoding="utf-8")
        versions.add(summary.split()[1])
        failures={line.split()[0]:line for line in summary.splitlines() if " TEATEST FAIL" in line}
        if "· FAIL "+str(len(failures)) not in summary: raise ValueError("不完整的报告 "+str(folder))
        for key,reason in failures.items():
            if "exit=timeout" not in reason: raise ValueError(reason)
            pending.add(key)
            retried.append(reason)
        for path in folder.glob("*.stdout.log"):
            label=path.name.split(".")[0]
            if label in failures: continue
            if not any(l.startswith(label+" ") and "TEATEST PASS" in l for l in summary.splitlines()):
                raise ValueError("报告和原始日志不符 "+label)
            pending.discard(label)
            if label in logs: raise ValueError("重复的日志 "+label)
            lines=path.read_text(encoding="utf-8",errors="replace").splitlines()
            for line in lines:
                if failed(line) or "[TeaParty] System." in line:
                    raise ValueError(f"{path} {line[:180]}")
                if line.startswith("TEACARD "):
                    exercised.append(line[8:])
                if line.startswith("TEAEXAMPLE "):
                    sample=re.match(r"TEAEXAMPLE (\w+) (\S+) attack=(\d+) other=(\d+) guard=(\d+) energy=(\d+) hp=(\d+) gold=(\d+) ",line)
                    if not sample: raise ValueError(line)
                    h,title,*values=sample.groups()
                    examples.append([names[h][0],title,*values])
            logs[label]=[line[8:] for line in lines if line.startswith("TEATEST ")]
    if pending: raise ValueError("仍需单独重试 "+str(pending))
    if len(versions)!=1: raise ValueError("请分开复核两个版本")
    version=versions.pop()
    portraits=tuple(map(int,version.lstrip("v").split("."))) >= (0,2,5)
    checks=[(mode,h) for mode in FLAGS for h in HEROES if SPECIAL.get(mode,h)==h
            and (portraits or mode not in ("mask","unmasked"))]
    if len(exercised)!=1222 or len(set(exercised))!=1222 or not all(x+'+' in exercised for x in exercised if not x.endswith('+')):
        raise ValueError("单卡结算覆盖不完整")
    result=[]
    def line_with(prefix):
        return next(x for x in lines if x.startswith(prefix))
    for mode,h in checks:
        key=f"{mode}-{h}"
        lines=logs[key]
        success=line_with("PASS ")
        required=[] if mode in ("cards","glass","examples") else ["catalog valid","illustrated cards 64","24 item icons","tips cards=540 tips=729"]
        if mode=="examples":
            required+=["PASS examples 24"]
            if len(examples)!=24 or len(set(tuple(r[:2]) for r in examples))!=24:
                raise ValueError("出牌示例不完整")
        if mode=="glass":required+=["PASS glass 49 pools 735 cards"]
        if mode=="forms": required+=["PASS forms Komori"]
        if mode=="mask": required+=["PASS mask Oto 240 -> 236"]
        if mode=="unmasked": required+=["PASS unmasked Oto 239 -> 240"]
        if mode not in ("select","cards","glass","examples"): required+=["visits 7/7"]
        if mode in ("normal","upgraded"):
            required+=["inventory + route restored","reward cards 54"]
            line_with(f"indicators {h} ")
            if mode=="upgraded": line_with("starter upgraded ")
            if ("帕里" in line_with("route ")) != (mode=="normal"): raise ValueError("首领路线 "+key)
            hp,gold,actions,turns,choices=re.findall(r'\d+',success)
            result.append((mode,names[h][0],hp,gold,actions,turns,choices))
        elif mode in ("boss","sleep","gate","a10","resume"):
            required+=["fourth map restored"]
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
            if mode=="sleep" and not any("使目标入眠" in s for s in lines): raise ValueError("催眠 "+key)
        elif mode=="cards":required+=[f"PASS cards {h} "+str({"Nano":186,"Komori":176}.get(h,172))]
        elif mode=="combo": required+=["PASS combo Oto 3+6+5+6 gold=214"]
        elif mode=="spend": required+=["PASS spend Oto 202-4+9=207 bottle=5+9"]
        elif mode=="select":
            if len([s for s in lines if "visible=True" in s and "art=(1672, 941)" in s])!=7:
                raise ValueError("选角贴图")
            if tuple(map(int,version.lstrip("v").split("."))) >= (0,2,3):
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
    out+=["","每局从满血、99 金开始，统计时还没领房间奖励。选择次数只计牌面弹窗。14 局都校验了牌组、遗物及首领选择的序列化往返，合计检查 756 张随机奖励候选。","",
          "## 单卡结算与第四幕","",
          "604 张单人角色牌和 7 张无色牌分别测试了原版与升级版。1,222 场独立测试中，游戏战斗记录都确认出牌结算完成。用测试命令配发手牌、能量和目标，核对下一轮和胜利流程。另有 35 张联机牌只做离线检查。","",
          "通过实际地图进入营火、商店、双精英及首领，并到达结局。进阶 10 保留第三幕双首领。紫桃爱音另测强制退出游戏后再启动，从主菜单继续，复核生命、金币、牌组和遗物。夢乃栞同时催眠画稿与帕里后，成功中断完稿并正常抽牌。","",
          "普通难度、进阶 10 和退出续局三次都在第三幕取得皮草大衣，并把两个标记安排在与第四幕作战点相同的坐标。原幕可读到标记，第四幕看不到。裁纸刀与调色盘开战时分别有 185 和 165 生命，帕里有 700 生命。","",
          "## 选角、首领与连招","",
          "选角的 7 个角色都可点击，徽章和茶室背景均已加载。七种角色分别测试了太阳神帕里的起稿、完稿和击败流程。夢乃栞另测转阶段催眠，醒来后仍为起稿。首领战用测试伤害控制进度。","",
          "乙女音的物理连招实测 3＋6＋5＋6，消耗 1 能量，胜利时余额从 202 增至 214。另一局先验证龙宫预售的即时选项，再设为 202 金，取得带购物记录的心形呆毛、喝瓶装龙宫，两张龙爪依次打 5、9。加购 4 金，亮鳞保留 5，胜利后为 207 金。",""]
    if tuple(map(int,version.lstrip("v").split("."))) >= (0,2,3):
        out+=["选角时七人的初始遗物各用两行显示要点，悬停可看完整规则。切回本体角色后已核对说明与提示恢复。",""]
    if portraits:
        out+=["乙女音开战带 239 金时保持常服，240 金时戴上头套。改变余额并进入下一回合，仍保持开战时的形象。",""]
    out+=["## 牌面和界面","",
          "已加载 64 张卡牌插画和 24 个物品图标。540 张牌有机制提示，共 729 条。另检查七人战斗状态、古守三种形态切换和 49 种海玻璃组合，后者共生成 735 张牌。","",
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
