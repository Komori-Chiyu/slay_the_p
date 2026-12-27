# 起始牌插图图集

[八格原图](opening.png)由内置 `image_gen` 一次生成，未使用参考图，未裁切或缩放。实际尺寸为 1254 × 1254 像素，RGB PNG。

## 取图坐标

原点为左上角。实测竖向分隔线占 x = 625 至 628，三条横向分隔线分别占 y = 311 至 313、625 至 627、938 至 940，边缘有少量过渡像素。下表给出避开格线的 `AtlasTexture.Region`，每格宽 612、高 306，宽高比为 2∶1。

| 行 | 左图 | 左图左上角 | 右图 | 右图左上角 | 纵向范围，右端不含 |
| --- | --- | --- | --- | --- | --- |
| 1 | 金发蝙蝠梳 | (7, 3) | 雪中兽牙与红果 | (634, 3) | [3, 309) |
| 2 | 光环与瞭望塔 | (7, 316) | 紫焰银锅铲 | (634, 316) | [316, 622) |
| 3 | 金瞳龙眼 | (7, 630) | 护盾与宇宙宠物 | (634, 630) | [630, 936) |
| 4 | 羽毛笔与睡前书 | (7, 944) | 夕阳与钢琴 | (634, 944) | [944, 1250) |

两列的横向范围为 [7, 619) 与 [634, 1246)。各图中心都落在主体内，可直接用上述矩形取图。

## 原始提示词

```text
Use case: stylized-concept
Asset type: A strict square 1:1 sprite atlas of EIGHT independent fantasy game illustrations. Generate one square image, 2048 × 2048.
Layout is critical: exactly TWO equal columns and FOUR equal rows, filling the whole square, with one panoramic 2:1 landscape scene per cell. This means exactly one vertical seam at 50% width and exactly three horizontal seams at 25%, 50%, 75% height. Top row, second row, third row and bottom row each have the SAME height. Every image is full bleed right up to its cell boundary. Hard cuts between neighbors with a hairline of dark indigo at each seam. No gutters, no margins, no rounded corners, no decorative frames, no captions, no labels, no border around the outside. Eight illustrations only.
Style: Original, vivid and dramatic, hand-painted Japanese fantasy roguelike art. Bold readable silhouettes, painterly brush textures, inky indigo shadows and brilliantly colored rim light. Each is a dynamic cinematic closeup with a single iconic action, rich detail and strong sense of depth. Keep each subject at the exact CENTER of its own cell, visually striking at small scale. Darken the edges within each cell. Keep all objects well inside their own cell, no overlap.
Scenes in precise reading order:
TOP LEFT — A luminous gold ornamental hair comb adorned with a black bat spreading its wings, gliding through graceful flowing strands of golden hair that gleam like silk threads. Sweeping amber sparks on midnight blue. No head.
TOP RIGHT — Two tiny pointed ivory vampire fangs piercing a single plump bright red berry in the snow. Burst of red berry juice, icy crystals and swirling powder snow. Macro view, only the little fangs and berry, no face.
SECOND ROW LEFT — A blazing angelic gold halo flying like a spinning ring above a besieged stone watchtower, unleashing a sweeping red shockwave across its battlements. Fiery vermilion sky. No angel.
SECOND ROW RIGHT — A gleaming silver slotted cooking spatula with a long handle sweeps diagonally through a dramatic vortex of electric violet magical fire. Crisp silver edges, purple sparks.
THIRD ROW LEFT — Extreme close-up of one magnificent dragon eye. A luminous molten-gold iris with a dark vertical slit pupil reflects a glittering mountain of treasure, gold coins and gems. Deep teal dragon scales around the eye.
THIRD ROW RIGHT — A tiny original round green space pet with little star-tipped antennae and glossy black eyes, peeking over a round protective shield, bracing against a spray of turquoise sparks. Keep this little round alien pet and shield together at the center.
BOTTOM LEFT — An elegant midnight-blue feather quill hovering diagonally over an open, unlettered bedtime storybook. A small warm candle casts an amber glow on the blank pages, silver star motes in deep blue night.
BOTTOM RIGHT — A dynamic diagonal perspective across the black and ivory keys of a piano at sunset, blazing peach-orange sun and rosy streaks of sunlit clouds reflected in the polished black lacquer. The keys dominate the center of the picture.
Constraints: Each scene stands alone. Exactly eight equal landscape panels stacked in four matching pairs. No people, humanoids, hands or recognizable characters, no typography or writing anywhere, no numerals, no UI, no icons, no watermark.
```
