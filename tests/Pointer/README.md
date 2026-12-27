# 鼠标能不能点到

在本机 Linux、Steam 版 v0.115.0、BaseLib 3.4.10 和隔离的 Xvfb 窗口中测试。窗口为 1280 × 720，游戏界面使用 1920 × 1080 的逻辑坐标。测试程序把鼠标移动和按下、松开交给 Godot 的窗口处理，检查鼠标实际悬停的节点，再检查操作结果。不会控制日常使用的桌面。

v0.2.4 复测共 45 次左键点击。选角 7 次，升级后的星熊 4 次，古守变身与请柬 6 次，七个普通开局各 4 次。七场普通开局均打到战斗胜利。共检查 28 张截图，包含第四幕 6 张，选取其中 19 张编入[实机图集](../../output/preview/index.html)。

### 为什么修选角页

用软件渲染 v0.2.3，点完紫桃后，下一名角色滑出屏幕。多次用滚轮找回按钮时，坐标在屏幕两侧越跳越远。低帧率放大了横向选角栏的插值步长。v0.2.4 只在角色选择页限制这个控件每帧计算滚动时所用的时间，最长按 1/15 秒算。其他菜单和战斗不变，BaseLib 文件也不变。

[对战记录复核](复核.md)另用之前的 3,528 个开局对照这次菜单修复。两组的战斗数值相同，分别检查自由选牌和限定选牌。

### 操作范围

| 场景 | 要核对的行为 |
|---|---|
| 选角 | 用鼠标依次点七个头像，检查背景、角色、两行遗物说明。悬停乙女音的遗物，检查[完整规则](../../output/preview/选角.png)。切回本体角色并确认提示恢复。 |
| 星熊uru | 升级初始遗物后点击[参加茶会](../../output/preview/邀请.png)，先选暂不决定。确认仍是三幕，并且邀请按钮还能点。再次点击并确认，检查新增第四幕、原有第三幕首领与存档。检查 [MKK 队列](../../output/preview/MKK.png)。 |
| 古守血遊 | 再走一遍暂缓和确认邀请。依次检查[古守](../../output/preview/古守.png) → [小森](../../output/preview/小森.png) → [企鹅](../../output/preview/企鹅.png)的按钮、图像和状态栏，确认下一回合恢复古守。 |
| 七人初始套牌 | 每位角色先暂缓再接受邀请。检查本局的存档恢复、专属机制显示和第一场战斗结算。 |
| 第四幕 | 另用游戏地图命令按顺序进入休息处、商店、[双精英](../../output/preview/双精英.png)和[帕里](../../output/preview/帕里.png)。检查[太阳神阶段](../../output/preview/太阳神帕里.png)出现画稿，打赢后到达胜利房间。 |

这些场景分别从游戏选角或战斗测试入口开始。古守的变身值用指定手牌准备，出牌和结束回合仍调用游戏命令。第四幕用测试伤害控制首领进度，未统计鼠标点击。存档往返只检查同一进程内的序列化，另一次完整退出再继续见[引擎检查](../Engine/0.2.4.md)。操作检查不作为爬塔胜局。

### 照着图里的手牌打一次

图集的七个起手都来自相同的测试种子。牌从左到右依次是三张《打击》、一张角色专属基础牌和一张《防御》。单独复测时，用[指定出牌顺序](Openings.cs)把这手牌交给游戏引擎。对面是没有格挡的测试目标，记录敌人行动前的伤害和格挡。星熊的结算包含交回合后的宠物行动。这七个示例都花 3 能量，和原有 24 个连招分开检查。

| 角色 | 先试的操作 | 伤害 | 格挡 | 结算后的状态 |
|---|---|---:|---:|---|
| [椎名菜羽](../../output/preview/index.html#Nano) | 《听我指挥》接《防御》再打击 | 20 | 5 | 前后蝠各 4 血 |
| [古守血遊](../../output/preview/index.html#Komori) | 切小森，打击两次，拉上兜帽 | 20 | 8 | 切换两次，变身值 1 |
| [鈴宮鈴](../../output/preview/index.html#Rin) | 先用《天使落地》，打击两次 | 12 | 8 | 光环余 6 |
| [紫桃爱音](../../output/preview/index.html#Aine) | 右防御，右两面煎，左打击 | 23 | 8 | 冷 1、热 2，有温差 |
| [乙女音](../../output/preview/index.html#Oto) | 打《第一桶金》和《龙爪》，打击两次 | 15 | 7 | 亮 2 鳞，龙爪加 2，预计利息 6 |
| [星熊uru](../../output/preview/index.html#Uru) | 指定目标、打击、防御，交回合 | 15 | 5 | 攻击型 1 只 |
| [夢乃栞](../../output/preview/index.html#Shiori) | 枕头重击、打击、防御 | 14 | 5 | 保留 3 层困意 |

### 如何复测

先准备好发行包、游戏和依赖。下列命令均从项目根目录运行，可替换 Xvfb 路径。[准备脚本](stage.py)只在新目录里构建带有[鼠标输入](Mouse.cs)的测试组件。也可传 `--installed` 并指定本机的 TeaParty 目录，会先核对本地 DLL、清单和发行包是否一致。

```sh
temp=$(mktemp -d)
python3 tests/Pointer/stage.py "$temp/game" --openings
python3 tests/Engine/run.py --project "$temp/game" --mode examples --no-build --raw --logs "$temp/hands"
python3 tests/Engine/run.py --project "$temp/game" --mode select --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/menu"
python3 tests/Engine/run.py --project "$temp/game" --mode upgraded Uru --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/uru"
python3 tests/Engine/run.py --project "$temp/game" --mode forms --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/forms"
python3 tests/Engine/run.py --project "$temp/game" --mode normal --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/normal"
python3 tests/Engine/run.py --project "$temp/game" --mode gate --no-build --raw --xvfb /usr/bin/Xvfb --timeout 520 --logs "$temp/gate"
python3 tests/Pointer/report.py "$temp/menu" "$temp/uru" "$temp/forms" --normal "$temp/normal" --gate "$temp/gate" --hands "$temp/hands"
```

另有本地留档的 v0.2.3 和 v0.2.4 安装包时，可将它们放进 `output`，运行 `python3 tests/Pointer/compare.py` 比对历史版本。公开仓库保留了[复核结果](复核.md)。
