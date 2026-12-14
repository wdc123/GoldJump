# 跃光 · 实现说明

按 `能跳多远.txt` 策划案实现的单指蓄力跳跃小游戏，表现参考 `Assets/Resources/UI/demo.jpg`：等距 3D 视角、浅灰背景、叠层方块台子、深色棋子、左上分数、右上胶囊按钮、左下分享按钮。

工程内没有预制体依赖：打开 `Assets/Scenes/SampleScene.unity` 直接 Play 即可，`GameBootstrap` 会在运行时自动搭建等距相机、灯光、阴影、平台、棋子和全部 UI。

建议在 Game 视图使用竖屏分辨率（如 1080×1920）预览；横屏预览时相机会自动拉近。

## 操作

- 长按屏幕：棋子压扁蓄力，底部细进度条增长。
- 松手：棋子自动朝“下一块平台”的方向抛物线起跳，蓄力决定跳跃距离。
- 二维逻辑中的“向右/向上”会分别投影到等距画面的右上 / 左上，和 demo 的平台分布一致。
- 落点完全离开下一块平台且没有踩回当前平台：坠落死亡。
- 落在平台中心区域：中心命中特效 + 连击 +1，加分。
- 金台：落地后暂停，弹出 3 选 1 增益，观看（模拟）激励视频后生效。
- 死亡：可看广告复活，回到上一个成功平台，分数 / 步数 / 增益保留。

## 目录

```
Assets/Game/
  GameBootstrap.cs          运行时自动启动
  GameManager.cs            主流程、输入、跳跃判定、计分、死亡/复活/结算
  Data/
    GameConfig.cs           GlobalConfig / BarrierConfig / PlatformConfig 与加载校验
    PlayerDataStore.cs      yueguang_player_data 本地存档、版本迁移
  Unit/
    PlatformData.cs         平台数据 + 配置贴图外观、金台 3D 外观与灯光、弹入动画
    PlayerPiece.cs          3D 棋子外观、蓄力形变、抛物线跳跃、坠落
    PlatformGenerator.cs    平台池预生成、方向/距离/偏移/避免重叠；画面只保留上一个/当前/下一个三块台子
    BuffSystem.cs           三种增益的定义与随机选项
    AdService.cs            激励视频中间层（默认模拟广告）
    GameUI.cs               浅色极简 HUD、金台/死亡/结算/暂停/开始界面
  Tool/
    PlatformShape.cs        圆形 / 正方形 / 等边三角形落点判定（二维逻辑）
    IsoFactory.cs           二维逻辑坐标到等距 3D 的映射、材质、几何体
    SpriteFactory.cs        配置台子贴图加载/裁切、中心命中光环等程序化贴图
    UiFactory.cs            运行时 UGUI 工具
Assets/Resources/
  Config/GlobalConfig.json  全局数值与等距表现参数
  Config/BarrierConfig.json 分段难度
  Config/PlatformConfig.json 台子池
  UI/demo.jpg               表现参考图
  UI/pf_1..3.png            普通台子贴图（由 PlatformConfig.PhotoPath 指定）
```

## 配置

数值源头是 `Excel/` 下的三张表：`ConstConfig.xlsx`（键值表，对应 `GlobalConfig`）、`BarrierConfig.xlsx`（分段难度）、`PlatformConfig.xlsx`（台子资源池）。改完 Excel 后在项目根目录运行 `python excel_import.py`，会重新生成 `Assets/Resources/Config/*.json`（`GlobalConfig.json` 为单对象，`BarrierConfig/PlatformConfig.json` 为 `{"items":[...]}`），重新 Play 即可生效。缺文件或 JSON 损坏时回退到 `ConfigLoader` 内置默认值。

- `GlobalConfig`：平台池数量、复活次数、金台尺寸/概率、计分、方向权重、跳跃距离与偏移、台子最小边缘间隙 `platformMinDistance`、镜头、模拟广告等。
- `cameraOrthoSize` / `cameraOffsetX/Y/Z` / `cameraLookUp`：等距相机大小与跟随目标（镜头只跟随棋子，不再朝下一台取景）。
- `platformBodyHeight` / `platformLayerCount` / `groundY` / `pawnScale`：台子叠层高度、层数、地面高度、棋子大小。
- `lightEulerX/Y` / `lightIntensity` / `shadowStrength`：主光方向、亮度和阴影强度。
- `BarrierConfig`：`startStep` ~ `endStep` 闭区间。按台子生成序号（即玩家到达该台时的步数）累计缩小：
  `size = BaseSize × (1 - Σ(scaleReduceValue × 该分段已走步数))`，最后夹到 `normalPlatformMinSize`。
  这样跨分段时台子尺寸不会突然回弹。
- `PlatformConfig`：按 `Weight` 权重抽取；`Typ` 1 圆形 / 2 正方形 / 3 等边三角形；`PhotoPath` 是 `Resources/UI` 下的贴图名，普通台子按它显示配置图。贴图缺失时回退到 3D 几何体。
- 金台固定使用 `goldPlatformFixedSize`，保持暖金色 3D 外观 + 点光源呼吸光；`goldPlatformPath` 暂未用于金台外观。

> `excel_import.py` 的原始数组 JSON 与生成的 C# / ConstKey 会输出到 `Generated/`（在 `Assets` 外，不参与 Unity 编译，仅供查看）；游戏运行时读取的是 `Assets/Resources/Config/` 下按 `ConfigLoader` 格式生成的 JSON。

## 广告接入

默认使用 `AdService` 内的模拟激励视频（1.6 秒，可在 `GlobalConfig.adSimulateSeconds` 调整；`adSimulateFail=true` 可模拟播放失败）。

真实接入微信小游戏激励视频时，实现 `IRewardedAdProvider` 并赋值：

```csharp
AdService.Provider = new MyWechatRewardedAdProvider();
```

接口只有：

```csharp
bool IsReady(string placement);                 // placement: "buff" / "revive"
void Show(string placement, Action<bool> onComplete); // 完整播放才回调 true
```

游戏逻辑只会在 `IsReady == true` 时允许播放；复活按钮在广告未就绪时会置灰，增益广告未就绪时点击会提示且不扣奖励。

## 数据

- Key：`yueguang_player_data`
- 字段：`dataVersion`、`bestScore`
- 启动读取；版本不一致时保留最高分并升级版本；损坏则重置。
- 只在结算时、本局分数超过历史最高分才写入；写入失败仅打日志。

## 判定说明

- 生成、跳跃、碰撞全部在二维逻辑平面计算；渲染时通过 `IsoWorld.ToWorld` 旋转到等距 3D 世界。
- 落点使用棋子中心点判定，正好压到台面边缘也算落上（`<=`）。
- 正方形顶面使用 `|x| + |y| <= 半宽`；在等距画面中它自然显示为菱形。
- 等边三角形按三个半平面判定，3D 版用三棱柱网格显示。
- 中心区域为同一形状按 `centerRadiusRatio` 缩小后的范围。
- 台子顶面统一在逻辑高度 `y = 0`，棋子和所有落点都在该平面；台身向下叠层。

## 其他

- 连击上限 `comboMaxLimit` 同时限制层数与倍率；非中心落地清空连击。
- 步数翻倍 / 限时翻倍可叠加，得分倍率为 `2^层数`。
- “下一步必定成功”是保险：下一次本来会坠落的跳跃强制落到目标平台中心附近（按非中心结算）。
- 坠落时按策划案清空连击；复活只回到上一个成功平台，分数、步数、增益保持不变，复活流程不额外重置连击。
