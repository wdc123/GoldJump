# 跃光 · 实现说明

按 `能跳多远.txt` 策划案实现的单指蓄力跳跃小游戏：等距 3D 视角、浅灰背景、叠层方块台子、深色棋子、左上分数、右上胶囊按钮、左下分享按钮。

工程分为两个场景：`Assets/Scenes/Hall.unity` 是现在已有的主界面（标题、玩法说明、最高记录、开始游戏），`Assets/Scenes/Barrier.unity` 是现在游戏中的完整玩法场景（河面、河道、平台、小羊、HUD、弹窗）。Hall 点击“开始游戏”进入 Barrier；通关弹窗选“退出主界面”返回 Hall；其它场景已删除。场景里的 `GameManager` 已直接挂好，`GameBootstrap` 只做兜底。

建议在 Game 视图使用竖屏分辨率（如 1080×1920）预览；横屏预览时相机会自动拉近。

### v1.0.4 目录与资源说明

- `Assets/Script/`：全部运行时代码，按职责分成 `Animation`（动作脚本）、`Core`（核心：GameManager / Data / System / AssetLibrary）、`Effects`（特效脚本）、`Entity`（实体单位）、`Tool`（工具）；命名空间统一为 `GoldJump`。
- `Assets/Sticker/`：全部贴图（bg / title / start / sheep_open_eye / sheep_close_eye / item / pf，以及新增的 `river` 河流、`grass` 青草陆地、`hay` 干草陆地）。运行时通过 `Resources/Config/AssetLibrary.asset` 索引加载（编辑器菜单 `GoldJump/构建资源与场景` 自动生成索引）。
- `Assets/Animator/`：动作动画与控制器。`SheepBlink.anim` + `SheepBlink.controller` 是小羊眨眼动作（关键帧切换睁眼/闭眼贴图）；`PlatformDrop.anim` + `PlatformDrop.controller` 是台子加速下落动作（落水即静止、不回弹不晃动），落水关键帧带 `AnimationEvent OnDropImpact`。
- `Assets/Effects/`：特效资源（`Textures/` 特效贴图、`Materials/` 特效材质、`Meshes/` 球体网格、`Resources/Shaders/` 河水与台子着色器）。
- `Assets/Prefab/Effects/`：特效预制体 `WaterSplashEffect`（落水水花：3 圈扩散水波 + 14 颗四溅水珠）、`CenterHitEffect`（中心命中光环+火花）、`GoldLightEffect`（金色台子发光/粒子/点光源）、`RiverBankEffect`（河岸陆地与装饰）。`PlatformDrop.anim` 的 `OnDropImpact` 关键帧事件会调用 `PlatformView.OnDropImpact()`，只播放水波扩散与水花四溅，台子落水后保持静止，不再晃动其它平台。
- 关卡地形与河流：整幅场景由 `SceneLand` 在正对相机的 `TerrainCanvas` 屏幕平面内铺设，直接使用 `Sticker/` 下的 `hay`（下方起点陆地）、`grass`（上方终点陆地，自带层次感泥土剖面）、`river`（中间河流）资源。**两条岸线分别在关首 / 关尾河岸台的中心线上**（`hayShoreY = 0`、`grassShoreY = 路径屏幕高度`），河岸台一半在陆地、一半探入河面；**普通台子只会生成在河流里**：`PlatformGenerator.GeneratePosition` 强制每块台子的屏幕投影在干草岸线之上且逐块向上（完整台面留在河内），青草岸线是整关最高点，因此所有普通台子都夹在两条岸线之间。
- **两侧陆地无水**：陆地严格裁切在岸线以内且完全不透明（`LandFill` Shader 内 `clip` 岸线以外的像素并把 alpha 置 1），河流 Quad 只铺在两条岸线之间（向陆地各多延伸 0.35 被陆地完全盖住），陆地范围内不会透出或叠加任何河水。资源图右下角的 AI 水印通过 `_UvRect` 裁掉（grass / hay 裁掉底部 12%，hay 再裁掉右侧 30%）。
- **`GoldJump/LandFill`**（`LandFill.mat`）按世界坐标在地形屏幕平面采样，纹理不随镜头滑动：下方干草用裁掉水印后的 `hay` 原图镜像平铺（`_FillMode = 0`）；青草岸线处用整张 `grass` 原图铺一条高 `SceneLand.GrassBankWorldSize = 1.8` 的岸线剖面带（`_FillMode = 2`，底部泥土紧贴岸线，泥土层只比河面高出约 0.54，水平镜像平铺，保持原图比例），其上方用同一张图上方纯草区域镜像平铺填满（`_FillMode = 1`，与岸线带交叠 `GrassFillFade = 0.55` 做 alpha 羽化消除拼接缝）。关尾小羊落点按 `SceneLand.GrassSoilHeight + 0.35` 屏幕高度换算，保证落在泥土层之上的草地区域。
- **下方岸线层次**：干草岸线处叠加一条高 `SceneLand.HayBankHeight = 0.42` 的泥土剖面带（`LandFill_HayBank`，取 `grass` 贴图底部泥土层），形成“干草顶面 → 泥土层 → 浅水/泡沫 → 河水”的层次；普通台子生成约束相应从 `HayBankHeight` 之上开始，保证仍只落在河流里。
- **河水无缝填充 `GoldJump/RiverFill`**（`RiverFill.mat`）：整条河流只用一个覆盖两条岸线的 Quad（`RiverFill`），贴图为 `WaterSeamless`（Repeat），`_TileSize ≈ viewWidth × 0.62`。Shader 按世界坐标平铺并让 `uv.x -= _Time.y * _FlowSpeed / tile.x`，固定纹理特征满足 `localX = const + t × speed`，即水面贴图本身从屏幕左向右流动；同时叠加向右滚动的高光 / 明暗波（`phase = localX - _Time.y * _FlowSpeed * _RippleSpeed`）与向右漂移的白色水波圈（`FlowRipples`）。`_RiverMinY/_RiverMaxY` 之间的河面内再叠加靠岸浅水提亮和沿岸泡沫水线（噪声随水流向右移动），只存在于河面内，不会出现在陆地上。
- **河岸台不参与水特效**：`PlatformView` 对 `IsBank`（陆地上的关首 / 关尾河岸台）直接用默认 Sprite 材质完整绘制，不走 `PlatformSprite` 水线 Shader（没有水波白沫/水下裁切），也不播放下落水花。
- **Sorting Order / 层顺序**：河道贴图 `1` → 水面波纹 `2` → 陆地底层 `6` → 陆地顶部羽化填充 `7` → 荷叶背景 `9` → 芦苇 `11/12` → 台子水上部分 `30` → 荷叶前景 `31` → 卵石 `32` → 影子/小青草/小羊 `33~35` → 中心命中/光效/水花等特效 `36~40` → UGUI Canvas。
- **覆盖与性能**：整幅地形只有 2~3 个陆地 Quad + 1 个河流 Quad + 12 个漂流波纹，不论关卡多长（894 步）都不增加图块数量；地形横向覆盖 `[minX - viewWidth × 0.55 - 0.8, maxX + viewWidth × 0.55 + 0.8]`，下方干草向下、上方青草向上各延伸 `2.5 × viewHeight + 3` 世界单位，镜头跟随全程不露边。地形画布每帧保持在相机前方固定深度，镜头前进不会穿过画布导致闪烁或终点消失。

## 操作

- 长按屏幕：棋子压扁蓄力，底部细进度条增长。
- 松手：棋子自动朝“下一块平台”的方向抛物线起跳，蓄力决定跳跃距离。
- 二维逻辑中的“向右/向上”会分别投影到等距画面的右上 / 左上，和 demo 的平台分布一致。
- 落点完全离开下一块平台且没有踩回当前平台：坠落死亡。
- 落在平台中心区域（`PlatformConfig.Radius` 定义的中心圆内）：中心命中特效 + 连击 +1，加分。脚底光效和头顶飘字按连击数依次为绿、蓝、紫、金、橙、红（第 6 次及以上为红），连击越高，光环圈数、火花数量、字号越大（`Tool/ComboStyle.cs`，强度按 `comboMaxLimit` 归一化）。
- 台子的中心点（中心判定圆、小青草、小羊站立点和起跳瞄准点）自动放在视觉中心，不需要配置：草从台面往上长，草根沿朝镜头方向挪 `(草高 × 0.25) / tan(相机俯角)`，让草丛下方 1/4 处在画面上正好落在台面几何中心（`GrassTuft.RootOffset` / `VisualAnchorRatio`，草高 = 2 × `PlatformConfig.Radius`，俯角由 `cameraOffsetX/Y/Z` 决定）。台面形状判定和贴图位置仍以几何中心为准。
- 关卡制：`BarrierConfig` 每行是一关（`Id` 关卡号、`pfTotalNum` 本关总台子数量）；每关独立从关首河岸台起跳、到关尾河岸台结束。每关第一块和最后一块台子是河岸台：固定为放大的正方形、不缩小、不会变金色；岸边只有陆地没有河流（关首河岸台陆地铺在台子后方、关尾河岸台陆地铺在台子前方，一直延伸到屏幕外），水岸线外才是河面；起点岸边为干草陆地，终点岸边为青草陆地，岸线用波浪形错位与泡沫过渡带柔和衔接河水，并带芦苇蒲棒、荷叶、鹅卵石（`Script/Effects/RiverBankEffect.cs`）。每关按 `scaleReduceMin/Max`、`shrinkProbability`、`energyMax` 控制难度与能量条上限，后续关卡逐关变难。关卡表里不再有固定/概率金色台子字段。
- 能量条与金色台子：金色台子只由能量条产生，不按概率出现，也没有固定金台配置。屏幕右侧竖着显示能量条，小羊每次得分会为能量条充能，上限由当前关卡的 `BarrierConfig.energyMax` 配置；能量越接近上限，能量条光晕、亮色脉动和两侧上升星光越明显，充满时高亮闪烁。能量条充满后，下一个出现的普通台子变成金色台子（能量条保持满格，直到落到这块金色台子上才清空并重新充能）；如果下一个台子是终点河岸台，则不再出现金色台子。除能量条充满外，其余任何时候都不会出现金色台子。当关卡配置 `energyMax = 0` 时关闭能量条功能，游戏内不显示能量条，也不会产生金色台子。
- 关卡数量与难度曲线：`BarrierConfig.xlsx` 共配置 888 关。第 1 关为教学关（6 块台子、不缩小、能量上限 15），第 2 关略微提升（缩小概率 3%）；**从第 3 关开始难度明显提升**（台子 8 块、缩小比例 0.06~0.12、缩小概率 18%、能量上限 16），之后第 3~888 关按 `q = ((关卡-3)/885)^0.95` 平滑逐关变难：缩小比例下限 0.06 → 0.30、上限 0.12 → 0.55、缩小概率 0.18 → 0.95、能量条上限 16 → 45。台子总数方面：第 1~8 关沿用原配置（6、6、8、8、8、8、9、9），**从第 9 关开始台子总数为 15，之后每关比上一关多 1 个**（第 9 关 15、第 10 关 16、……、第 888 关 894），不设上限。
- 开场与过关表现：每关开始时小羊先站在关首岸边的陆地上，自动播放跳上关首河岸台的动画，落地后才开放操作；踩到关尾河岸台后小羊会自动从台子跳上对岸陆地，落地站稳后再弹出过关弹窗。
- 第 8 关能量条教学：小羊从陆地跳上第一个台子后，暂停操作并在右侧能量条旁显示“点击右侧能量条 →”的指引（能量条高亮脉动）；玩家点击能量条后弹出说明弹窗：“小羊获得的积分会转换为能量值 / 能量值充满后，会出现金色台子 / 金色台子可以获得神秘道具”，点“知道了”后继续游戏。只触发一次，记录在 `PlayerSaveData.energyTutorialShown`；若该关 `energyMax = 0` 则不触发。主界面只显示当前关卡，不显示总关卡数；游戏内 HUD 在左上角竖排显示分数、最高分、“第 X 关”、本关已跳过的台子数（`跳过 N 台`）、连击和增益状态，字体统一为奶白色（`GameUI.CreamText`，带深色阴影），不显示总关卡数。第一次遇到金色台子时弹出说明弹窗（“右侧能量值充满后，下个台子会出现金色台子 / 金色台子可以获得神秘道具”），只弹一次，记录在 `PlayerSaveData.goldTutorialShown`。
- 过关流程：踩到本关关尾河岸台后弹出“是否继续游戏”弹窗，标题为“恭喜你帮助小羊成功来到河对岸”。选择“继续游戏”时分数从 0 重新开始计算（不跨关累加），道具栏和增益状态在每关开始时全部清空，并重新赠送 1 个复活道具放在第一格，从下一关的关首河岸台（岸边起点）重新起跳；选择“退出主界面”回到主界面，当前关卡进度已保存（`PlayerSaveData.currentLevel`），再点击开始游戏会从当前关卡的岸边起点开始。通关最后一关（第 888 关，894 块台子）后不再重置回第 1 关：进度保持并保存为最后一关，弹窗选“继续游戏”会从最后一关岸边起点重新开始，可以反复无限游玩最后一关；选“退出主界面”后再开始也从最后一关岸边起点开始。
- 道具栏：界面下方 3 个道具框；每局游戏开始赠送 1 个复活道具，放在第一格。使用下方道具需要观看激励视频广告，完整播放后才消耗道具并生效；广告关闭/加载失败/未播放完成时不消耗道具、不生效；广告未就绪时道具不可用。
- 金台：落地后过滤掉当前已有的道具，从 `ItemConfig` 道具池随机取 1 个放入道具框（包括固定金色的台子，奖励同样是随机道具）；没有空位则跳过。获得时屏幕中上方飘出“恭喜获得神秘道具”并渐隐，道具图标从金色台子里冒出、沿弧线飞进对应道具格，到达后格子才显示该道具（`GameUI.PlayItemGain`）。
- 道具效果：复活（坠落时使用，回到上一个成功平台并保留分数/步数/增益）、100%跳跃（立刻跳到下一个平台中心）、限时积分翻倍、步数积分翻倍（HUD 展示剩余倒计时/剩余步数）。
- 调试：Unity 编辑器里右上角音乐 / 音效开关下方有红色“必中”按钮，点击后不消耗道具、不看广告直接跳到下一个台子中心点（`#if UNITY_EDITOR`，微信小游戏等其他平台不编译进去）。
- 死亡：有复活道具时可立即复活；没有则只能结算。

## 目录

```
Assets/
  Scenes/
    Hall.unity              主界面场景（现在已有的主界面功能）
    Barrier.unity           游戏场景（现在游戏中的完整玩法）
  Animator/
    SheepBlink.anim         小羊眨眼动作（睁眼 → 闭眼 → 睁眼，关键帧切换 SpriteRenderer.sprite）
    SheepBlink.controller   眨眼状态机（Idle / Blink，Blink 触发器）
    PlatformDrop.anim       台子加速下落动作（落水即静止，关键帧事件 OnDropImpact）
    PlatformDrop.controller 台子下落状态机（默认播放 PlatformDrop）
  Effects/
    Textures/               特效贴图（Ring / Glow / Sparkle / SoftShadow）
    Materials/              特效材质（EffectWhite / EffectGold）
    Meshes/                 球体网格（水珠、火花）
    Resources/Shaders/      台子与河水着色器（Resources.Load("Shaders/...") 仍按原名加载）
  Prefab/Effects/
    WaterSplashEffect.prefab     落水水花预制体
    CenterHitEffect.prefab       中心命中光环 + 火花预制体
    GoldLightEffect.prefab       金色台子光晕 + 星光 + 粒子 + 点光源预制体
    RiverBankEffect.prefab       河岸陆地（hay/grass 平铺 + 泡沫岸线过渡）+ 芦苇/荷叶/鹅卵石预制体
  Sticker/                  全部贴图：bg / title / start / sheep_open_eye / sheep_close_eye / item/ / pf/，
                            以及 river（河流）、grass（青草陆地）、hay（干草陆地）
  Script/
    Core/
      GameBootstrap.cs      场景兜底启动
      GameManager.cs        主流程、输入、跳跃判定、计分、死亡/复活/结算；Hall / Barrier 场景切换
      AssetLibrary.cs       Sticker / Animator / Prefab / Effects 资源索引（Resources/Config/AssetLibrary.asset）
      Data/
        ConstConfig.cs      常量配置类（python tool.py config 按 ConstConfig.xlsx 自动生成，不要手改）
        GameConfig.cs       BarrierConfig / PlatformConfig / ItemConfig / BuffConfig 与加载校验
        PlayerDataStore.cs  yueguang_player_data 本地存档、版本迁移
      System/
        AudioService.cs     背景音乐与音效、音乐 / 音效开关
        WeChatPlatform.cs   微信小游戏平台适配
        AdService.cs        激励视频中间层（adEnabled 开关，默认模拟广告）
    Animation/              动作脚本
      ChargeAction.cs / TurnAction.cs / JumpAction.cs / FallAction.cs / PlatformPopAction.cs
      PlatformDropAction.cs 台子下落（改了下落高度/时长配置或缺少动画资源时的代码兜底）
      BlinkAction.cs        眨眼计时并触发 SheepBlink.controller 的 Blink
      GrassEatAction.cs / PunchScaleAction.cs / UiRaisePressEffect.cs
    Effects/                特效脚本
      WaterSplashEffect.cs  落水水波扩散（3 圈光环）+ 水珠四溅（14 颗）
      CenterHitEffect.cs / GoldLightEffect.cs / RiverBankEffect.cs
      PawnShadowEffect.cs / ScorePopEffect.cs / FloatingTextEffect.cs / ItemFlyEffect.cs
    Entity/                 实体单位
      PlatformData.cs       平台数据 + 台子外观（DropOffset / Visual 层级、配置贴图、水线、中心判定圆）
      PlayerPiece.cs        棋子实体：小绵羊模型、逻辑位置、姿态部件（Facing / Visual / Spin）
      RiverWater.cs         河面
      SceneLand.cs          关卡地形：用 Sticker/river 沿起点→终点铺河道，河道贴图循环滚动 + 水面水波漂流扩散（流动感），长度随步数延伸
      PlatformGenerator.cs  平台池预生成、方向/距离/偏移/避免重叠；画面只保留上一个/当前/下一个三块台子
      GrassTuft.cs          台子中心的一捆小青草（起始台没有）
      BuffSystem.cs         道具栏（3 格）与 BuffType 定义
      GameUI.cs             浅色极简 HUD、下方三个道具框、死亡/结算/暂停/主界面
    Tool/
      Ease.cs / PlatformShape.cs / IsoFactory.cs / SpriteFactory.cs / UiFactory.cs / ComboStyle.cs
Assets/Resources/
  Config/ConstConfig.json  全局数值与等距表现参数
  Config/BarrierConfig.json 分段难度
  Config/PlatformConfig.json 台子池（PhotoPath / Typ / Radius 中心半径 / Length 边长或半径 / Angle 摆放角度）
  Config/ItemConfig.json     道具池（Id、Desc、PhotoPath 图标、BuffId）
  Config/BuffConfig.json     增益效果（Id、Name、Type、Value、Desc）
  Config/PlatformArtMeta.json 台子贴图实测顶面中心 / 宽度（tool.py art --write-meta 生成）
  Config/AssetLibrary.asset  Sticker / Animator / Prefab / Effects 资源索引（编辑器自动生成）
  Audio/                    背景音乐与音效（资源名由 ConstConfig 的 bgmPath 等配置）
  Fonts/                    随包中文字体
```

## 工具脚本

配置表导入、台子贴图检查、字体生成都通过项目根目录的 `tool.py` 运行（依赖 `pip install openpyxl pillow fonttools`）：

| 命令 | 作用 |
| --- | --- |
| `python tool.py config` | Excel 配置表 → `Assets/Resources/Config/*.json` 和 `Assets/Game/Data/ConstConfig.cs` |
| `python tool.py art` | 检查台子贴图是否符合《台子出图规范.md》（只读），可加资源名只查一张，如 `python tool.py art pf/pf_2_6` |
| `python tool.py art --write-meta` | 检查并写入 `PlatformArtMeta.json`（贴图实测顶面中心、宽度、裁剪框） |
| `python tool.py font` | 生成随包中文字体 `Assets/Resources/Fonts/GameFont.otf` |
| `python tool.py all` | 依次执行 config、art --write-meta、font，改完表或换了贴图后跑这一条 |

每个子命令的参数用 `python tool.py <子命令> -h` 查看。实现分别在 `tools/excel_import.py`、`tools/check_platform_art.py`、`tools/build_font.py`。

## 配置

数值源头是 `Excel/` 下的五张表：`ConstConfig.xlsx`（键值表，对应 `ConstConfig`）、`BarrierConfig.xlsx`（关卡配置与难度）、`PlatformConfig.xlsx`（台子资源池）、`ItemConfig.xlsx`（道具池）、`BuffConfig.xlsx`（增益效果）。改完 Excel 后在项目根目录运行 `python tool.py config`，会重新生成 `Assets/Resources/Config/*.json`（`ConstConfig.json` 为单对象，其余四张表为 `{"items":[...]}`），重新 Play 即可生效。

ConstConfig 是常量配置的唯一来源：每行 `Key`（字段名）/ `Val`（值）/ `Type`（`int` / `float` / `bool` / `string`）/ `Desc`（说明）。`python tool.py config` 按这张表生成 `Resources/Config/ConstConfig.json` 和 `Assets/Game/Data/ConstConfig.cs`（自动生成，不要手改），代码里通过 `GameManager.Config.xxx` 读取。新增常量只需要在表里加一行再运行脚本。值和 Type 不匹配时脚本会报错。

- `ConstConfig`：平台池数量、道具栏格子数 `itemSlotCount`、金台尺寸/概率、计分与积分翻倍最大叠加层数 `scoreDoubleMaxStacks`、三种台子形状出现概率 `circlePlatformProbability` / `squarePlatformProbability` / `trianglePlatformProbability`（先按这三项概率选出形状，再在该形状的 `PlatformConfig` 里按 `Weight` 抽取；概率不需要严格相加为 1，抽取时会按有可用配置的形状归一化；没有 `Weight > 0` 配置的形状不参与抽取；三项全为 0 时可用形状等概率）、方向权重、跳跃距离与偏移、台子最小边缘间隙 `platformMinDistance`（世界单位，1 = 100 设计像素；相邻台子中心距离在 `[max(jumpDistanceMin, 两台外接半径之和 + 该间隙), jumpDistanceMax]` 内均匀随机）、开始台尺寸倍率 `startPlatformScale`、缺省台子半径、棋子大小 `pawnScale` / 资源路径 `pawnResourcePath`、镜头、模拟广告等。
- 通关规则：`PlatformGenerator` 每次只生成当前关卡的台子，共 `pfTotalNum` 块（关首河岸台 + 普通台子 + 关尾河岸台）。走到关尾河岸台时本关完成并弹出“是否继续游戏”弹窗；选择继续则从下一关的关首河岸台重新开始，选择退出则回到主界面并从当前关卡（下一关）重新开始。通关最后一关后提示“恭喜通关！”并进入结算。
- 棋子配置：`pawnScale` 控制棋子整体大小（同时作用于 3D 棋子和贴图棋子）；`pawnResourcePath` 填 `Sticker` 下的贴图名（如 `sheep_open_eye`），生成棋子时优先使用该贴图并自动面向相机，为空或找不到资源时回退到内置 3D 棋子。
- `cameraOrthoSize` / `cameraOffsetX/Y/Z` / `cameraLookUp`：等距相机大小与跟随目标（镜头始终保持在当前台与下一块台子的中间，平滑过渡）。
- `groundY` / `pawnScale`：河流水面高度（台身低于该高度的部分没入水中，透过半透明水面可见并带水色和轻微晃动；棋子坠落时落入水中）、棋子大小。水面效果参数（颜色、透明度、流向、浪高、白沫）在 `Assets/Effects/Resources/Shaders/RiverWater.shader` 的 Properties 默认值里调整。
- `lightEulerX/Y` / `lightIntensity` / `shadowStrength`：主光方向、亮度和阴影强度。
- `BarrierConfig`（关卡制，每行一关）：
  - `Id` 关卡号（唯一）；`pfTotalNum` 本关总台子数量（≥2，含关首河岸台与关尾河岸台）。每关独立生成 `pfTotalNum` 块台子，关首为起点河岸台、关尾为终点河岸台。
  - 每关第一块和最后一块台子为河岸台：固定正方形（菱形摆放）、按 `startPlatformScale` 放大、不缩小、不变金色，并带河岸效果（见 `Script/Effects/RiverBankEffect.cs`：陆地用 `Sticker/hay`、`Sticker/grass` 平铺，岸线波浪形错位并用 `SpriteFactory.ShoreFoam` 泡沫带柔和过渡；芦苇/石头/荷叶用 `BankReeds/BankStone/BankLilyPad` 程序化贴图）。河岸台陆地一侧整片铺成陆地（延伸到屏幕外），没有河流；只有水岸线另一侧才是河面。起点（关首）岸边是干草陆地，终点（关尾）岸边是青草陆地。
  - 普通台子生成时一律是普通台子，不按概率出金色台子；能量条充满后，下一个出现的普通台子由 `PlatformGenerator.Advance(true)` 原地转换为金色台子。台子按 `shrinkProbability`（0~1）判定本次是否缩小，若缩小则直接在 `[scaleReduceMin, scaleReduceMax]` 中随机一个值作为这块台子的缩小比例（不跨台子累加）。未触发缩小则使用原尺寸。
  - `energyMax`：本关能量条上限（≥0；填 0 表示关闭能量条功能，不显示能量条、不会产生金色台子），小羊每次得分（`CalculateScore` 的最终加分）都会为能量条充能，充满后下一个出现的普通台子变金色并保持满能量条直到落到该金色台子上；下一个台子是终点河岸台时不出现金色台子。能量条特效随当前能量比例增强（`GameUI.UpdateEnergyVisuals`）。
  - `外接半径 = 配置外接半径 × (1 - 本台缩小比例)`（配置外接半径由 `Typ + Length` 推导，缩小比例上限 0.9），并保证外直径不小于 `normalPlatformMinSize`；`Length` 与 `Radius` 按同一比例缩放。内半径按相同缩放比例随外半径缩放，保证中心判定圆不超过台面。
- `PlatformConfig`：生成台子时先按 `ConstConfig` 的 `circlePlatformProbability` / `squarePlatformProbability` / `trianglePlatformProbability` 选出形状，再在该形状的配置（`Typ` 相同）里按 `Weight` 权重抽取；`Weight = 0` 的配置不会被抽到。`Typ` 1 圆形 / 2 正方形 / 3 等边三角形；`PhotoPath` 是 `Sticker` 下的贴图路径（如 `pf/pf_1_1`，经 `AssetLibrary` 索引）；`Radius` 是顶部台面中心判定圆半径（超过台面内切圆时截断并打警告）；`Length` 圆形为半径、正方形 / 等边三角形为边长；`Angle` 是摆放角度（度），即台面的边与 x 轴的夹角（x 轴为屏幕水平方向，从台面上方看逆时针为正，边按逆时针方向计），圆形忽略。正方形 `Angle=0` 边与屏幕水平、`Angle=45` 呈菱形；等边三角形 `Angle=0` 底边水平尖朝上，`Angle=60`（等价 180 / 300）顶边水平尖朝下（与现有三角形资源图一致）。贴图按台面的屏幕投影宽度缩放。
- 台子外观统一使用资源贴图展示：普通台子使用 `PlatformConfig.PhotoPath` 指定的贴图，金色台子使用 `goldPlatformPath` 指定的贴图，不再生成 3D 叠层台身；贴图缺失时用程序化圆形贴图兜底。所有台子贴图统一按项目根目录《台子出图规范.md》出图（画布 1152×2048、顶面中心 (576, 900)、顶面宽 691 像素），代码按规范计算轴心和缩放，新资源不需要改代码；用 `python tool.py art` 检查贴图是否合规；出图允许的几像素误差由 `python tool.py art --write-meta` 矫正：它把每张图实测的顶面中心和宽度写进 `Resources/Config/PlatformArtMeta.json`，游戏按实测值对齐，保证落点判定圆心（棋子站立点）正好在贴图顶面中心。新增或替换台子贴图后要重新运行一次。现有旧图暂由 `SpriteFactory.LegacyMeta` 兼容，重出后删除对应行。金色台子形状由 `goldPlatformTyp` / `goldPlatformAngle` 配置（默认正方形、45°），尺寸固定为 `goldPlatformFixedSize`（外接圆直径，不受缩小比例影响），并保留金色点光源呼吸光。
- 台子出场表现：起始台沿用 `platformPopTime` 弹出动画；之后每个“下一个台子”出现时按 `platformDropTime` 从 `platformDropHeight` 高处加速落下，落水瞬间调用 `RiverWater.AddImpact` 触发局部水浪翻滚与白沫（强度 `waterImpactStrength`，0 关闭），并在水面播放 `WaterSplashEffect` 的扩散波纹与水珠。
- `ItemConfig`：`Id`、`Desc`、`PhotoPath`（`Sticker` 下的图标路径，如 `item/item_1`，显示在道具格和获得道具飞行动画里；加载时裁掉底部 6% 的水印区域，见 `SpriteFactory.ItemIconBottomCut`）、`BuffId`（对应 `BuffConfig.Id`）。
- `BuffConfig`：`Id`、`Name`、`Type`（1 复活 / 2 百分百跳跃 / 3 限时积分翻倍 / 4 步数积分翻倍）、`Value`（限时秒数 / 步数）、`Desc`。

> `tools/excel_import.py` 的原始数组 JSON 与生成的 C# / ConstKey 会输出到 `Generated/`（在 `Assets` 外，不参与 Unity 编译，仅供查看）；游戏运行时读取的是 `Assets/Resources/Config/` 下按 `ConfigLoader` 格式生成的 JSON。

## 字体

界面文字统一使用随包字体 `Assets/Resources/Fonts/GameFont.otf`。WebGL / 微信小游戏读不到手机的系统字体，微信系统字体在开发者工具和 iOS 18 上也不可用，所以不依赖它们。这个字体是思源黑体（Noto Sans SC，SIL OFL 1.1 授权，见 `tools/fonts/OFL.txt`）的子集，只保留游戏代码和配置表里用到的字、3755 个一级常用汉字和常用标点，大约 0.8MB。

改了界面文字或配置表后，如果出现方框，在项目根目录运行 `python tool.py font` 重新生成（依赖 `pip install fonttools openpyxl`）。源字体放在 `tools/fonts/NotoSansSC-Regular.otf`，不在 Assets 下，不会打进包里。

## 音频

音频放在 `Assets/Resources/Audio/` 下，文件名（不带扩展名）由 ConstConfig 配置：

| 配置 | 默认资源名 | 播放时机 |
| --- | --- | --- |
| `bgmPath` | `bgm` | 背景音乐，循环播放 |
| `chargeSfxPath` | `sfx_charge` | 按下屏幕开始蓄力；松手或取消蓄力时停止 |
| `jumpSfxPath` | `sfx_jump` | 起跳（含 100% 跳跃道具） |
| `scoreSfxPath` | `sfx_score` | 普通落地得分 |
| `centerScoreSfxPath` | `sfx_center` | 跳到中心圈得分 |
| `deathSfxPath` | `sfx_death` | 死亡（没跳上台子、开始坠落时） |

`bgmVolume` / `sfxVolume` 为音量（0~1）。资源名为空或找不到文件时不播放，只打一次日志。界面右上角（微信胶囊按钮下方）有“音乐”“音效”两个开关，状态保存在玩家存档 `musicEnabled` / `sfxEnabled` 字段，默认都开。

## 广告接入

广告模式由 `ConstConfig.adEnabled`（ConstConfig 表的 `adEnabled`）控制：

- `false`：走**模拟广告流程**（`AdService.SimulateAd`，默认 1.6 秒进度条，`adSimulateSeconds` 可调，`adSimulateFail=true` 可模拟失败）；同样完整看完模拟广告才发放奖励。
- `true`：走**真实激励视频广告流程**（`AdService.Provider`）。微信小游戏下 `WeChatPlatform.Init` 在 `WX.InitSDK` 成功后自动注册 `WeChatRewardedAdProvider`，广告位 ID 取 `ConstConfig.rewardedAdUnitId`（在 `Excel/ConstConfig.xlsx` 填写后运行 `python tool.py config`）。

真实广告封装（`Core/System/WeChatRewardedAdProvider.cs`）：

- 启动时预加载广告；每次广告结束/失败/超时后自动清理状态并延迟重新加载。
- 只有 `OnClose` 回调中 `isEnded == true`（完整观看）才回调 `true` 发放奖励。
- 中途退出、加载失败、展示失败、`OnError`、加载/展示/播放超时，一律回调 `false`，不消耗道具、不复活，也不会卡在等待状态。
- `AdService` 外层还有兜底超时和“回调只触发一次”保护；Provider 未注册 / 未就绪 / 抛异常时直接失败返回。
- 死亡面板显示期间若广告稍后就绪，会自动刷新一次让复活按钮变为可用。

接口只有：

```csharp
bool IsReady(string placement);                 // placement: "item" / "revive"
void Show(string placement, Action<bool> onComplete); // 完整播放才回调 true，异常/中途退出回调 false
```

游戏逻辑只会在 `IsReady == true` 时允许播放；道具使用与复活按钮都会先检查广告是否就绪，未就绪时按钮置灰或提示，且不会消耗道具。

## 数据

- Key：`yueguang_player_data`
- 字段：`dataVersion`、`bestScore`、`musicEnabled`、`sfxEnabled`（音乐 / 音效开关，切换时立即写入）
- 启动读取；版本不一致时保留最高分并升级版本；损坏则重置。
- 只在结算时、本局分数超过历史最高分才写入；写入失败仅打日志。

## 判定说明

- 生成、跳跃、碰撞全部在二维逻辑平面计算；渲染时通过 `IsoWorld.ToWorld` 旋转到等距 3D 世界。
- 落点使用棋子中心点判定，正好压到台面边缘也算落上（`<=`）。
- 圆形：`|p| <= Length`；正方形 / 等边三角形：按 `Length`（边长）与 `Angle` 生成顶点（外接半径分别为 `Length/√2`、`Length/√3`），做凸多边形半平面判定。
- 中心区域为以台面中心为圆心、半径 `Radius_Small`（按台子缩放比例换算后）的圆。
- 台子顶面统一在逻辑高度 `y = 0`，棋子和所有落点都在该平面；台身向下叠层。

## 其他

- 连击上限 `comboMaxLimit` 同时限制层数与倍率；非中心落地清空连击。
- 步数翻倍 / 限时翻倍可叠加，得分倍率为 `2^层数`，最大叠加层数由 `scoreDoubleMaxStacks` 配置。
- 道具栏格子数量由 `itemSlotCount` 配置（默认 3，最多 6），单局临时数据不持久化；使用道具需先完整观看激励视频广告（`AdService` placement：`item` / `revive`），广告完成后立刻生效并消耗道具，广告失败则保留道具。复活道具在死亡面板使用，点击道具框只提示。
- 坠落时按策划案清空连击；使用复活道具只回到上一个成功平台，分数、步数、增益保持不变，复活流程不额外重置连击。
