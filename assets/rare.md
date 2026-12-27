# 稀有卡插画图集

[rare.png](rare.png) 是内置 image_gen 生成的单张 1254 × 1254 像素 RGB 原图。原图未裁切或缩放。源文件与工作区副本的 SHA-256 均为 `826efc33b6cf4afde5e831b11c81f795efa4bf8712eb8330c975aae61f7e1535`。

## 采样位置

列分界约在 x = 627。横向细线约在 y = 311.5、624.5、938.5。以下矩形均为 616 × 308 像素，左上角为坐标原点，适合直接作为 `AtlasTexture.Region`。建议启用 `FilterClip`，以免缩小时相邻画面渗入。

| 行 | 左图 | 左上角 (x, y) | 右图 | 左上角 (x, y) |
| --- | --- | --- | --- | --- |
| 1 | 断弦的提琴 | (6, 1) | 冰山崩塌 | (632, 1) |
| 2 | 双翼奖杯 | (6, 315) | 锅铲破冰 | (632, 315) |
| 3 | 绿龙苏醒 | (6, 628) | 熊掌流星 | (632, 628) |
| 4 | 梦境之书 | (6, 942) | 茶与金笔 | (632, 942) |

## 完整生成提示词

```text
Create ONE square 1:1 game illustration texture atlas. It consists of exactly EIGHT different landscape paintings packed into a mathematically precise, regular grid of TWO equal columns and FOUR equal rows. Every panel is a wide 2:1 rectangle. No gutters, no margins, no border, no frames. Straight cuts at exactly x=50% and y=25%, 50%, 75% of the square canvas. Paint edge to edge. Each panel must stand on its own when the game crops that rectangle. No scene elements should spill into adjacent panels. Keep the entire focal subject well inside the middle two-thirds of each tile with its brightest detail near that tile’s center. Deep dark indigo outer edges within each tile.

Art direction throughout: original rare ability illustrations for a lavish hand-painted fantasy roguelike deckbuilder. Bold clean silhouettes, vivid luminous rim lighting, vigorous diagonal action, dramatic local contrast, expressive hand-brushed highlights on angular painted forms, deep inky indigo shadows with a different radiant accent hue in each tile. The images must read immediately even when reduced to tiny thumbnails. Beautiful, specific, tangible objects and dramatic visual storytelling, not pictograms. No humans, no body parts or hands, no humanoid characters. No typography, letters, numbers, words, runes, labels, captions, writing, logos, watermarks, UI or card borders anywhere.

Exact layout, left to right, top to bottom:
TOP ROW, LEFT — A beautiful polished amber classical violin tilted from lower left to upper right. Its taut GOLDEN STRINGS snap into brilliant curling threads at the bridge in a single spectacular burst of golden light. Varnished wooden body, ebony neck, clear violin silhouette, violet shadows.
TOP ROW, RIGHT — A colossal pale blue iceberg towering out of a dark ocean, breaking apart in a sudden catastrophic collapse. A brilliant turquoise crack splits the central icy peak, huge angular chunks topple into a burst of white sea spray.
SECOND ROW, LEFT — A magnificent shining gold champion’s trophy cup in the center, a pair of sweeping ivory angel wings firmly attached to its sides, two scarlet victory ribbons flying outwards in a crimson storm of sparks. No inscription.
SECOND ROW, RIGHT — A single long-handled slotted kitchen spatula coated with frost strikes diagonally down into a giant, clear crystalline ice cube, shattering it into a shower of transparent cyan shards. The flat perforated spatula head is very clearly visible at the point of impact. Cobalt steel, mint ice and sharp white light.
THIRD ROW, LEFT — A long sinuous emerald-green dragon wakes on a huge mountain of glowing gold coins. Its great horned serpentine head rises central and its amber eye flares open. Its curving scaled neck and golden whiskers sweep over the dislodged treasure. Jewel-green shadows and molten yellow reflections.
THIRD ROW, RIGHT — A meteor cluster visibly shaped as one big BEAR PAW PRINT falling toward a luminous teal planet. One big rocky central paw pad asteroid and four distinct smaller rocky toe asteroids close around it form a single iconic paw silhouette. Fiery coral reentry streaks trail upward through dark outer space. The cyan curve of the planet fills the lower edge.
BOTTOM ROW, LEFT — A glowing enchanted book with sculpted golden corners floats open in a midnight sky. Blank illuminated pages unfurl into a swirling violet galaxy of stars above its spine, framing the luminous center with billows of purple clouds. No writing on the pages.
BOTTOM ROW, RIGHT — On a sumptuous tea party table, an elegant ivory porcelain teacup with gold rim and hot amber tea sits on its saucer. A beautiful metallic golden fountain pen rests prominently on the tabletop beside it, nib catching the light. Gracefully curling steam in warm candlelight against a dark plum background.

Preserve the exact 2-column by 4-row square sprite sheet layout. Each of the eight paintings fills its own 2:1 cell completely.
```
