# 21 条路线的爬塔测试

这里的普通难度对照是 v0.2.0 与 v0.2.4，进阶 10 也用 v0.2.4。共 11,340 局。这些局数和胜率只属于上述两个版本。立绘版的功能检查单独记录。

[普通难度与进阶 10 结果](实测.md) · [按角色和种子查战报](../../output/茶会爬塔实测.html) · [汇总表](流派明细.csv) · [逐局数据](逐局摘要.csv) · [调整说明](调整说明.md) · [试跑手册](试跑手册.md)

[混搭对照](混搭对照.md) · [混搭数据](混搭对照.csv) · [画稿对照](画稿对照.md) · [21 个示例复跑核对](复跑核对.md)

[普通难度等到第三幕接请柬](晚接请柬.md) · [进阶 10 各接取时点的差异](进阶请柬.md) · [不接请柬的三幕结局](三幕结局.md)

从一个种子能看出一手牌怎样救场，却看不出这个流派是否经常能凑齐。这里让七位角色分别偏向三条路线，按相同种子从开局走到胜利或死亡。第一幕就失败也留在分母，牌组不会保送成型。

## 先读一个例子

想找第三幕的难点，可以先选紫桃爱音「冷藏」，在逐局记录里选「第三幕遇到永世沙漏」。对比同一场战斗的入场生命、战后生命和回合数。这里只显示实际交手的局，进阶 10 也能查到第二位首领。战斗结束后的牌组可能包含后来取得的卡。

打开交互战报，选乙女音的「物理」，点一局打到帕里的种子。先看成型和联动各发生在哪一层，再看进门的生命、最后的牌组和帕里每回合的行动。切换调平前后可以对照同一局。若旧版死在第三幕，旧版会停在那一层。两次走法不必相同。切换到进阶 10 时使用另一批种子。

点带下划线的茶会牌名可看对应版本的费用、效果和升级。调过的牌会同时显示另一版的牌面，当前所选版本排在上面。展开路线介绍下方以遗物名开头的改动列表，或查[改动明细](改动明细.csv)。点「第三幕起输在哪里」下的地点可筛出对应的败局，点「查看通关示例」可回到该路线选出的胜局。选择规则和每条路线的同种子链接见[试跑手册](试跑手册.md)。

## 记录了什么

| 项目 | 计法 |
|---|---|
| 通过一幕 | 击败该幕全部首领且存活。进阶 10 的第三幕有两个首领。 |
| 牌组成型 | 同一时刻持有至少 4 张带本流派标签的常规牌，至少 3 种，其中必须同时有启动牌和收益牌。基础、先古、多人及肉肉衍生牌都不占这 4 张。 |
| 首次成型 | 每个房间结算后检查一次。之后删掉关键牌也保留首次楼层，另记结束时是否仍成型。 |
| 同场配合 | 同一场战斗实际打出过启动牌和收益牌。它们可以分属不同回合。 |
| 联动 | 带成型牌组进入战斗，同场打出上面两类牌，并在真实操作前观察到该流派的机制。三战联动指至少三场满足条件。 |
| 见到帕里 | 过完休息处、商店和双精英，活着进入第四幕首领战。只有这些局用于计算见面胜率。 |
| 第四幕营火 | 生命按第三幕结束、换幕后、离开营火三个时间点记录。逐局表中 SMITH 为升级，HEAL 为休息。 |
| 最后的商店 | 进店时先结算遗物和事件。例如「龙宫预售」返还 90 金后才统计可用余额。另记离店余额。 |
| 进门生命 | 进入本场战斗之前的生命。双精英净失血为战前生命减去结算后的生命，可能因战后回复为负数。 |
| 领奖后生命 | 双精英结算后再领取奖励。若拿到草莓等遗物，进帕里房间时的生命可能高于双精英战后记录。 |
| 通关 | 太阳神帕里或过半前的帕里生命归零，玩家存活。跳过转阶段直接击杀也算。全程胜率以所有出发局为分母。 |

[流派表](routes.txt)按角色代号和路线列出两类牌的编号，最后一列是优先拿取的牌。战报可直接查看牌名。每项机制在 [CampaignSignals.cs](../Engine/CampaignSignals.cs) 中独立判定。例如菜羽合奏流要求双蝠都在时完成攻击和技能的交替。乙女音零费物理要求一回合打出至少两张零费攻击。栞的持续流要求结束回合时仍有至少 8 层困意，且这回合没清空过。

这些观察不能单独证明胜因。比如拿到了关键牌也可能始终没抽到。观察频率也有限，出手后立刻杀掉最后一名敌人，可能没有下一次输入可供采样。楼层与回合数报告中位数，未达成的局不参加该项中位数计算。小样本的胜率波动大。不同路线共用种子，整组数字适合比较两个版本的变化，不能把 21 条路线当作彼此独立的随机样本。

### 为什么另看前五次奖励

为了分开看「根本没出牌」和「出过但没有拿」，[选牌机会表](选牌机会.csv)只取第一幕最早的五次本角色常规选牌。各次至少有一个候选，所有候选均为这名角色的普通、罕见或稀有牌。不计商店、直接加入牌组的效果、初始卡及其他奖励。第一幕拿不到五次奖励的局仍计入通关统计。

[计算代码](draft.py)在实际见到的候选里穷举每屏至多一张的组合，检查能否同时拿到启动牌和收益牌，以及能否拿齐成型所需的四张牌。再与自动玩家实际选择的五次结果对照。这项统计不考虑后续删牌、变牌，也不能保证改选之后仍会遇见同样的候选。逐局战报会列出真实候选与选择，方便手工复核。

## 三组正式样本

| 组别 | 每条路线 | 共计 | 种子 | 用途 |
|---|---:|---:|---|---|
| 普通调平前 | 240 | 5,040 | TEACUP101 至 TEACUP340 | v0.2.0，已经有第四幕 |
| 普通调平后 | 240 | 5,040 | TEACUP101 至 TEACUP340 | v0.2.4 发行数值，逐局配对 |
| 进阶 10 | 60 | 1,260 | TEACUP701 至 TEACUP760 | v0.2.4 独立压力测试 |

中途试调使用别的种子。统计表只取以上三组。普通版一一核对角色、路线、种子、开场地区和前三幕首领。对照时玩家按该版的牌效作选择，后续选牌、路线和随机结果会分开。同一版本在不同平台、进程或游戏更新后重跑也可能有差异。以保留的逐局记录为准。

三组都含有[皮草大衣的跨幕修复](../../src/TeaActCompatibility.cs)。调平前采用 v0.2.0 的数值，同步加入这项兼容处理后重新跑完。早期试包 v0.2.1 曾出现第三幕的标记误中帕里的问题，不计入正式比较。测试种子 TEACUP103 仍在两组普通难度里保留。

### 补充试验分开计数

为了验证流派之间的联动，[混搭对照](混搭对照.md)用普通调平后的 5,040 个角色、路线、种子组合，再跑 5,040 局。这次在可跳过的奖励和商店里，本角色常规牌只选目标流派或通用牌。两组的模组文件相同，只改变测试玩家的选牌。对照同时列出第一幕成型数、实际过关数，以及帕里战里经常一起打出的其他流派牌。

[示例复跑](复跑核对.md)检查试跑手册的 21 场胜局能否复现。[晚接请柬](晚接请柬.md)再独立复跑一次，把接受邀请推迟到第三幕首领战。它们来自同一批正式记录，不计入新的通关样本。实际游玩时，选牌和走图都能改变后面的随机结果。

[画稿对照](画稿对照.md)从新版普通难度选出首次操作时看见过画稿的所有局。分别从头跑三次，只改自动玩家在画稿和帕里同时存活时可以用单体攻击牌点谁。按[核对脚本](targeting.py)确认早期经过和首次见稿状态一致，并要求自由组复现原局所有字段。未匹配的记录保留在逐局表。对比数据不重复算进 5,040 局的成绩。

在新版普通难度的逐局战报里筛选「可比较画稿打法」，页面末尾会展开三种出牌记录。主表里的画稿生命取交回合前的快照，回合结束效果可能再造成伤害。[观察代码](SketchTrace.cs)记录之后实际扣掉的生命。能在游戏的扣血回调中确认 MKK 行动或激发的优先归给 MKK，之后才区分群攻、固定伤害等。无法确认的标「其他」。观察程序只在三组复跑中加载，记录的牌堆顺序不会传给自动玩家。

## 对局怎样进行

- 使用本机 Linux Steam 版 v0.115.0 和 BaseLib 3.4.10。脚本在临时目录内启动游戏，为每个进程隔离 HOME、XDG 和存档。运行普通单人模式，开启测试入口、解锁内容、关闭新手教学。原生种子决定开场地区和前三幕首领。用每个人的初始牌组进塔，不指定胜负、房间奖励或构筑成品。
- [Campaign.cs](../Engine/Campaign.cs) 调用本体的建局、走图、房间、选牌、商店、药水和战斗逻辑。第一次战斗通过与邀请按钮相同的方法接受请柬。第四幕经过休息处、商店、双精英和帕里，任何一战落败即停止。首领流程测试与单卡示例里的指定手牌、伤害和跳房间操作未计入这些对局。
- [选牌策略](../Engine/CampaignDraft.cs) 偏向目标标签，缺启动牌或收益牌时提高对应优先级，同时考虑费用、攻防、重复张数。自动玩家能混搭、跳过、升级和删牌，无法保证路线纯度。地图用有限步数选路。牌序搜索普通难度保留 6 个候选，进阶 10 保留 10 个。预测器从角色源码生成，只读取当前可见状态和操作计数。完整遗物和敌人反应由游戏在真正出手时结算。
- 无画面的模型测试会略过瀑布、审判事件的肖像显示与灵魂枢纽死亡动画。水晶球按事先给出的六个位置盲点，提前结束就停止。具体处理见 [CampaignLog.cs](../Engine/CampaignLog.cs)。这些适配只在测试模组中加载。
- 每个任务按角色、路线、种子去重。引擎进程异常、超时和无效结果都不作败局。缺少的任务用更小的批次和原种子复跑，仍无法完成的会写入 `incomplete.txt` 并拒绝出正式报告。所有胜局都校验帕里剩余生命、玩家生命和首领顺序。逐局记录保留牌组、生命曲线、每场战斗和帕里的逐回合出牌。
- 新版普通难度有一批在游戏预加载时出现 `Invalid Task ID`，尚未开始第一局。原批的 36 个任务拆成 3 批各 12 个，用原种子跑完。最终 21 条路线各有 240 个不同种子，未把启动异常算成对局结果。
- 自动玩家的取舍会影响成型难度，尤其是需要保留资源、安排跨回合爆发或主动卖血的路线。这里只比较同一策略规则下的结果，不能直接预测真人通关率。

## 复查结果

直接重建随附的报告只需 Python 3.10 以上版本。以下命令均从项目根目录运行。报告代码会验证每局、种子配对和构建信息，读取 `results` 下的正式记录及补充记录。使用普通的 Python 模式，保留断言检查。

```sh
python3 tests/Campaign/targeting.py
python3 tests/Campaign/report.py
python3 tests/Campaign/mixing.py
python3 tests/Campaign/verify_samples.py --output tests/Campaign/复跑核对.md
python3 tests/Campaign/verify_samples.py --late --output tests/Campaign/晚接请柬.md
python3 tests/Campaign/double.py
python3 tests/Campaign/ending.py --keep
```

要只重跑手册中的示例，用 `--seeds tests/Campaign/复跑种子.txt` 代替 `--start` 和 `--count`。这些胜局在正式样本中各只算一次。

用本机游戏复跑还需要 .NET 9 SDK、BaseLib 和 Linux 版游戏。先用一条路线检查路径，以下命令按当前工程版本在新建目录输出三局，和历史样本分开保存。

```sh
python3 tests/Campaign/play.py --hero Uru --plan 蓄力 --start 801 --count 3 --jobs 1 --out /tmp/tea-demo
```

### 复现实测版本

[还原脚本](../../scripts/baseline.py)在项目外的新目录里应用[立绘改动的逆补丁](portraits.patch)，得到调平后的 v0.2.4。还原调平前的 v0.2.0 时，再应用 [baseline.patch](baseline.patch)。需要系统的 patch 命令。加 `--verify` 会分别编译模组与测试组件，和两组原始记录校验 SHA-256，不会启动游戏。原始构建使用 .NET SDK 9.0.306。更换 SDK、游戏或 BaseLib 版本可能改变生成的文件。

```sh
results=$(mktemp -d)
python3 scripts/baseline.py "$results/old" --verify
python3 scripts/baseline.py "$results/tested" --version 0.2.4 --verify
python3 "$results/tested/tests/Campaign/changes.py" "$results/old" --output "$results/cards.csv"
cmp "$results/cards.csv" tests/Campaign/改动明细.csv
```

以下步骤在同一个终端中运行，会启动许多游戏进程。可将并发数调小。若游戏和工坊装在其他 Steam 库，用 `--game` 指向游戏根目录、`--base` 指向含 BaseLib.dll 的目录。沿用同一结果目录即可续跑已完成的批次，已修改二进制或准备改变种子范围时换新目录。

```sh
python3 tests/Campaign/play.py --project "$results/old" --start 101 --count 240 --jobs 3 --batch 21 --out "$results/before"
python3 tests/Campaign/play.py --project "$results/tested" --start 101 --count 240 --jobs 3 --batch 21 --out "$results/after"
python3 tests/Campaign/play.py --project "$results/tested" --ascension 10 --start 701 --count 60 --jobs 2 --batch 21 --out "$results/a10"
python3 tests/Campaign/report.py --before "$results/before" --after "$results/after" --a10 "$results/a10" --folder "$results/review" --html "$results/review.html"
```

补充检查可在以上命令结束后运行。限定选牌的测试组件在项目外生成，不会改动正式版。

```sh
python3 "$results/tested/scripts/focused.py" "$results/limited-agent"
python3 tests/Campaign/play.py --project "$results/limited-agent" --start 101 --count 240 --batch 42 --jobs 1 --timeout 220 --out "$results/limited"
python3 tests/Campaign/mixing.py --free "$results/after" --limited "$results/limited" --folder "$results/review"
python3 tests/Campaign/play.py --project "$results/tested" --seeds "$results/review/复跑种子.txt" --jobs 1 --batch 7 --out "$results/replay"
python3 tests/Campaign/verify_samples.py "$results/replay" --seeds "$results/review/复跑种子.txt" --source "$results/after" --keep "$results/review/results/replay" --output "$results/review/复跑核对.md"
python3 "$results/tested/scripts/late.py" "$results/late-agent"
python3 tests/Campaign/play.py --project "$results/late-agent" --seeds "$results/review/复跑种子.txt" --jobs 1 --batch 7 --out "$results/late"
python3 tests/Campaign/verify_samples.py "$results/late" --late --seeds "$results/review/复跑种子.txt" --source "$results/after" --keep "$results/review/results/late" --output "$results/review/晚接请柬.md"
```

进阶 10 的晚接测试只选正式组中真正打到第三幕第二位首领的局。分别在第一位和第二位的战斗中接取，对照第一位首领战后的奖励。每种时点都从第一幕重新开始。

```sh
python3 tests/Campaign/double.py --source "$results/a10" --folder "$results/review" --seeds-only
python3 "$results/tested/scripts/late.py" "$results/first-agent" --first
python3 tests/Campaign/play.py --project "$results/first-agent" --ascension 10 --seeds "$results/review/进阶复跑种子.txt" --jobs 1 --batch 16 --out "$results/first10"
python3 tests/Campaign/play.py --project "$results/late-agent" --ascension 10 --seeds "$results/review/进阶复跑种子.txt" --jobs 1 --batch 16 --out "$results/late10"
python3 tests/Campaign/double.py --source "$results/a10" --first "$results/first10" --late "$results/late10" --folder "$results/review"
```

三幕结局另有独立的[检查程序](ending.py)。它从随附数据选取手册示例和等到第二位首领接请柬仍能过关的高进阶局。脚本只修改临时测试工程，保持正式模组不变。从初始牌组出发，全程不接请柬，在第三幕最后一战后进入本体胜利房间。运行以下命令可在新目录保存原始日志，省略 `--run` 会直接核对随附记录。

```sh
python3 "$results/tested/tests/Campaign/ending.py" --run "$results/three-acts"
```

复跑画稿对照时，先从本次正式组中选出所有符合条件的种子。最后一步重新排版，将三组转火记录嵌入同一份离线战报。

```sh
python3 tests/Campaign/targeting.py --source "$results/after" --folder "$results/review" --seeds-only
for mode in free boss sketch
do
  python3 "$results/tested/scripts/paper.py" "$results/agent-$mode" "$mode"
  python3 tests/Campaign/play.py --project "$results/agent-$mode" --seeds "$results/review/画稿种子.txt" --batch 21 --jobs 1 --timeout 220 --out "$results/trial-$mode"
done
python3 tests/Campaign/targeting.py --source "$results/after" --folder "$results/review" --free "$results/trial-free" --boss "$results/trial-boss" --sketch "$results/trial-sketch"
python3 tests/Campaign/report.py --before "$results/before" --after "$results/after" --a10 "$results/a10" --folder "$results/review" --html "$results/review.html"
```

脚本默认在临时目录构建。要从预编译文件启动，分别以 Release 配置编译 Tea.csproj 和 tests/Engine/TeaProbe.csproj，再加 `--no-build`。各组的 `config.json` 记录本体、BaseLib、模组、探针和路线定义的散列。不要将 TeaProbe 放进玩家的 mods 目录。
