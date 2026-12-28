# 文档与离线页面检查

[玩法简案](../../小菜茶会.md)　·　[图文手册](../../output/pdf/P塔高手.pdf)　·　[七人图鉴](../../小菜茶会图鉴.html)　·　[爬塔战报](../../output/茶会爬塔实测.html)　·　[实机画面](../../output/preview/index.html)

浏览这些成品不需要安装开发工具。图鉴使用项目中的 assets 目录，战报则可以单独复制到别处离线打开。以下步骤供改牌或重新排版时复查用。

## 重新生成

在项目根目录运行。开发环境为 Linux、Node.js 24、Python 3.10 以上、Google Chrome 和 Noto CJK 字体。下列命令将 Node 依赖装到临时目录。若 Chromium 的位置不同，请将环境变量 `CHROME` 指向可执行文件。

```sh
deps=$(mktemp -d)
npm install --prefix "$deps" marked@18.4.4 playwright-core@1.66.1
export NODE_PATH="$deps/node_modules"
python3 scripts/docs.py
node scripts/plan.mjs
python3 tests/Campaign/targeting.py
python3 tests/Campaign/report.py
python3 tests/Campaign/mixing.py
python3 tests/Campaign/verify_samples.py --output tests/Campaign/复跑核对.md
python3 tests/Campaign/verify_samples.py --late --output tests/Campaign/晚接请柬.md
python3 tests/Campaign/double.py
python3 tests/Campaign/ending.py --keep
```

公开仓库不含历史安装包。若本机保留了 v0.2.3 和 v0.2.4 的 ZIP，可将它们放回 `output`，再运行 `python3 tests/Pointer/compare.py` 复核旧版选角测试。

手册从玩法简案的 12 个分页段落生成。七个角色的名称、生命、颜色和初始遗物要与数据文件一致。排版脚本会检查文字是否超出页面。若本机装有 Ghostscript 会再压缩图片。设置 `KEEP_PLAN_HTML=1` 可保留中间排版文件。

## 离线复查

先按[构建说明](../../README.md#开发与复测)运行 `python3 scripts/package.py` 生成当前安装包和校验清单。有 v0.2.4 安装包时可去掉 `--current-only`，同时核对历史安装包。

```sh
export DOC_SCREENSHOTS=$(mktemp -d)
node tests/Docs/catalog.cjs
node tests/Docs/report.cjs
node tests/Docs/gallery.cjs
python3 tests/Docs/check.py --current-only
pdfinfo output/pdf/P塔高手.pdf
pdftoppm -png -scale-to 960 output/pdf/P塔高手.pdf "$DOC_SCREENSHOTS/page"
```

`DOC_SCREENSHOTS` 可省略，省略时页面脚本只做断言。最后两条命令需安装 Poppler 工具。检查手册每一页的边距、表格、插画和导航。页面脚本只使用本地文件和临时浏览器环境。

- 图鉴核对 648 张角色与衍生牌、7 张无色牌、98 个附录样例和 64 个插画入口。检查费用、牌型、效果与升级、搜索和流派筛选，并测试无色牌直达链接、事件来源、用途筛选和切回角色。
- 战报覆盖全部组别、21 条路线、九种基础结果筛选、同种子切换、通关示例、候选牌、牌面详情及指定记录的链接。新版普通难度还检查画稿对照、三种目标选择与交回合后 MKK 的实际伤害。两套网页都检查 360、390、768、1024、1400 像素宽度。
- 逐局核对第四幕四站记录、生命曲线和战斗入口。双精英落败的局会保留路径，并标出帕里尚未抵达。
- 图集检查 19 张本机截图的尺寸、说明、翻页、按章节切换和直达链接。截图来自[窗口操作测试](../Pointer/README.md)，手册、战报和图鉴链接保留项目内的相对路径。
- 最后检查本地 Markdown 链接、发行包清单和散列，以及手册中每一局与战报的对应关系。
