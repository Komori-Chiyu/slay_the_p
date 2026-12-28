# 鼠标能不能点到

在本机 Linux、Steam 版 v0.115.0、BaseLib 3.4.10 和隔离的 Xvfb 窗口中测试。窗口为 1280 × 720，游戏界面使用 1920 × 1080 的逻辑坐标。测试程序把鼠标移动和按下、松开交给 Godot 的窗口处理，检查鼠标实际悬停的节点，再检查操作结果。不会控制日常使用的桌面。

v0.3.0 的鼠标检查覆盖选角、原生手牌选择和建筑师事件。战斗中没有路线按钮。旧版 v0.2.4 的 45 次点击和 28 张截图记录见[历史图集](../../output/preview/index.html)，其中的请柬操作只适用于旧版。

### 为什么修选角页

用软件渲染 v0.2.3，点完紫桃后，下一名角色滑出屏幕。多次用滚轮找回按钮时，坐标在屏幕两侧越跳越远。低帧率放大了横向选角栏的插值步长。v0.2.4 只在角色选择页限制这个控件每帧计算滚动时所用的时间，最长按 1/15 秒算。其他菜单和战斗不变，BaseLib 文件也不变。

[对战记录复核](复核.md)另用之前的 3,528 个开局对照这次菜单修复。两组的战斗数值相同，分别检查自由选牌和限定选牌。

### 操作范围

| 场景 | 要核对的行为 |
|---|---|
| 选角 | 用鼠标依次点七个头像，检查背景、角色、两行遗物说明。悬停乙女音的遗物，检查[完整规则](../../output/preview/选角.png)。切回本体角色并确认提示恢复。 |
| 储肉 | 第一次在[手牌选择](../../output/v0.3.0/选手牌.png)中空选确认。第二次点击第二张同名《打击》，确认后选[肉肉掩护](../../output/v0.3.0/指挥.png)。检查消耗的是选中的那张，另一张仍在手中。 |
| 建筑师 | 在[建筑师房间](../../output/v0.3.0/建筑师.png)点击「参加茶会」，检查第四幕存档、原有首领顺序和最终结局。进阶 10 需先击败两位首领。另开一局点击「结束旅程」，检查按三幕结局结束。 |
| 星熊uru | 检查升级初始遗物、MKK 队列、三幕存档和战斗结算。 |
| 古守血遊 | 打出《翻面》和《企鹅登场》，检查[古守](../../output/v0.3.0/古守.png)、[小森](../../output/v0.3.0/小森.png)、[企鹅](../../output/v0.3.0/企鹅.png)的伤害预览、状态和立绘，确认下回合恢复古守。 |
| 七人初始套牌 | 检查本局的三幕存档恢复、专属机制显示和第一场战斗结算。 |
| 第四幕 | 另用游戏地图命令按顺序进入休息处、商店、[双精英](../../output/preview/双精英.png)和[帕里](../../output/preview/帕里.png)。检查[太阳神阶段](../../output/preview/太阳神帕里.png)出现画稿，打赢后到达胜利房间。 |

选角、储肉和建筑师选项通过窗口派发鼠标事件。出牌、结束回合和地图移动使用游戏命令。为快速到达建筑师房间，测试会在首领战开始后调用击杀命令。存档往返检查同一进程内的序列化。这些操作不计入爬塔胜局。

### 七人起手复测

固定种子发三张《打击》、一张角色专属基础牌和一张《防御》。菜羽另得《交换位置》，古守另得《翻面》。单独复测时，用[指定出牌顺序](Openings.cs)把这手牌交给游戏引擎。对面是没有格挡的测试目标，记录敌人行动前的预期伤害和格挡。星熊的结算包含交回合后的宠物行动。这七个示例都花 3 能量，和常规连招分开检查。

| 角色 | 先试的操作 | 伤害 | 格挡 | 结算后的状态 |
|---|---|---:|---:|---|
| [椎名菜羽](../../output/preview/index.html#Nano) | 《听我指挥》接《防御》再打击 | 20 | 5 | 前后蝠各 4 血 |
| [古守血遊](../../output/v0.3.0/古守.png) | 打《翻面》切小森，打击一次，拉上兜帽 | 9 | 9 | 变身两次，cup值 2 |
| [鈴宮鈴](../../output/preview/index.html#Rin) | 先用《天使落地》，打击两次 | 12 | 8 | 红酒余 6 |
| [紫桃爱音](../../output/preview/index.html#Aine) | 右防御，右两面煎，左打击 | 19 | 5 | 冷 0、热 1，无温差 |
| [乙女音](../../output/preview/index.html#Oto) | 打《第一桶金》和《龙爪》，打击两次 | 15 | 7 | 亮 2 鳞，龙爪加 2，预计利息 6 |
| [星熊uru](../../output/preview/index.html#Uru) | 接力出击、打击、防御，交回合 | 20 | 5 | 激发 1 次，队伍为空 |
| [夢乃栞](../../output/preview/index.html#Shiori) | 枕头重击、打击、防御 | 26 | 5 | 清空 6 层困意，剩 1 能量 |

### 如何复测

先准备好发行包、游戏和依赖。下列命令均从项目根目录运行，可替换 Xvfb 路径。[准备脚本](stage.py)只在新目录里构建带有[鼠标输入](Mouse.cs)的测试组件。也可传 `--installed` 并指定本机的 TeaParty 目录，会先核对本地 DLL、清单和发行包是否一致。

```sh
temp=$(mktemp -d)
python3 tests/Pointer/stage.py "$temp/game" --openings
python3 tests/Engine/run.py --project "$temp/game" --mode examples --no-build --raw --logs "$temp/hands"
python3 tests/Engine/run.py --project "$temp/game" --mode select --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/menu"
for mode in native architect architect10 ending; do
    python3 tests/Engine/run.py --project "$temp/game" --mode "$mode" --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/$mode"
done
python3 tests/Engine/run.py --project "$temp/game" --mode upgraded Uru --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/uru"
python3 tests/Engine/run.py --project "$temp/game" --mode forms --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/forms"
python3 tests/Engine/run.py --project "$temp/game" --mode normal --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/normal"
python3 tests/Engine/run.py --project "$temp/game" --mode gate --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/gate"
python3 tests/Pointer/report.py "$temp/menu" "$temp/uru" "$temp/forms" --native "$temp/native" --architect "$temp/architect" --architect10 "$temp/architect10" --ending "$temp/ending" --normal "$temp/normal" --gate "$temp/gate" --hands "$temp/hands"
```

只核对选角时，运行准备脚本和 `--mode select`，再运行 `python3 tests/Pointer/report.py "$temp/menu"`。其余日志按需加入。另有本地留档的 v0.2.3 和 v0.2.4 安装包时，可将它们放进 `output`，运行 `python3 tests/Pointer/compare.py` 比对历史版本。公开仓库保留了[复核结果](复核.md)。
