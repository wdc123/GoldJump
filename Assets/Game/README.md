# 跃光 · 实现说明

按 `能跳多远.txt` 策划案实现的单指蓄力跳跃小游戏，表现参考 `Assets/Resources/UI/demo.jpg`：等距 3D 视角、浅灰背景、叠层方块台子、深色棋子、左上分数、右上胶囊按钮、左下分享按钮。

工程内没有预制体依赖：打开 `Assets/Scenes/SampleScene.unity` 直接 Play 即可，`GameBootstrap` 会在运行时自动搭建等距相机、灯光、阴影、平台、棋子和全部 UI。

建议在 Game 视图使用竖屏分辨率（如 1080×1920）预览；横屏预览时相机会自动拉近。

## 操作

- 长按屏幕：棋子压扁蓄力，底部细进度条增长。
- 松手：棋子自动朝“下一块平台”的方向抛物线起跳，蓄力决定跳跃距离。
- 二维逻辑中的“向右/向上”会分别投影到等距画面的右上 / 左上，和 demo 的平台分布一致。
- 落点完全离开下一块平台且没有踩回当前平台：坠落死亡。
- 落在平台中心区域（`PlatformConfig.Radius` 定义的中心圆内）：中心命中特效 + 连击 +1，加分。脚底光效和头顶飘字按连击数依次为绿、蓝、紫、金、橙、红（第 6 次及以上为红），连击越高，光环圈数、火花数量、字号越大（`Tool/ComboStyle.cs`，强度按 `comboMaxLimit` 归一化）。
- 台子的中心点（中心判定圆、小青草、小羊站立点和起跳瞄准点）自动放在视觉中心，不需要配置：草从台面往上长，草根沿朝镜头方向挪 `(草高 × 0.25) / tan(相机俯角)`，让草丛下方 1/4 处在画面上正好落在台面几何中心（`GrassTuft.RootOffset` / `VisualAnchorRatio`，草高 = 2 × `PlatformConfig.Radius`，俯角由 `cameraOffsetX/Y/Z` 决定）。台面形状判定和贴图位置仍以几何中心为准。
- 关卡制：`BarrierConfig` 每行是一关（`Id` 关卡号、`pfTotalNum` 本关总台子数量）；每关独立从关首河岸台起跳、到关尾河岸台结束。每关第一块和最后一块台子是河岸台：固定为放大的正方形、不缩小、不会变金色；岸边只有陆地没有河流（关首河岸台陆地铺在台子后方、关尾河岸台陆地铺在台子前方，一直延伸到屏幕外），水岸线外才是河面；起点岸边为干枯发黄的草地，终点岸边为茂密翠绿的青草地，并带白沫、沙滩、芦苇蒲棒、荷叶、鹅卵石（`Action/RiverBankEffect.cs`）。每关按 `scaleReduceMin/Max`、`shrinkProbability`、`energyMax` 控制难度与能量条上限，后续关卡逐关变难。关卡表里不再有固定/概率金色台子字段。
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
Assets/Game/
  GameBootstrap.cs          运行时自动启动
  GameManager.cs            主流程、输入、跳跃判定、计分、死亡/复活/结算
  Data/
    ConstConfig.cs          常量配置类（python tool.py config 按 ConstConfig.xlsx 自动生成，不要手改）
    GameConfig.cs           BarrierConfig / PlatformConfig / ItemConfig / BuffConfig 与加载校验
    PlayerDataStore.cs      yueguang_player_data 本地存档、版本迁移
  Unit/                     实体单位（只放实体，动作和特效放 Action/）
    PlatformData.cs         平台数据 + 台子外观（配置贴图、水线、中心判定圆）
    PlayerPiece.cs          棋子实体：小绵羊模型、逻辑位置、姿态部件（Facing / Visual / Spin）
    RiverWater.cs           河面
    GrassTuft.cs            台子中心的一捆小青草（起始台没有）
    PlatformGenerator.cs    平台池预生成、方向/距离/偏移/避免重叠；画面只保留上一个/当前/下一个三块台子
    BuffSystem.cs           道具栏（3 格）与 BuffType 定义
    AdService.cs            激励视频中间层（adEnabled 开关，默认模拟广告）
    GameUI.cs               浅色极简 HUD、下方三个道具框、死亡/结算/暂停/开始界面
  Action/                   动作与特效（与 Unit 同级）
    ChargeAction.cs         蓄力压扁
    TurnAction.cs           转向下一块台子
    JumpAction.cs           抛物线跳跃（不翻滚：上升抬头、下落低头；贴图棋子在屏幕平面内倾斜并略微拉长）
    FallAction.cs           坠落、落水半身没入
    PawnShadowEffect.cs     棋子影子（台面 / 河面）
    PlatformPopAction.cs    台子弹出（起始台）
    PlatformDropAction.cs   下一个台子从天而降 + 落水回弹
    WaterSplashEffect.cs    台子落水水花（扩散白沫光环 + 水珠）
    GoldLightEffect.cs      金色台子光晕 + 扩散光环 + 闪烁星光 + 上升粒子 + 点光源
    RiverBankEffect.cs      河岸台效果（岸边草坡沙滩、芦苇蒲棒、荷叶、鹅卵石）
    CenterHitEffect.cs      中心命中光环 + 火花
    BlinkAction.cs          贴图棋子站在台上时定时眨眼
    GrassEatAction.cs       跳到中心时小青草被吃掉
    ScorePopEffect.cs       加分飘字（棋子头顶 +N，中心命中金黄色、普通白色）
    FloatingTextEffect.cs   屏幕飘字（恭喜获得神秘道具）
    ItemFlyEffect.cs        道具从金色台子飞进道具格
    PunchScaleAction.cs     道具格弹一下
    UiRaisePressEffect.cs   UI 按钮按压凸起效果（主界面开始按钮）
  System/                   非实体的系统服务
    AudioService.cs         背景音乐与音效、音乐 / 音效开关
  Tool/
    Ease.cs                 缓动曲线
    PlatformShape.cs        圆形 / 正方形 / 等边三角形落点判定（二维逻辑）
    IsoFactory.cs           二维逻辑坐标到等距 3D 的映射、材质、几何体
    SpriteFactory.cs        配置台子贴图加载/裁切、中心命中光环等程序化贴图
    UiFactory.cs            运行时 UGUI 工具
Assets/Resources/
  Config/ConstConfig.json  全局数值与等距表现参数
  Config/BarrierConfig.json 分段难度
  Config/PlatformConfig.json 台子池（PhotoPath / Typ / Radius 中心半径 / Length 边长或半径 / Angle 摆放角度）
  Config/ItemConfig.json     道具池（Id、Desc、PhotoPath 图标、BuffId）
  Config/BuffConfig.json     增益效果（Id、Name、Type、Value、Desc）
  Config/PlatformArtMeta.json 台子贴图实测顶面中心 / 宽度（tool.py art --write-meta 生成）
  UI/demo.jpg               表现参考图
  UI/title.png              主界面标题图“小羊过河”（缺失时用文字标题）
  UI/sheep_open_eye.png     棋子贴图（ConstConfig.pawnResourcePath = sheep_open_eye；轴心在底边中点，脚底踩在台面上；原图脸朝左，按下一个台子在屏幕左/右自动左右翻转；为空时用内置 3D 小绵羊）
  UI/sheep_close_eye.png    眨眼闭眼图（pawnBlinkResourcePath，和睁眼图同尺寸对齐；站在台上每隔 pawnBlinkIntervalMin~Max 秒闭眼 pawnBlinkTime 秒，BlinkAction）
  UI/pf/                    台子贴图（PlatformConfig.PhotoPath / goldPlatformPath，如 pf/pf_1_1、pf/pf_gold）
  UI/item/                  道具图标（ItemConfig.PhotoPath，如 item/item_1）
  Audio/                    背景音乐与音效（资源名由 ConstConfig 的 bgmPath 等配置）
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
- 棋子配置：`pawnScale` 控制棋子整体大小（同时作用于 3D 棋子和贴图棋子）；`pawnResourcePath` 填 `Resources/UI` 下的贴图名（如 `pawn_1`，也可写完整 `UI/pawn_1`），生成棋子时优先使用该贴图并自动面向相机，为空或找不到资源时回退到内置 3D 棋子。
- `cameraOrthoSize` / `cameraOffsetX/Y/Z` / `cameraLookUp`：等距相机大小与跟随目标（镜头始终保持在当前台与下一块台子的中间，平滑过渡）。
- `groundY` / `pawnScale`：河流水面高度（台身低于该高度的部分没入水中，透过半透明水面可见并带水色和轻微晃动；棋子坠落时落入水中）、棋子大小。水面效果参数（颜色、透明度、流向、浪高、白沫）在 `Assets/Resources/Shaders/RiverWater.shader` 的 Properties 默认值里调整。
- `lightEulerX/Y` / `lightIntensity` / `shadowStrength`：主光方向、亮度和阴影强度。
- `BarrierConfig`（关卡制，每行一关）：
  - `Id` 关卡号（唯一）；`pfTotalNum` 本关总台子数量（≥2，含关首河岸台与关尾河岸台）。每关独立生成 `pfTotalNum` 块台子，关首为起点河岸台、关尾为终点河岸台。
  - 每关第一块和最后一块台子为河岸台：固定正方形（菱形摆放）、按 `startPlatformScale` 放大、不缩小、不变金色，并带河岸效果（见 `Action/RiverBankEffect.cs` 与 `SpriteFactory` 里的 `BankLandDry/BankLandLush/BankReeds/BankStone/BankLilyPad` 程序化贴图）。河岸台陆地一侧整片铺成陆地（延伸到屏幕外），没有河流；只有水岸线另一侧才是河面。起点（关首）岸边是干枯草地，终点（关尾）岸边是茂密青草地。
  - 普通台子生成时一律是普通台子，不按概率出金色台子；能量条充满后，下一个出现的普通台子由 `PlatformGenerator.Advance(true)` 原地转换为金色台子。台子按 `shrinkProbability`（0~1）判定本次是否缩小，若缩小则直接在 `[scaleReduceMin, scaleReduceMax]` 中随机一个值作为这块台子的缩小比例（不跨台子累加）。未触发缩小则使用原尺寸。
  - `energyMax`：本关能量条上限（≥0；填 0 表示关闭能量条功能，不显示能量条、不会产生金色台子），小羊每次得分（`CalculateScore` 的最终加分）都会为能量条充能，充满后下一个出现的普通台子变金色并保持满能量条直到落到该金色台子上；下一个台子是终点河岸台时不出现金色台子。能量条特效随当前能量比例增强（`GameUI.UpdateEnergyVisuals`）。
  - `外接半径 = 配置外接半径 × (1 - 本台缩小比例)`（配置外接半径由 `Typ + Length` 推导，缩小比例上限 0.9），并保证外直径不小于 `normalPlatformMinSize`；`Length` 与 `Radius` 按同一比例缩放。内半径按相同缩放比例随外半径缩放，保证中心判定圆不超过台面。
- `PlatformConfig`：生成台子时先按 `ConstConfig` 的 `circlePlatformProbability` / `squarePlatformProbability` / `trianglePlatformProbability` 选出形状，再在该形状的配置（`Typ` 相同）里按 `Weight` 权重抽取；`Weight = 0` 的配置不会被抽到。`Typ` 1 圆形 / 2 正方形 / 3 等边三角形；`PhotoPath` 是 `Resources/UI` 下的贴图路径（如 `pf/pf_1_1`）；`Radius` 是顶部台面中心判定圆半径（超过台面内切圆时截断并打警告）；`Length` 圆形为半径、正方形 / 等边三角形为边长；`Angle` 是摆放角度（度），即台面的边与 x 轴的夹角（x 轴为屏幕水平方向，从台面上方看逆时针为正，边按逆时针方向计），圆形忽略。正方形 `Angle=0` 边与屏幕水平、`Angle=45` 呈菱形；等边三角形 `Angle=0` 底边水平尖朝上，`Angle=60`（等价 180 / 300）顶边水平尖朝下（与现有三角形资源图一致）。贴图按台面的屏幕投影宽度缩放。
- 台子外观统一使用资源贴图展示：普通台子使用 `PlatformConfig.PhotoPath` 指定的贴图，金色台子使用 `goldPlatformPath` 指定的贴图，不再生成 3D 叠层台身；贴图缺失时用程序化圆形贴图兜底。所有台子贴图统一按项目根目录《台子出图规范.md》出图（画布 1152×2048、顶面中心 (576, 900)、顶面宽 691 像素），代码按规范计算轴心和缩放，新资源不需要改代码；用 `python tool.py art` 检查贴图是否合规；出图允许的几像素误差由 `python tool.py art --write-meta` 矫正：它把每张图实测的顶面中心和宽度写进 `Resources/Config/PlatformArtMeta.json`，游戏按实测值对齐，保证落点判定圆心（棋子站立点）正好在贴图顶面中心。新增或替换台子贴图后要重新运行一次。现有旧图暂由 `SpriteFactory.LegacyMeta` 兼容，重出后删除对应行。金色台子形状由 `goldPlatformTyp` / `goldPlatformAngle` 配置（默认正方形、45°），尺寸固定为 `goldPlatformFixedSize`（外接圆直径，不受缩小比例影响），并保留金色点光源呼吸光。
- 台子出场表现：起始台沿用 `platformPopTime` 弹出动画；之后每个“下一个台子”出现时按 `platformDropTime` 从 `platformDropHeight` 高处加速落下，落水瞬间调用 `RiverWater.AddImpact` 触发局部水浪翻滚与白沫（强度 `waterImpactStrength`，0 关闭），并在水面播放 `WaterSplashEffect` 的扩散波纹与水珠。
- `ItemConfig`：`Id`、`Desc`、`PhotoPath`（`Resources/UI` 下的图标路径，如 `item/item_1`，显示在道具格和获得道具飞行动画里；加载时裁掉底部 6% 的水印区域，见 `SpriteFactory.ItemIconBottomCut`）、`BuffId`（对应 `BuffConfig.Id`）。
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

广告总开关是 `ConstConfig.adEnabled`（ConstConfig 表的 `adEnabled`）：`true` 时使用道具 / 复活要先完整看完激励视频才发放奖励；`false` 时不播放广告，点击后直接发放，界面文案也不再提广告。

开关打开时，默认使用 `AdService` 内的模拟激励视频（1.6 秒，可在 `ConstConfig.adSimulateSeconds` 调整；`adSimulateFail=true` 可模拟播放失败）。

真实接入微信小游戏激励视频时，实现 `IRewardedAdProvider` 并赋值：

```csharp
AdService.Provider = new MyWechatRewardedAdProvider();
```

接口只有：

```csharp
bool IsReady(string placement);                 // placement: "item" / "revive"
void Show(string placement, Action<bool> onComplete); // 完整播放才回调 true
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
