# AI 出图提示词模板（地形：两侧陆地 + 河流）

配合当前 `SceneLand` 地形实现使用。适用于豆包、即梦、Midjourney、Stable Diffusion 等文生图工具。

生成的图全部按 **1:1 正方形、正俯视、正交投影、无透视、无地平线/天空/远景** 出图，四边尽量能无缝衔接。

| 资源 | 用途 | 保存位置 | 代码实际使用方式 |
| --- | --- | --- | --- |
| 干草陆地 | 下方起点陆地 | `Assets/Sticker/hay.png` | 原图直接使用；代码裁掉底部 12% + 右侧 30% 去水印，然后镜像平铺 |
| 青草陆地 | 上方终点陆地（带泥土剖面） | `Assets/Sticker/grass.png` | 原图直接使用；代码裁掉底部 12% 去水印，整张作为岸线剖面带（底部泥土贴岸线、上部草地），上方再用纯草区域平铺 |
| 河流水面 | 中间河流 | `Assets/Effects/Textures/WaterSeamless.png` | 运行时实际使用的是这张无缝水面平铺图（`RiverFill` 按世界坐标 Repeat 平铺）；`Sticker/river.png` 目前不直接参与渲染 |

> 注意：当前代码固定了构图比例——`grass` 图从上往下约 62% 必须是纯草地、下面约 38% 是泥土剖面，交界线大致水平；如果 AI 把泥土画得太高/太低，需要多抽几张或后期调整。干草和青草贴图右下角会裁掉，重要细节不要放在右下角。

## 通用出图参数

| 参数 | 值 |
| --- | --- |
| 比例 / 分辨率 | **1:1 正方形**（1024×1024 或 1536×1536，最终可缩放到 1536×1536） |
| 背景 | 不透明，画面被材质完全铺满（不要透明底、不要白边） |
| 数量 | 每次 2~4 张，选纹理最均匀、最接近平铺、无中心主体的一张 |
| 参考图 | 有垫图功能时可上传当前 `Sticker/hay.png`、`Sticker/grass.png` 作为风格参考，强度低~中 |

## 反向提示词（三个通用，支持时填写）

```
透视，斜视角，地平线，天空，远景，山，中心主体，大块独特图案，暗角，强烈方向性阴影，镜头光晕，文字，水印，logo，边框，UI，人物，动物，建筑，拼接缝，画面边缘裁切物体
```

---

## 1. 下方干草陆地（`Sticker/hay.png`）

### 中文提示词（直接复制）

```
游戏地面材质贴图，1:1正方形，正俯视，正交投影，无透视，完全平面的俯视图，无地平线，无天空，无远景，画面被地面完全铺满。干涸的暖黄褐色泥土地面，表面有细密的龟裂纹、小碎石子和稀疏的枯黄小草丛，纹理均匀分布，没有明显的主体、中心图案或大块独特景物。柔和的漫射自然光，整体亮度均匀，没有明显方向性阴影，没有暗角，没有高光过曝。四边纹理可以自然无缝衔接，横向和纵向都可以四方连续平铺，画面右下角区域保持简单干净的泥土纹理。高细节，游戏美术素材，手绘厚涂质感，色彩温暖统一，无水印，无文字，无边框，无UI，画面中只有地面材质。
```

### 英文提示词

```
top-down game ground texture, 1:1 square, orthographic projection, flat top-down view, no perspective, no horizon, no sky, no background scenery, the frame is completely filled with ground texture. dry yellow-brown cracked earth, fine dried cracks, small pebbles and sparse dry yellow grass tufts, evenly distributed, no central subject, no focal object. soft diffuse ambient light, uniform brightness, no directional shadows, no vignette, no strong highlights. edges are naturally tileable both horizontally and vertically, seamless repeating texture, keep the bottom-right area simple and clean. high detail, stylized hand-painted game art, warm colors, no text, no watermark, no logo, no border, no UI
--ar 1:1
```

### 反向提示词（补充）

```
透视，斜视角，草地，河流，水面，沙滩，道路，大石头，树木，中心主体，明显阴影，暗角，文字，水印，logo，边框
```

---

## 2. 上方青草陆地 + 泥土剖面（`Sticker/grass.png`）

画面从上到下分三段：**上方约 62% 草地俯视图 → 中间草土自然交界线 → 下方约 38% 泥土横截面**，最底部约 12% 会被代码裁掉，只放简单深色泥土即可。

### 中文提示词（直接复制）

```
游戏地形剖面材质贴图，1:1正方形，正交投影，无透视，完全平面的正俯视地表图，横向无限延伸的一段河岸陆地剖面，画面没有天空，没有远景，没有地平线。画面上方约62%是茂密翠绿的青草草地俯视图，点缀少量三叶草和白色小雏菊，草丛和花朵均匀分布，没有明显主体，左右两侧可以横向无缝平铺。画面下方约38%是草地边缘下方的泥土横截面：草土交界线横向贯穿画面，大致水平，位于画面高度从上往下约62%处，边界自然起伏不规则，草叶略微垂到泥土上；泥土层次分明，紧贴草根的是深褐色表土，带细小根须，下面依次是橙褐色、黄褐色的层状泥土，夹杂小石子和颗粒。最底部约12%只保留简单的深色泥土。柔和均匀的自然光，无强烈方向性阴影，无暗角，高细节，游戏美术素材，手绘厚涂质感，色彩鲜亮，无水印，无文字，无logo，无边框，无角色，无建筑，无河流，无水面。
```

### 英文提示词

```
game terrain cross-section texture, 1:1 square, orthographic projection, no perspective, flat top-down ground view, a horizontally extending riverbank land strip, no sky, no horizon, no distant scenery. the upper 62% of the image is a lush bright green grass meadow seen from directly above, with a few clover leaves and tiny white daisies evenly scattered, no central subject, seamless horizontally. the lower 38% of the image is the soil cross-section beneath the grass edge: the grass-soil boundary runs horizontally across the image at about 62% from the top, natural slightly wavy irregular edge, a few grass blades hanging down; the soil is clearly layered, dark brown topsoil with fine roots right under the grass, then orange-brown and ochre layered earth with small pebbles and grains. the bottom 12% is simple dark soil only. soft uniform natural light, no directional shadows, no vignette, high detail, stylized hand-painted game art, bright vivid colors, no text, no watermark, no logo, no border, no characters, no buildings, no river, no water
--ar 1:1
```

### 反向提示词（补充）

```
透视，斜视角，地平线，天空，河流，水面，波纹，泡沫，人物，动物，建筑，道路，泥土在上方，草地放在下方，倒置，倾斜的土层分界线，弧形分界线，立体方块，悬崖透视，阴影过重，暗角，文字，水印，logo，边框，中心主体
```

### 检查要点

- 草地必须在**上方**、泥土必须在**下方**（倒置的不要）。
- 草土分界线大约在画面从上往下 62% 处，基本水平；AI 常见问题是泥土占得太高或草地占得太多。
- 下方泥土层要有明显深浅分层（深褐表土 + 橙黄/棕黄下层）。
- 左右边缘颜色/纹理接近，避免一侧有独占的大石头或大花丛。
- 底部 12% 会被裁掉，水印/多余内容留在底部没关系。

---

## 3. 河流水面（`Assets/Effects/Textures/WaterSeamless.png`）

当前游戏里河流由 `RiverFill` Shader 按世界坐标平铺滚动，**只需要一张正方形的无缝水面材质图**，岸线浅水和白色泡沫由 Shader 自己画，所以提示词里不要画河岸和泡沫堆。

### 中文提示词（直接复制）

```
游戏水面材质贴图，1:1正方形，正俯视，正交投影，无透视，完全平面的俯视图，画面被清澈的浅蓝青色河水完全铺满，没有河岸，没有陆地，没有沙滩，没有边缘，没有地平线，没有天空。水面有柔和的浅蓝色水波纹和细碎明亮的白色水光折射纹路，色彩以清澈的天蓝、青蓝、湖蓝为主，纹理均匀分布，没有明显主体，不要大浪，不要白色泡沫块，不要深色倒影。柔和的自然光，整体亮度均匀，无暗角，无水印，无文字，无边框，高细节，游戏水面材质，手绘质感，四边纹理可以无缝衔接，横向和纵向都能四方连续平铺。
```

### 英文提示词

```
top-down game water surface texture, 1:1 square, orthographic projection, no perspective, flat top-down view, the frame is completely filled with clear light blue-cyan river water, no riverbank, no land, no sand, no edges, no horizon, no sky. gentle light blue ripples and fine bright white caustic light patterns on the water, clear sky-blue, cyan and lake-blue colors, evenly distributed texture, no central subject, no big waves, no thick white foam chunks, no dark reflections. soft natural light, uniform brightness, no vignette, no watermark, no text, no border, high detail, stylized hand-painted game water material, edges are seamlessly tileable both horizontally and vertically, seamless repeating texture
--ar 1:1
```

### 反向提示词（补充）

```
河岸，陆地，草地，沙滩，石头，船，人物，动物，天空，山，地平线，透视，斜视角，倒影，大浪，泡沫堆，白色块，文字，水印，logo，边框，暗角，强高光，画面边缘有独特图案
```

### 使用说明

- 生成后裁成 1024×1024，保存为 `Assets/Effects/Textures/WaterSeamless.png`，Unity 导入设置为 **Repeat、不压缩**（`ProjectAssetBuilder` 会自动把它设为 Repeat / Sprite / 1024 / 不压缩）。
- 如果你更想替换 `Assets/Sticker/river.png`：原图是竖版河道（两侧透明、中间水面与白色泡沫岸线），但当前 `SceneLand` 渲染时使用的是 `WaterSeamless.png`，替换 `Sticker/river.png` 后需要重新生成 `WaterSeamless` 才会在游戏里生效。
- 水面图整体偏蓝青、亮度均匀即可；不要出现明显的横向条纹（河流是水平方向流动的，横向条纹滚动起来会显得生硬）。
