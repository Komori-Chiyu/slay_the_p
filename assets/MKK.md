# 星熊的两种支援型 MKK

[两种新立绘](tea-mkk.png)使用内置 imagegen 根据[原战斗图集](companions.png)的第三行改绘。左侧为共鸣型，右侧为补给型。[MkkArt.cs](../src/MkkArt.cs) 按画布中线读取，游戏中的槽位、浮动与提示由战斗界面绘制。

「母星信号」是模组新设的关键词。灵感来自[星熊的熊熊星设定](https://moegirl.icu/星熊uru)和已有卡牌《母星来信》。[星熊卡池](../星熊uru卡池.md)列有五种 MKK 的效果与示例。

## 生成提示词

```text
Use case: identity-preserve. Adapt my own game sprite atlas, image 1. Take ONLY the bottom-row green circular alien-bear MKK character as the reference. Draw TWO new icons side by side on one landscape 2:1 transparent sprite sheet. Keep the same design and style as those bottom three: glossy lime green round orb, two round green bear ears with yellow centers, 2 vertical black oval eyes with white highlights, no mouth, single little kinked antenna with yellow ball, Saturn orbit ring in front, black bold lines and slim cream sticker outline. A single character in each half, equal sizes, clear gutters, complete silhouette, no text.
LEFT sprite: new resonance MKK. VIOLET orbit ring, and a large brilliant purple radio signal beacon at its lower right: a central violet dot with two strong concentric curved radio signal arcs like a wireless broadcast, with a four-point golden twinkle.
RIGHT sprite: new supply MKK. Bright TURQUOISE orbit ring, and a large, simple coral orange care package tied with pale gold ribbon, with two ivory cards sticking out, in front of its lower right.
These must be clear at 64px. Keep the iconic green creatures exactly recognizable and distinguish the purple radio waves and orange package at a glance. Absolutely no flame, shield, lightning, bats, orange creature, numbers, labels, extra sprites, background, borders, shadows, grids or glow around cutouts. True transparent background.
```
