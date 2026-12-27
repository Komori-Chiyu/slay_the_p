# v0.2.6 立绘复测

[复测摘要](实测.txt)　·　[七人实机图册](../../output/portraits/index.html)　·　[立绘说明](../../assets/portraits/README.md)　·　[原图和改绘](../../assets/portraits/制作记录.md)

本轮检查七人的常服和三张换装。对照[旧版图册](../../output/portraits-0.2.5/index.html)，以椎名菜羽为参考，逐张查看人物是否侧身朝右、头像是否完整、脚底和血条有无重叠。朝向与画风需要看截图判断。

复测使用 Linux Steam v0.115.0、BaseLib v3.4.10，简体中文单人模式，在独立的游戏目录和存档中运行。截图使用 1280 × 720 的游戏窗口。普通战指定第一幕敌人，换装测试会设置金币或发放一张牌。

| 场景 | 验证内容 |
|---|---|
| 七人选角 | 七个按钮和各自的头像、全身图、脚下光圈及遗物说明。选角后检查位置与鼠标可穿透性，切回本体角色后确认说明恢复。 |
| 七人普通战 | 逐人从起始牌组打到胜利，检查人物资源、脚底位置、血条上方的点选区域、战斗提示、出牌和奖励。检查程序要求加载人物图，回退旧图时会报错。 |
| 古守血遊 | 古守 → 小森 → 企鹅 → 古守。通过按钮切小森，发放一张充能牌后变企鹅。下次玩家回合开始核对恢复的纹理与颜色。 |
| 乙女音开战 239 金 | 常服，亮五鳞。战中把余额设为 240 金，打出《强盗头套》选择不加购。进入下一回合仍为常服。 |
| 乙女音开战 240 金 | 劫匪头套，亮满六鳞。打出《强盗头套》实际加购 4 金，余额降至 236 金，下一回合仍戴头套。 |
| 安装包 | 当前脚本检查 DLL 中的七张常服和四张换装（含 v0.3.1 新增的莽宫莽形态）与[立绘目录](../../assets/portraits/README.md)中的透明 PNG 对应。ZIP 只含 TeaParty.dll 和 TeaParty.json。 |

亮鳞、牵丝蝠和 MKK 是独立机制标记。选人头像与顶栏头像始终使用常服。换装只改变场内立绘，不改变英雄、手牌、费用或战斗数值。此处只记录外观和短战斗检查。完整三幕与帕里调平数据见 [v0.2.4 的记录](../Campaign/实测.md)。

## 复跑和截图

使用 .NET 9、Python 3.10 以上和 Xvfb。在项目根目录用 Bash 运行。脚本会关闭游戏内的 Steam 连接，启动独立虚拟显示器。替换示例中的 Xvfb 路径即可使用其他安装位置。内存吃紧时逐局运行。

```bash
python3 scripts/package.py
dotnet build tests/Engine/TeaProbe.csproj -c Release
work=$(mktemp -d)
for mode in select normal forms mask unmasked
do
    python3 tests/Engine/run.py --mode "$mode" --no-build --raw \
        --xvfb /usr/bin/Xvfb --timeout 480 --require-portraits --logs "$work/$mode" || break
done
logs=(--select "$work/select" --battle "$work/normal" --forms "$work/forms"
      --mask "$work/mask" --unmasked "$work/unmasked")
python3 scripts/portrait_gallery.py "${logs[@]}"
python3 tests/Portraits/check.py "${logs[@]}"
python3 tests/Docs/check.py --current-only
```

[检查脚本](check.py)会把图册中的每张图与游戏输出逐字节比对，读取各次运行的原始日志核实角色和形态。只在游戏内测试用的 TeaProbe 不进入安装包。

## 外置图片与旧版复验

[校准图脚本](fixtures.sh)使用 ImageMagick 在空的临时目录里制作非对称留白、极宽和极窄的几何形状。可选地将其传给测试进程，检查外置图优先级、透明裁边和场景分图。请勿把校准图放进发行目录。

```bash
scratch=$(mktemp -d)
bash tests/Portraits/fixtures.sh "$scratch/inputs"
python3 tests/Engine/run.py --portraits "$scratch/inputs" --mode select --raw --logs "$scratch/menu"
python3 tests/Engine/run.py --portraits "$scratch/inputs" --mode normal Oto --raw --logs "$scratch/oto"
python3 scripts/baseline.py "$scratch/previous" --version 0.2.4 --verify
python3 scripts/baseline.py "$scratch/initial" --version 0.2.0 --verify
```

乙女音的选角和战斗纹理来源应分别为 Oto.select 和 Oto.battle。逆补丁只还原代码。还原后应与两个归档版本各自的 TeaParty、TeaProbe 散列一致。
