using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace GoldJump
{
    public enum GameState
    {
        Start,
        Ready,
        Charging,
        Jumping,
        Modal,
        Dead,
        Result,
        Paused,
    }

    /// <summary>
    /// 游戏主流程：输入蓄力、跳跃/落点判定、平台池推进、计分连击、增益、复活、结算。
    /// 整个场景由 GameBootstrap 在运行时搭建，不依赖预制体。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        /// <summary>主界面场景名（Assets/Scenes/Hall.unity）：只显示现在已有的主界面，点开始游戏进入 Barrier。</summary>
        public const string HallSceneName = "Hall";
        /// <summary>游戏场景名（Assets/Scenes/Barrier.unity）：当前游戏中的完整玩法。</summary>
        public const string BarrierSceneName = "Barrier";

        public static GameManager Instance { get; private set; }

        /// <summary>是否运行在主界面场景（Hall）。场景里挂的 GameManager 由场景序列化设置；Hall 场景按场景名也会自动识别。</summary>
        public bool hallMode;

        public ConstConfig Config { get; private set; }
        public PlayerDataStore PlayerData { get; private set; }

        bool IsHallMode
        {
            get { return hallMode || SceneManager.GetActiveScene().name == HallSceneName; }
        }

        Camera cam;
        GameUI ui;
        AdService ads;
        AudioService audioService;
        PlayerPiece player;
        PlatformGenerator generator;
        Light sun;
        Transform platformRoot;
        Transform effectRoot;

        List<BarrierConfig> barriers;
        List<PlatformConfig> platformConfigs;
        List<ItemConfig> itemConfigs;
        List<BuffConfig> buffConfigs;

        GameState state = GameState.Start;
        float chargeTime;
        int score;
        int combo;
        int step;
        int energy;
        int bestScore;
        // 当前关卡在 barriers 里的下标（0 起始），通关后推进；保存在 PlayerData.currentLevel 里。
        int currentLevelIndex;
        PlatformData currentPlatform;
        PlatformData targetPlatform;

        ItemInventory inventory;
        int stepDoubleStacks;
        int stepDoubleRemaining;
        int timeDoubleStacks;
        float timeDoubleRemaining;
        bool newRecord;
        float hudTimer;
        // 死亡面板是否正在显示、显示时复活广告是否已就绪（广告稍后就绪时自动刷新死亡面板按钮）。
        bool deathPanelShown;
        bool reviveAdReadyShown;
        Vector3 smoothedFocus;
        Vector3 smoothedFocusVelocity;
        // 当前正在蓄力的手指 fingerId（鼠标为 -1）；多指触控时只跟踪发起蓄力的那根手指。
        int chargeFingerId = -1;
        bool chargeWithMouse;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Application.targetFrameRate = 60;

            LockPortrait();   // ← 新增，放在最前面

            Config = ConfigLoader.LoadConst();
            barriers = ConfigLoader.LoadBarriers();
            platformConfigs = ConfigLoader.LoadPlatforms(Config);
            buffConfigs = ConfigLoader.LoadBuffs();
            itemConfigs = ConfigLoader.LoadItems(buffConfigs);
            inventory = new ItemInventory(Config.itemSlotCount);

            PlayerData = new PlayerDataStore();
            PlayerData.Load(Config.gameVersion);
            bestScore = PlayerData.BestScore;
            currentLevelIndex = FindLevelIndex(PlayerData.CurrentLevel);
            WeChatPlatform.Init(Config, () => bestScore);

            SetupCamera();

            audioService = gameObject.AddComponent<AudioService>();
            audioService.Init(Config, PlayerData);

            if (IsHallMode)
            {
                // Hall 场景（主界面）：只搭建现在已有的主界面 UI 与背景音乐，不创建河流、台子、小羊等游戏世界。
                GameObject hallCanvasGo = UiFactory.CreateCanvas("Canvas");
                ui = hallCanvasGo.AddComponent<GameUI>();
                ui.Build(this);
                ads = gameObject.AddComponent<AdService>();
                ads.Init(Config, ui);
                ui.SetAudioToggles(audioService.MusicEnabled, audioService.SfxEnabled);
                state = GameState.Start;
                ui.HideAllModals();
                ui.ShowStart(OnHallStartPressed, bestScore, GetLevelId(currentLevelIndex), LevelCount);
                return;
            }

            // Barrier 场景（游戏场景）：搭建河面、台子、小羊与 HUD，并直接开始当前关卡。
            BuildEnvironment();

            platformRoot = new GameObject("Platforms").transform;
            effectRoot = new GameObject("Effects").transform;

            GameObject canvasGo = UiFactory.CreateCanvas("Canvas");
            ui = canvasGo.AddComponent<GameUI>();
            ui.Build(this);

            ads = gameObject.AddComponent<AdService>();
            ads.Init(Config, ui);
            ui.SetAudioToggles(audioService.MusicEnabled, audioService.SfxEnabled);

            player = PlayerPiece.Create(transform, Config);
            PawnShadowEffect.Attach(player, IsOverVisiblePlatform, Config.groundY,
                sun != null ? sun.transform.forward : Vector3.down);
            generator = new PlatformGenerator(Config, barriers, platformConfigs);

            StartNewGame(false);
        }

        /// <summary>主界面点击“开始游戏”：进入 Barrier 场景，从当前关卡的岸边起点开始。</summary>
        void OnHallStartPressed()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(BarrierSceneName);
        }

        /// <summary>棋子影子用：逻辑位置是否在当前台子或下一块台子的台面范围内。</summary>
        bool IsOverVisiblePlatform(Vector2 position)
        {
            if (currentPlatform != null && PlatformShape.Contains(currentPlatform, position - currentPlatform.Center))
            {
                return true;
            }

            return targetPlatform != null && PlatformShape.Contains(targetPlatform, position - targetPlatform.Center);
        }

        static void LockPortrait()
        {
            // 直接锁死正向竖屏，倒立也不允许
            Screen.orientation = ScreenOrientation.Portrait;
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            Time.timeScale = 1f;
        }

        void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                cam = cameraGo.AddComponent<Camera>();
                cameraGo.AddComponent<AudioListener>();
            }

            cam.orthographic = true;
            cam.orthographicSize = AdaptedOrthoSize();
            cam.clearFlags = CameraClearFlags.SolidColor;
            // 背景色与河水深色一致，视野边缘万一露出也不会突兀。
            cam.backgroundColor = RiverWater.DeepColor;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            Vector3 focus = Vector3.up * Config.cameraLookUp;
            cam.transform.position = focus + CameraOffset();
            cam.transform.LookAt(focus);
        }

        Vector3 CameraOffset()
        {
            return new Vector3(Config.cameraOffsetX, Config.cameraOffsetY, Config.cameraOffsetZ);
        }

        float AdaptedOrthoSize()
        {
            // 竖屏（目标平台）使用配置值；横屏预览时自动拉近，避免画面太小。
            return cam.aspect >= 0.8f
                ? Mathf.Min(Config.cameraOrthoSize, 3f)
                : Config.cameraOrthoSize;
        }

        void BuildEnvironment()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.59f, 0.64f);
            RenderSettings.fog = false;
            // 不使用实时阴影：台子是贴图、河面是半透明面，都接收不到实时阴影，小羊的影子是 PawnShadowEffect 画的假影子。
            // 开着实时阴影每帧要多渲染阴影贴图和一遍全屏阴影收集，在微信 / WebGL 上开销很大。
            QualitySettings.shadows = ShadowQuality.Disable;
            // 只有主光逐像素计算；金色台子的点光源按顶点光处理，避免河面整屏再画一遍附加光照。
            QualitySettings.pixelLightCount = 1;

            // 台子下方是河流水面，高度为 groundY；棋子坠落时落入水中。
            RiverWater.Create(Config.groundY);
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.985f, 0.96f);
            sun.intensity = Config.lightIntensity;
            sun.shadows = LightShadows.None;
            sunGo.transform.rotation = Quaternion.Euler(Config.lightEulerX, Config.lightEulerY, 0f);
        }

        void StartNewGame(bool showStartPanel)
        {
            StopAllCoroutines();
            Time.timeScale = 1f;

            score = 0;
            combo = 0;
            step = 0;
            energy = 0;
            stepDoubleStacks = 0;
            stepDoubleRemaining = 0;
            timeDoubleStacks = 0;
            timeDoubleRemaining = 0f;
            newRecord = false;
            chargeTime = 0f;
            chargeFingerId = -1;
            chargeWithMouse = false;
            hudTimer = 0f;

            inventory.Clear();
            GrantStartingItem();

            RebuildLevelWorld();

            ui.HideAllModals();
            ui.ClearItemGainEffects();
            audioService.StopCharge();
            ui.SetCharge(0f);
            ui.SetChargeVisible(false);
            RefreshHud();
            RefreshItems();
            SnapCamera();

            if (showStartPanel)
            {
                state = GameState.Start;
                SetWorldVisible(false);
                ui.ShowStart(OnStartPressed, bestScore, GetLevelId(currentLevelIndex), LevelCount);
            }
            else
            {
                SetWorldVisible(true);
                ui.HideStart();
                if (targetPlatform == null)
                {
                    TriggerStageClear();
                }
                else
                {
                    StartCoroutine(LevelIntroRoutine());
                }
            }
        }

        /// <summary>关首陆地上小羊的起点（屏幕下方，关首台前面那段河面再往下的沙土岸上）。</summary>
        Vector2 GetStartLandPosition(PlatformData platform)
        {
            if (platform == null)
            {
                return Vector2.zero;
            }

            Vector2 toCamera = ConfigLoader.ToCameraLogical(Config);
            float offset = platform.OuterRadiusWorld + 1.5f;
            // 起点岸线在关首台前方的河面之外，小羊要站在岸线以下 0.75 的沙土上，不能站在水里。
            float landDown = -SceneLand.StartShoreOffset(platform, Config) + 0.75f;
            float perUnit = Mathf.Max(0.05f, ConfigLoader.ScreenUpPerLogical(Config));
            offset = Mathf.Max(offset, landDown / perUnit);
            return platform.Center + toCamera * offset;
        }

        /// <summary>
        /// 关尾陆地上小羊的落点（屏幕上方，河岸台前方）。
        /// 终点岸线（关尾台后方，SceneLand.EndShoreOffset）处是 land_up 的泥土崖壁（高 SceneLand.GrassSoilHeight），落点必须在崖壁之上的草地区域。
        /// </summary>
        Vector2 GetEndLandPosition(PlatformData platform)
        {
            if (platform == null)
            {
                return Vector2.zero;
            }

            Vector2 toCamera = ConfigLoader.ToCameraLogical(Config);
            float ground = platform.OuterRadiusWorld + 1.5f;
            float screenUp = toCamera.magnitude > 0f ? ground * ConfigLoader.ScreenUpPerLogical(Config) : 0f;
            float grassEdge = SceneLand.EndShoreOffset(platform, Config) + SceneLand.GrassSoilHeight + 0.35f;
            if (screenUp < grassEdge)
            {
                float perUnit = Mathf.Max(0.05f, ConfigLoader.ScreenUpPerLogical(Config));
                ground = grassEdge / perUnit;
            }

            return platform.Center - toCamera * ground;
        }

        /// <summary>关卡开场：小羊自动从岸边陆地跳到关首河岸台中心，落地后才允许玩家操作。</summary>
        IEnumerator LevelIntroRoutine()
        {
            state = GameState.Jumping;
            chargeFingerId = -1;
            chargeWithMouse = false;
            ui.SetChargeVisible(false);
            ChargeAction.Clear(player);
            if (currentPlatform == null)
            {
                state = GameState.Ready;
                yield break;
            }

            Vector2 start = GetStartLandPosition(currentPlatform);
            Vector2 end = currentPlatform.HitCenter;
            player.ResetTo(start);
            Vector2 direction = end - start;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            audioService.PlayJump();
            float duration = Mathf.Clamp(Config.jumpDurationMax * 1.15f, 0.5f, 0.9f);
            yield return JumpAction.Play(player, start, end, duration, Config.jumpArcHeight * 0.75f, direction);
            if (state != GameState.Jumping)
            {
                yield break;
            }

            player.ResetTo(end);

            int levelId = GetLevelId(currentLevelIndex);
            if (levelId == 8 && EnergyMax > 0 && PlayerData != null && !PlayerData.EnergyTutorialShown)
            {
                // 第 8 关：小羊从陆地跳上第一个台子后，指引玩家点击右侧能量条，点击后再弹出能量条说明。
                state = GameState.Modal;
                ui.ShowEnergyBarGuide();
                yield break;
            }

            state = GameState.Ready;
            ui.Toast("第 " + levelId + " 关：长按屏幕蓄力，从岸边起跳");
        }

        /// <summary>第 8 关教学：玩家点击右侧能量条后弹出能量条说明弹窗。</summary>
        public void OnEnergyBarClicked()
        {
            if (state != GameState.Modal || ui == null || !ui.EnergyGuideActive)
            {
                return;
            }

            ui.HideEnergyBarGuide();
            ui.ShowEnergyTutorial(OnEnergyTutorialClosed);
        }

        void OnEnergyTutorialClosed()
        {
            if (state != GameState.Modal)
            {
                return;
            }

            ui.HideEnergyTutorial();
            if (PlayerData != null)
            {
                PlayerData.MarkEnergyTutorialShown();
            }

            state = GameState.Ready;
            ui.Toast("第 " + GetLevelId(currentLevelIndex) + " 关：长按屏幕蓄力，从岸边起跳");
        }

        /// <summary>过关收尾：小羊自动从关尾河岸台跳上对岸陆地，落地后再弹出过关弹窗。</summary>
        IEnumerator LevelEndJumpRoutine(Vector2 from)
        {
            state = GameState.Jumping;
            ui.SetChargeVisible(false);
            ChargeAction.Clear(player);
            if (currentPlatform == null)
            {
                OnLevelCleared();
                yield break;
            }

            Vector2 land = GetEndLandPosition(currentPlatform);
            Vector2 direction = land - from;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            audioService.PlayJump();
            // 跳到陆地的动画稍微放慢一点，并且彻底落地站稳后再等一小段时间才弹过关弹窗。
            float duration = Mathf.Clamp(Config.jumpDurationMax * 1.5f, 0.75f, 1.15f);
            yield return JumpAction.Play(player, from, land, duration, Config.jumpArcHeight * 0.85f, direction);
            player.ResetTo(land);
            yield return new WaitForSeconds(0.35f);
            OnLevelCleared();
        }

        int LevelCount
        {
            get { return barriers != null ? barriers.Count : 0; }
        }

        int GetLevelId(int index)
        {
            if (barriers != null && index >= 0 && index < barriers.Count)
            {
                return barriers[index].Id;
            }

            return 1;
        }

        int FindLevelIndex(int levelId)
        {
            if (barriers == null || barriers.Count == 0)
            {
                return 0;
            }

            for (int i = 0; i < barriers.Count; i++)
            {
                if (barriers[i] != null && barriers[i].Id == levelId)
                {
                    return i;
                }
            }

            // 存档里的关卡在表里找不到（例如改了关卡表）：回到第 1 关。
            return 0;
        }

        void SaveCurrentLevel()
        {
            if (PlayerData != null)
            {
                PlayerData.SetCurrentLevel(GetLevelId(currentLevelIndex));
            }
        }

        /// <summary>按 currentLevelIndex 重建当前关卡的场景：从本关关首河岸台（岸边起点）开始。</summary>
        void RebuildLevelWorld()
        {
            if (platformRoot != null)
            {
                // 先立即隐藏旧场景再销毁，避免新关卡初始化时旧场景残留一帧造成闪烁。
                platformRoot.gameObject.SetActive(false);
                Destroy(platformRoot.gameObject);
            }

            if (effectRoot != null)
            {
                for (int i = effectRoot.childCount - 1; i >= 0; i--)
                {
                    Destroy(effectRoot.GetChild(i).gameObject);
                }
            }

            RiverWater.ClearImpacts();
            platformRoot = new GameObject("Platforms").transform;
            generator = new PlatformGenerator(Config, barriers, platformConfigs);
            generator.Initialize(platformRoot, currentLevelIndex);
            // 用 Sticker 的 river 贴图沿“起点河岸台 → 终点河岸台”铺出整条河道（长度按本关台子数延伸）。
            SceneLand.Create(platformRoot, generator.LevelStart, generator.LevelEnd, generator.AllPlatforms,
                generator.LevelTotalSteps, Config, CurrentLevelName());

            currentPlatform = generator.Current;
            targetPlatform = generator.NextTarget;
            if (currentPlatform != null)
            {
                currentPlatform.Reveal(platformRoot, Config);
                player.ResetTo(GetStartLandPosition(currentPlatform));
            }
        }

        /// <summary>所有关卡的最后一块河岸台都已跳完：提示恭喜通关并进入结算。</summary>
        void TriggerStageClear()
        {
            if (state == GameState.Result)
            {
                return;
            }

            Time.timeScale = 1f;
            ui.HideAllModals();
            ui.SetChargeVisible(false);

            bool isNewRecord;
            PlayerData.TryUpdateBest(score, out isNewRecord);
            bestScore = PlayerData.BestScore;
            newRecord = isNewRecord;

            state = GameState.Result;
            RefreshHud();
            ui.ShowResult(score, bestScore, newRecord, () =>
            {
                ui.HideResult();
                StartNewGame(false);
            }, true);
            ui.Toast("恭喜通关！");
        }

        /// <summary>
        /// 踩到本关关尾河岸台，本关完成。
        /// 普通关卡推进到下一关；最后一关（最大台子数量 100 的关卡）通过后不再重置回第 1 关，
        /// 进度停留并保存为最后一关，之后继续游戏或回主界面再开始都会反复游玩这一关。
        /// </summary>
        void OnLevelCleared()
        {
            int clearedLevelId = currentPlatform != null ? currentPlatform.LevelId : GetLevelId(currentLevelIndex);

            // 记录最高分，并把进度推进到下一关（最后一关则停留在最后一关，可无限重复挑战）。
            bool isNewRecord;
            PlayerData.TryUpdateBest(score, out isNewRecord);
            bestScore = PlayerData.BestScore;
            newRecord = isNewRecord;

            if (currentLevelIndex + 1 < LevelCount)
            {
                currentLevelIndex++;
            }

            SaveCurrentLevel();

            state = GameState.Modal;
            RefreshHud();
            ui.ShowContinue(clearedLevelId, GetLevelId(currentLevelIndex), OnContinueNextLevel, OnDeclineContinue);
        }

        /// <summary>弹窗选择“继续游戏”：每关重新开始，清除道具和增益并赠送复活道具，从下一关岸边起点起跳。</summary>
        void OnContinueNextLevel()
        {
            if (state != GameState.Modal)
            {
                return;
            }

            ui.HideContinue();
            // 每关分数从 0 重新计算，不累加；道具和增益每关开始清空，但依然赠送一个复活道具。
            score = 0;
            combo = 0;
            step = 0;
            energy = 0;
            stepDoubleStacks = 0;
            stepDoubleRemaining = 0;
            timeDoubleStacks = 0;
            timeDoubleRemaining = 0f;
            newRecord = false;
            chargeTime = 0f;
            chargeFingerId = -1;
            chargeWithMouse = false;
            hudTimer = 0f;
            inventory.Clear();
            GrantStartingItem();
            audioService.StopCharge();
            RebuildLevelWorld();
            ui.ClearItemGainEffects();
            ui.SetCharge(0f);
            ui.SetChargeVisible(false);
            RefreshHud();
            RefreshItems();
            SnapCamera();
            SetWorldVisible(true);
            ui.HideStart();
            StartCoroutine(LevelIntroRoutine());
        }

        /// <summary>弹窗选择“退出主界面”：回到主界面，点击开始游戏从当前关卡的岸边起点开始。</summary>
        void OnDeclineContinue()
        {
            if (state != GameState.Modal)
            {
                return;
            }

            ui.HideContinue();
            Time.timeScale = 1f;
            // 回到主界面场景 Hall；当前关卡进度已在 OnLevelCleared 中保存，点开始游戏会从该关卡岸边起点开始。
            SceneManager.LoadScene(HallSceneName);
        }

        /// <summary>开始页展示时隐藏棋子和平台，避免背景物件与标题、最高分文字重叠。</summary>
        void SetWorldVisible(bool visible)
        {
            if (platformRoot != null)
            {
                platformRoot.gameObject.SetActive(visible);
            }

            if (player == null)
            {
                return;
            }

            if (visible)
            {
                // 每关开场小羊都先站在关首岸边的陆地上，由开场动画自动跳上关首河岸台。
                player.ResetTo(currentPlatform != null ? GetStartLandPosition(currentPlatform) : Vector2.zero);
            }
            else
            {
                player.Hide();
            }
        }

        void Update()
        {
            if (IsHallMode)
            {
                return;
            }

            // 死亡面板显示后，如果真实广告是稍后才加载完成，自动刷新一次让复活按钮变为可用，避免玩家停在置灰按钮上。
            if (state == GameState.Dead && deathPanelShown && !reviveAdReadyShown && ads != null && ads.IsReady("revive"))
            {
                ShowDeathPanel();
            }

            if (state == GameState.Ready)
            {
                TryBeginChargeFromInput();
            }
            else if (state == GameState.Charging)
            {
                chargeTime += Time.deltaTime;
                float t = Mathf.Clamp01(chargeTime / Config.maxChargeTime);
                ui.SetCharge(t);
                ChargeAction.Apply(player, t);

                UpdateChargingInput(t);
            }

            if (state == GameState.Ready || state == GameState.Charging)
            {
                // 小绵羊站在台上时转头面向下一块台子。
                if (currentPlatform != null && targetPlatform != null)
                {
                    TurnAction.FaceTowards(player, targetPlatform.HitCenter - player.Position, Time.deltaTime);
                }
            }

            if (state == GameState.Ready || state == GameState.Charging || state == GameState.Jumping)
            {
                TickBuffs(Time.deltaTime);
            }

            if (timeDoubleStacks > 0)
            {
                hudTimer -= Time.deltaTime;
                if (hudTimer <= 0f)
                {
                    hudTimer = 0.1f;
                    RefreshHud();
                }
            }
        }

        void LateUpdate()
        {
            if (cam == null)
            {
                return;
            }

            float orthoSize = AdaptedOrthoSize();
            if (!Mathf.Approximately(cam.orthographicSize, orthoSize))
            {
                cam.orthographicSize = orthoSize;
            }

            if (IsHallMode)
            {
                return;
            }

            if (state == GameState.Dead || state == GameState.Result || state == GameState.Paused
                || state == GameState.Modal)
            {
                // 暂停期间不保留速度，恢复后从静止开始缓动，避免接着旧速度窜一下。
                smoothedFocusVelocity = Vector3.zero;
                return;
            }

            Vector3 focus = CameraFocus();
            // 用带速度的 SmoothDamp 替代指数 Lerp：起步和到位都有缓入缓出，
            // 落台换焦点时不会突然“弹”一下；平滑时间由 cameraFollowLerp 换算（越大越快）。
            float smoothTime = 1f / Mathf.Max(0.1f, Config.cameraFollowLerp);
            smoothedFocus = Vector3.SmoothDamp(smoothedFocus, focus, ref smoothedFocusVelocity, smoothTime,
                Mathf.Infinity, Time.unscaledDeltaTime);

            cam.transform.position = smoothedFocus + CameraOffset();
            cam.transform.LookAt(smoothedFocus, Vector3.up);   // 显式 up，避免极端角度 roll 抖动

            if (generator != null)
            {
                generator.CullOffscreen(cam);
            }
        }

        Vector3 CameraFocus()
        {
            // 相机始终保持在最近两块台子（当前台与下一块台）的中间。
            Vector2 logical;
            if (currentPlatform != null && targetPlatform != null)
            {
                logical = (currentPlatform.Center + targetPlatform.Center) * 0.5f;
            }
            else if (currentPlatform != null)
            {
                logical = currentPlatform.Center;
            }
            else if (targetPlatform != null)
            {
                logical = targetPlatform.Center;
            }
            else
            {
                logical = player.Position;
            }

            return IsoWorld.ToWorld(logical) + Vector3.up * Config.cameraLookUp;
        }

        void SnapCamera()
        {
            Vector3 focus = CameraFocus();
            smoothedFocus = focus;
            smoothedFocusVelocity = Vector3.zero;
            cam.transform.position = focus + CameraOffset();
            cam.transform.LookAt(focus, Vector3.up);
        }

        void BeginCharge(int fingerId, bool withMouse)
        {
            if (state != GameState.Ready || targetPlatform == null)
            {
                return;
            }

            chargeFingerId = fingerId;
            chargeWithMouse = withMouse;
            state = GameState.Charging;
            chargeTime = 0f;
            ui.SetCharge(0f);
            ui.SetChargeVisible(true);
            ChargeAction.Apply(player, 0f);
            audioService.PlayCharge();
        }

        void CancelCharge()
        {
            chargeFingerId = -1;
            chargeWithMouse = false;
            state = GameState.Ready;
            chargeTime = 0f;
            ChargeAction.Clear(player);
            ui.SetChargeVisible(false);
            audioService.StopCharge();
        }

        /// <summary>
        /// Ready 状态检测按下：遍历所有触摸点找这一帧刚按下的手指（不能只看 0 号触摸点：
        /// 上一根手指还处于 Ended 帧或另一根手指先按下时，新按下的手指可能不在 0 号位，会被漏掉）；
        /// 没有触摸时回退到鼠标（编辑器 / PC）。
        /// </summary>
        void TryBeginChargeFromInput()
        {
            if (targetPlatform == null)
            {
                return;
            }

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Began)
                {
                    continue;
                }

                if (IsPointerOverUi(touch.fingerId))
                {
                    continue;
                }

                BeginCharge(touch.fingerId, false);
                return;
            }

            if (Input.touchCount == 0 && Input.GetMouseButtonDown(0) && !IsPointerOverUi(-1))
            {
                BeginCharge(-1, true);
            }
        }

        /// <summary>Charging 状态只跟踪发起蓄力的那根手指 / 鼠标：松手就起跳，滑到 UI 上取消，手指被系统吞掉按松手处理。</summary>
        void UpdateChargingInput(float chargeT)
        {
            bool released = false;
            bool overUi = false;

            if (chargeWithMouse)
            {
                released = !Input.GetMouseButton(0);
                if (!released)
                {
                    overUi = IsPointerOverUi(-1);
                }
            }
            else
            {
                bool found = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.fingerId != chargeFingerId)
                    {
                        continue;
                    }

                    found = true;
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        released = true;
                    }
                    else
                    {
                        overUi = IsPointerOverUi(chargeFingerId);
                    }

                    break;
                }

                if (!found)
                {
                    // 蓄力手指突然消失（切后台、系统取消触摸、来电等）：按松手处理，
                    // 避免一直卡在 Charging 状态导致之后所有按压都没反应。
                    released = true;
                }
            }

            if (released)
            {
                ReleaseJump(chargeT);
            }
            else if (overUi)
            {
                // 手指滑到按钮上时取消本次蓄力，避免误触。
                CancelCharge();
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && state == GameState.Charging)
            {
                CancelCharge();
            }
        }

        void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && state == GameState.Charging)
            {
                CancelCharge();
            }
        }

        void ReleaseJump(float chargeT)
        {
            if (targetPlatform == null)
            {
                CancelCharge();
                return;
            }

            chargeFingerId = -1;
            chargeWithMouse = false;
            state = GameState.Jumping;
            ui.SetChargeVisible(false);
            ChargeAction.Clear(player);
            audioService.StopCharge();
            audioService.PlayJump();
            StartCoroutine(JumpRoutine(chargeT));
        }

        IEnumerator JumpRoutine(float chargeT)
        {
            targetPlatform = generator.NextTarget;
            if (targetPlatform == null)
            {
                state = GameState.Ready;
                yield break;
            }

            Vector2 start = player.Position;
            // 朝中心点（HitCenter，青草和中心判定圆的位置）起跳：三角形的中心点相对几何中心有偏移，
            // 朝几何中心跳的话轨迹会从判定圆旁边擦过，怎么跳都跳不中青草。
            Vector2 toTarget = targetPlatform.HitCenter - start;
            Vector2 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.up;

            float distanceWorld = Mathf.Lerp(Config.minChargeDistance, Config.maxChargeDistance, Mathf.Clamp01(chargeT))
                                  / ConfigLoader.PixelsPerUnit;
            Vector2 end = start + direction * distanceWorld;
            float duration01 = distanceWorld / (Config.maxChargeDistance / ConfigLoader.PixelsPerUnit);
            float duration = Mathf.Lerp(Config.jumpDurationMin, Config.jumpDurationMax, Mathf.Clamp01(duration01));
            float arc = Config.jumpArcHeight * Mathf.Lerp(0.82f, 1.28f, Mathf.Clamp01(chargeT));

            yield return JumpAction.Play(player, start, end, duration, arc, direction);
            ResolveLanding(end);
        }

        void ResolveLanding(Vector2 end)
        {
            currentPlatform = generator.Current;
            targetPlatform = generator.NextTarget;
            if (targetPlatform == null)
            {
                TriggerStageClear();
                return;
            }

            Vector2 localTarget = end - targetPlatform.Center;
            bool onTarget = PlatformShape.Contains(targetPlatform, localTarget);

            if (onTarget)
            {
                LandOnTarget(end, localTarget);
                return;
            }

            if (currentPlatform != null)
            {
                Vector2 localCurrent = end - currentPlatform.Center;
                if (PlatformShape.Contains(currentPlatform, localCurrent))
                {
                    combo = 0;
                    player.ResetTo(end);
                    state = GameState.Ready;
                    RefreshHud();
                    ui.Toast("没跳到下一台，再试一次");
                    return;
                }
            }

            Die(end);
        }

        void LandOnTarget(Vector2 end, Vector2 localTarget)
        {
            bool center = PlatformShape.ContainsCenter(localTarget - targetPlatform.CenterOffsetWorld,
                targetPlatform.InnerRadiusWorld);

            if (center)
            {
                combo = Mathf.Min(combo + 1, Config.comboMaxLimit);
            }
            else
            {
                combo = 0;
            }

            int gain = CalculateScore(center);
            score += gain;
            step++;
            ConsumeStepBuff();

            // 落到由能量条充满产生的金色台子时，消耗之前充满的能量条；这一跳的得分不给能量条充能（从 0 开始，下一跳再充）。
            // 小羊在其它台子上得分时为能量条充能；充满后下一个出现的普通台子变成金色台子（下一个是终点河岸台则不出金台）。
            // 能量条在充满后保持满的状态，直到落到这块金色台子上才清空。
            int energyMax = EnergyMax;
            if (targetPlatform.IsGold)
            {
                energy = 0;
            }
            else if (energyMax > 0)
            {
                energy = Mathf.Min(energyMax, energy + gain);
            }

            bool energyFull = energyMax > 0 && energy >= energyMax;

            bool gold = targetPlatform.IsGold && !targetPlatform.GoldRewardConsumed;
            if (gold)
            {
                targetPlatform.GoldRewardConsumed = true;
            }

            currentPlatform = targetPlatform;
            player.ResetTo(end);
            generator.Advance(energyFull);
            // 充满的能量条不在这里清空：保持满格显示（能量条满特效），落到下一块金色台子上时再消耗。
            // 如果下一个是终点河岸台，Advance 不会把它变成金色台子，本关结束后进入下一关会重置能量条。

            targetPlatform = generator.NextTarget;
            bool levelCleared = targetPlatform == null;
            bool showGoldTutorial = targetPlatform != null && targetPlatform.IsGold
                                    && PlayerData != null && !PlayerData.GoldTutorialShown;

            RefreshHud();

            // 加分飘字：棋子头顶飘出本次得分，跳到中心按连击档位着色（绿、蓝、紫、金、橙、红），否则为白色。
            ui.ShowScorePop(cam, player.transform.position + Vector3.up * (ScorePopHeadHeight * Config.pawnScale),
                gain, center ? combo : 0, Config.comboMaxLimit);
            audioService.PlayScore(center);

            if (center)
            {
                CenterHitEffect.Spawn(effectRoot, end, currentPlatform.SizeWorld, combo, Config.comboMaxLimit);
                EatGrass(currentPlatform);
            }
            else if (gold)
            {
                ui.Toast("金色台子！");
            }

            if (levelCleared)
            {
                // 踩到本关关尾河岸台：小羊自动从台子跳上对岸陆地，落地后再弹出“是否继续游戏”弹窗。
                StartCoroutine(LevelEndJumpRoutine(end));
                return;
            }

            if (energyFull && !showGoldTutorial)
            {
                ui.Toast("能量已满！下一个台子变成了金色台子");
            }

            if (gold)
            {
                GrantGoldItem(currentPlatform);
            }

            if (showGoldTutorial)
            {
                // 第一次遇到金色台子：暂停游戏并弹出说明弹窗，点“知道了”后继续。
                PlayerData.MarkGoldTutorialShown();
                state = GameState.Modal;
                ui.ShowGoldTutorial(OnGoldTutorialClosed);
                return;
            }

            state = GameState.Ready;
        }

        void OnGoldTutorialClosed()
        {
            if (state != GameState.Modal)
            {
                return;
            }

            ui.HideGoldTutorial();
            state = GameState.Ready;
            RefreshHud();
        }

        /// <summary>跳到台子中心：小羊吃掉中心的小青草。没跳到中心时不调用，草保留。</summary>
        static void EatGrass(PlatformData platform)
        {
            PlatformView view = platform != null && platform.View != null ? platform.View.GetComponent<PlatformView>() : null;
            if (view != null && view.Grass != null)
            {
                view.Grass.Eat();
            }
        }

        /// <summary>加分飘字的起点：棋子头顶上方（模型本地高度，乘 pawnScale；小绵羊头顶约 0.6）。</summary>
        const float ScorePopHeadHeight = 0.8f;

        int CalculateScore(bool center)
        {
            int raw = Config.baseScorePerJump;
            if (center)
            {
                raw += Mathf.RoundToInt(Config.centerBonusScore * (1f + Config.comboMultiply * combo));
            }

            int stacks = 0;
            if (stepDoubleStacks > 0 && stepDoubleRemaining > 0) stacks += stepDoubleStacks;
            if (timeDoubleStacks > 0 && timeDoubleRemaining > 0f) stacks += timeDoubleStacks;
            int multiplier = 1 << Mathf.Min(MaxScoreDoubleStacks, stacks);
            return raw * multiplier;
        }

        // ------------------------------------------------------------ 道具 / 增益

        ItemConfig FindItemByBuffType(BuffType type)
        {
            if (itemConfigs == null)
            {
                return null;
            }

            for (int i = 0; i < itemConfigs.Count; i++)
            {
                ItemConfig item = itemConfigs[i];
                if (item == null)
                {
                    continue;
                }

                BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, item.BuffId);
                if (buff != null && buff.Type == (int)type)
                {
                    return item;
                }
            }

            return null;
        }

        void RefreshItems()
        {
            if (ui == null)
            {
                return;
            }

            var displays = new List<ItemSlotDisplay>(inventory.SlotCount);
            for (int i = 0; i < inventory.SlotCount; i++)
            {
                ItemConfig item = inventory.Get(i);
                if (item == null)
                {
                    displays.Add(new ItemSlotDisplay { Empty = true });
                    continue;
                }

                BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, item.BuffId);
                displays.Add(new ItemSlotDisplay
                {
                    Empty = false,
                    Title = buff != null && !string.IsNullOrEmpty(buff.Name) ? buff.Name : item.Desc,
                    Subtitle = item.Desc,
                    Icon = SpriteFactory.LoadItemIcon(item.PhotoPath),
                });
            }

            ui.SetItemSlots(displays);
        }

        /// <summary>每局游戏开始赠送一个复活道具，放在道具栏第一格（继续下一关不会重复赠送）。</summary>
        void GrantStartingItem()
        {
            ItemConfig revive = FindItemByBuffType(BuffType.Revive);
            if (revive != null)
            {
                inventory.Add(revive);
            }
        }

        /// <summary>
        /// 到达金色台子：过滤掉当前已有的道具，从道具池随机取一个放入道具框；没有空位则跳过。
        /// </summary>
        void GrantGoldItem(PlatformData platform)
        {
            if (platform == null)
            {
                return;
            }

            if (inventory.EmptySlotCount <= 0)
            {
                ui.Toast("道具栏已满，跳过金色台子奖励");
                return;
            }

            var candidates = new List<ItemConfig>();
            if (itemConfigs != null)
            {
                for (int i = 0; i < itemConfigs.Count; i++)
                {
                    ItemConfig item = itemConfigs[i];
                    if (item == null)
                    {
                        continue;
                    }

                    if (inventory.HasItem(item.Id) || inventory.HasBuff(item.BuffId))
                    {
                        continue;
                    }

                    candidates.Add(item);
                }
            }

            if (candidates.Count == 0)
            {
                ui.Toast("没有可获得的道具，跳过金色台子奖励");
                return;
            }

            ItemConfig picked = candidates[Random.Range(0, candidates.Count)];
            int slot = inventory.Add(picked);
            if (slot < 0)
            {
                return;
            }

            RefreshItems();
            // 表现：屏幕中间飘出“恭喜获得神秘道具”，道具从金色台子里冒出飞进道具格。
            Vector3 source = cam != null
                ? cam.WorldToScreenPoint(IsoWorld.ToWorld(platform.Center))
                : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            ui.PlayItemGain(SpriteFactory.LoadItemIcon(picked.PhotoPath), source, slot);
        }

        /// <summary>右上角“音乐”开关。</summary>
        public void OnMusicToggleClicked()
        {
            audioService.SetMusicEnabled(!audioService.MusicEnabled);
            ui.SetAudioToggles(audioService.MusicEnabled, audioService.SfxEnabled);
        }

        /// <summary>右上角“音效”开关。</summary>
        public void OnSfxToggleClicked()
        {
            audioService.SetSfxEnabled(!audioService.SfxEnabled);
            ui.SetAudioToggles(audioService.MusicEnabled, audioService.SfxEnabled);
        }

        /// <summary>点击道具框：使用道具后立刻生效。</summary>
        public void OnItemSlotClicked(int index)
        {
            if (state != GameState.Ready)
            {
                return;
            }

            ItemConfig item = inventory.Get(index);
            if (item == null)
            {
                return;
            }

            BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, item.BuffId);
            if (buff == null)
            {
                ui.Toast("道具配置缺失");
                return;
            }

            BuffType type = (BuffType)buff.Type;
            if (type == BuffType.Revive)
            {
                ui.Toast("复活道具会在坠落时使用（需观看广告）");
                return;
            }

            if (type == BuffType.SureJump && (generator == null || generator.NextTarget == null))
            {
                ui.Toast("暂无可跳向的平台");
                return;
            }

            if (!ads.IsReady("item"))
            {
                ui.Toast("广告未就绪，请稍后再试");
                return;
            }

            // 使用下方道具需要观看激励视频：完整播放后才消耗道具并生效。
            state = GameState.Modal;
            ui.SetChargeVisible(false);
            ads.ShowRewarded("item", success =>
            {
                if (state != GameState.Modal)
                {
                    return;
                }

                if (!success)
                {
                    state = GameState.Ready;
                    RefreshHud();
                    ui.Toast("广告未完成，未使用道具");
                    return;
                }

                ApplyItemEffect(index, buff);
            });
        }

        /// <summary>广告完整播放后真正消耗道具并生效。</summary>
        void ApplyItemEffect(int index, BuffConfig buff)
        {
            if (inventory.Get(index) == null)
            {
                state = GameState.Ready;
                return;
            }

            switch ((BuffType)buff.Type)
            {
                case BuffType.SureJump:
                    StartSureJumpItem(index);
                    break;

                case BuffType.TimeDouble:
                {
                    inventory.RemoveAt(index);
                    float seconds = buff.Value > 0f ? buff.Value : Config.timeDoubleSec;
                    timeDoubleStacks++;
                    timeDoubleRemaining += Mathf.Max(0.1f, seconds);
                    state = GameState.Ready;
                    RefreshHud();
                    RefreshItems();
                    ui.Toast(buff.Name + "生效：" + seconds.ToString("0.#") + "秒内得分翻倍");
                    break;
                }

                case BuffType.StepDouble:
                {
                    inventory.RemoveAt(index);
                    int steps = buff.Value > 0f ? Mathf.RoundToInt(buff.Value) : Config.stepDoubleCount;
                    steps = Mathf.Max(1, steps);
                    stepDoubleStacks++;
                    stepDoubleRemaining += steps;
                    state = GameState.Ready;
                    RefreshHud();
                    RefreshItems();
                    ui.Toast(buff.Name + "生效：后续" + steps + "次有效跳跃得分翻倍");
                    break;
                }

                default:
                    state = GameState.Ready;
                    ui.Toast("未知道具效果");
                    break;
            }
        }

        void StartSureJumpItem(int index)
        {
            if (generator == null || generator.NextTarget == null)
            {
                // 广告已经看完但没有可跳的平台：不消耗道具，并恢复到可操作状态，避免停留在 Modal 卡死。
                state = GameState.Ready;
                ui.Toast("暂无可跳向的平台");
                return;
            }

            inventory.RemoveAt(index);
            state = GameState.Jumping;
            ui.SetChargeVisible(false);
            ChargeAction.Clear(player);
            RefreshHud();
            RefreshItems();
            StartCoroutine(SureJumpItemRoutine());
        }

#if UNITY_EDITOR
        /// <summary>
        /// 编辑器调试按钮“必中”：不消耗道具、不看广告，直接跳到下一个台子中心点（和 100% 跳跃道具同一套跳跃流程）。
        /// 只编译进 Unity 编辑器，微信小游戏等其他平台没有这个按钮和方法。
        /// </summary>
        public void OnDebugSureJumpClicked()
        {
            if (state != GameState.Ready || generator == null || generator.NextTarget == null)
            {
                return;
            }

            state = GameState.Jumping;
            ui.SetChargeVisible(false);
            ChargeAction.Clear(player);
            StartCoroutine(SureJumpItemRoutine());
        }

        /// <summary>
        /// 编辑器调试按钮“重置关卡”：把当前关卡进度重置为第 1 关并保存，然后从第 1 关岸边起点重新开始。
        /// 只编译进 Unity 编辑器，微信小游戏等其他平台没有这个按钮和方法。
        /// </summary>
        public void OnDebugResetLevelClicked()
        {
            currentLevelIndex = 0;
            SaveCurrentLevel();
            Time.timeScale = 1f;
            ui.HideAllModals();
            StartNewGame(false);
            ui.Toast("已重置到第 1 关");
        }
#endif

        /// <summary>100%跳跃：系统帮助直接跳到下一个平台中心。</summary>
        IEnumerator SureJumpItemRoutine()
        {
            targetPlatform = generator.NextTarget;
            if (targetPlatform == null)
            {
                state = GameState.Ready;
                yield break;
            }

            Vector2 start = player.Position;
            Vector2 end = targetPlatform.HitCenter;
            Vector2 direction = end - start;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            float distanceWorld = Vector2.Distance(start, end);
            float maxWorld = Config.maxChargeDistance / ConfigLoader.PixelsPerUnit;
            float duration = Mathf.Lerp(Config.jumpDurationMin, Config.jumpDurationMax,
                Mathf.Clamp01(distanceWorld / maxWorld));
            audioService.PlayJump();
            yield return JumpAction.Play(player, start, end, duration, Config.jumpArcHeight, direction);
            player.ResetTo(end);
            // 落点相对几何中心的位置：中心点（HitCenter）相对几何中心有偏移，不能传 0。
            LandOnTarget(end, end - targetPlatform.Center);
        }

        void TickBuffs(float dt)
        {
            if (stepDoubleRemaining <= 0)
            {
                stepDoubleStacks = 0;
            }

            if (timeDoubleStacks > 0)
            {
                timeDoubleRemaining -= dt;
                if (timeDoubleRemaining <= 0f)
                {
                    timeDoubleRemaining = 0f;
                    timeDoubleStacks = 0;
                    RefreshHud();
                }
            }
        }

        void ConsumeStepBuff()
        {
            if (stepDoubleRemaining <= 0)
            {
                stepDoubleStacks = 0;
                return;
            }

            stepDoubleRemaining--;
            if (stepDoubleRemaining <= 0)
            {
                stepDoubleStacks = 0;
            }
        }

        void Die(Vector2 end)
        {
            combo = 0;
            state = GameState.Dead;
            deathPanelShown = false;
            reviveAdReadyShown = false;
            RefreshHud();
            audioService.PlayDeath();
            StartCoroutine(DieRoutine());
        }

        IEnumerator DieRoutine()
        {
            // 棋子落入河面（groundY）后半身没入水中。
            yield return FallAction.Play(player, Config.groundY, Config.fallGravity);
            Time.timeScale = 0f;
            ShowDeathPanel();
        }

        void ShowDeathPanel()
        {
            // adEnabled=false 走模拟广告、true 走真实广告，两种流程都需要观看广告，所以死亡面板始终显示“观看广告复活”文案。
            deathPanelShown = true;
            reviveAdReadyShown = ads.IsReady("revive");
            ui.ShowDeath(score, inventory.CountByBuffType(BuffType.Revive, buffConfigs),
                reviveAdReadyShown, OnReviveClicked, OnEndClicked, true);
        }

        void OnReviveClicked()
        {
            if (state != GameState.Dead)
            {
                return;
            }

            int slot = inventory.FindSlotByBuffType(BuffType.Revive, buffConfigs);
            if (slot < 0)
            {
                return;
            }

            if (!ads.IsReady("revive"))
            {
                ui.Toast("广告未就绪，请稍后再试");
                return;
            }

            // 使用复活道具同样需要观看激励视频：完整播放后才消耗道具并复活。
            ads.ShowRewarded("revive", success =>
            {
                // 广告播放期间玩家可能已经点了“结束本局”或重开，此时不能再复活。
                if (state != GameState.Dead)
                {
                    return;
                }

                if (!success)
                {
                    ui.Toast("广告未完成，无法复活");
                    ShowDeathPanel();
                    return;
                }

                int reviveSlot = inventory.FindSlotByBuffType(BuffType.Revive, buffConfigs);
                if (reviveSlot < 0)
                {
                    ShowDeathPanel();
                    return;
                }

                // 消耗复活道具并立刻生效：回到上一个成功平台，不重置分数 / 步数 / 增益。
                inventory.RemoveAt(reviveSlot);
                deathPanelShown = false;
                ui.HideDeath();
                Time.timeScale = 1f;
                player.ResetTo(currentPlatform != null ? currentPlatform.HitCenter : Vector2.zero);
                state = GameState.Ready;
                targetPlatform = generator.NextTarget;
                RefreshHud();
                RefreshItems();
                ui.Toast("使用复活道具成功，继续挑战！");
            });
        }

        void OnEndClicked()
        {
            deathPanelShown = false;
            ui.HideDeath();
            Time.timeScale = 1f;

            bool isNewRecord;
            PlayerData.TryUpdateBest(score, out isNewRecord);
            bestScore = PlayerData.BestScore;
            newRecord = isNewRecord;

            state = GameState.Result;
            RefreshHud();
            ui.ShowResult(score, bestScore, newRecord, () =>
            {
                ui.HideResult();
                StartNewGame(false);
            });
        }

        void OnStartPressed()
        {
            SetWorldVisible(true);
            SnapCamera();
            ui.HideStart();
            if (targetPlatform == null)
            {
                TriggerStageClear();
                return;
            }

            StartCoroutine(LevelIntroRoutine());
        }

        public void OnPauseClicked()
        {
            if (state != GameState.Ready && state != GameState.Charging)
            {
                return;
            }

            if (state == GameState.Charging)
            {
                chargeFingerId = -1;
                chargeWithMouse = false;
                ChargeAction.Clear(player);
                ui.SetChargeVisible(false);
                audioService.StopCharge();
            }

            state = GameState.Paused;
            Time.timeScale = 0f;
            ui.ShowPause(OnResumeClicked, OnPauseRestart);
        }

        void OnResumeClicked()
        {
            ui.HidePause();
            Time.timeScale = 1f;
            state = GameState.Ready;
        }

        void OnPauseRestart()
        {
            ui.HidePause();
            Time.timeScale = 1f;
            StartNewGame(false);
        }

        void RefreshHud()
        {
            if (ui != null)
            {
                int levelId = generator != null ? generator.CurrentLevelId : 1;
                ui.SetHud(score, bestScore, combo, BuildBuffText(), levelId, step, energy, EnergyMax);
            }
        }

        /// <summary>当前关卡名字（BarrierConfig.Name），刻在起点石碑上。</summary>
        string CurrentLevelName()
        {
            return barriers != null && currentLevelIndex >= 0 && currentLevelIndex < barriers.Count
                && barriers[currentLevelIndex] != null ? barriers[currentLevelIndex].Name : null;
        }

        /// <summary>当前关卡的能量条上限（BarrierConfig.energyMax）。</summary>
        int EnergyMax
        {
            get
            {
                if (barriers != null && currentLevelIndex >= 0 && currentLevelIndex < barriers.Count
                    && barriers[currentLevelIndex] != null)
                {
                    return barriers[currentLevelIndex].energyMax;
                }

                return 0;
            }
        }

        int MaxScoreDoubleStacks
        {
            get { return Config.scoreDoubleMaxStacks; }
        }

        string BuildBuffText()
        {
            if (stepDoubleStacks <= 0 && timeDoubleStacks <= 0)
            {
                return string.Empty;
            }

            var builder = new System.Text.StringBuilder();
            if (stepDoubleStacks > 0 && stepDoubleRemaining > 0)
            {
                builder.Append("步数翻倍 ×").Append(1 << Mathf.Min(MaxScoreDoubleStacks, stepDoubleStacks))
                    .Append("（剩余 ").Append(stepDoubleRemaining).Append(" 步）\n");
            }

            if (timeDoubleStacks > 0 && timeDoubleRemaining > 0f)
            {
                builder.Append("限时翻倍 ×").Append(1 << Mathf.Min(MaxScoreDoubleStacks, timeDoubleStacks))
                    .Append("（剩余 ").Append(timeDoubleRemaining.ToString("0.0")).Append("s）\n");
            }

            return builder.ToString();
        }

        // ---------- 输入 ----------

        /// <summary>pointerId 为手指 fingerId 时按该手指查询，传 -1 时按鼠标查询。</summary>
        static bool IsPointerOverUi(int pointerId)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            if (pointerId >= 0)
            {
                return EventSystem.current.IsPointerOverGameObject(pointerId);
            }

            return EventSystem.current.IsPointerOverGameObject();
        }
    }
}
