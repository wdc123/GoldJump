using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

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
        public static GameManager Instance { get; private set; }

        public ConstConfig Config { get; private set; }
        public PlayerDataStore PlayerData { get; private set; }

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
        int bestScore;
        PlatformData currentPlatform;
        PlatformData targetPlatform;

        ItemInventory inventory;
        int stepDoubleStacks;
        int stepDoubleRemaining;
        int timeDoubleStacks;
        float timeDoubleRemaining;
        bool newRecord;
        float hudTimer;
        Vector3 smoothedFocus;
        Vector3 smoothedFocusVelocity;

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
            WeChatPlatform.Init(Config, () => bestScore);

            SetupCamera();
            BuildEnvironment();

            platformRoot = new GameObject("Platforms").transform;
            effectRoot = new GameObject("Effects").transform;

            GameObject canvasGo = UiFactory.CreateCanvas("Canvas");
            ui = canvasGo.AddComponent<GameUI>();
            ui.Build(this);

            ads = gameObject.AddComponent<AdService>();
            ads.Init(Config, ui);

            audioService = gameObject.AddComponent<AudioService>();
            audioService.Init(Config, PlayerData);
            ui.SetAudioToggles(audioService.MusicEnabled, audioService.SfxEnabled);

            player = PlayerPiece.Create(transform, Config);
            PawnShadowEffect.Attach(player, IsOverVisiblePlatform, Config.groundY,
                sun != null ? sun.transform.forward : Vector3.down);
            generator = new PlatformGenerator(Config, barriers, platformConfigs);

            StartNewGame(true);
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
            stepDoubleStacks = 0;
            stepDoubleRemaining = 0;
            timeDoubleStacks = 0;
            timeDoubleRemaining = 0f;
            newRecord = false;
            chargeTime = 0f;
            hudTimer = 0f;

            inventory.Clear();
            GrantStartingItem();

            if (platformRoot != null)
            {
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
            generator.Initialize(platformRoot);

            currentPlatform = generator.Current;
            targetPlatform = generator.NextTarget;
            if (currentPlatform != null)
            {
                currentPlatform.Reveal(platformRoot, Config);
                player.ResetTo(currentPlatform.HitCenter);
            }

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
                ui.ShowStart(OnStartPressed, bestScore);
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
                    state = GameState.Ready;
                    ui.Toast("长按屏幕蓄力，松手起跳");
                }
            }
        }

        /// <summary>BarrierConfig 中已经没有后续步数对应的分段：提示恭喜通关并进入结算。</summary>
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
                player.ResetTo(currentPlatform != null ? currentPlatform.HitCenter : Vector2.zero);
            }
            else
            {
                player.Hide();
            }
        }

        void Update()
        {
            if (state == GameState.Ready)
            {
                if (PressedThisFrame() && !IsPointerOverUi())
                {
                    BeginCharge();
                }
            }
            else if (state == GameState.Charging)
            {
                chargeTime += Time.deltaTime;
                float t = Mathf.Clamp01(chargeTime / Config.maxChargeTime);
                ui.SetCharge(t);
                ChargeAction.Apply(player, t);

                if (ReleasedThisFrame())
                {
                    ReleaseJump(t);
                }
                else if (IsPointerOverUi())
                {
                    // 手指滑到按钮上时取消本次蓄力，避免误触。
                    CancelCharge();
                }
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

        void BeginCharge()
        {
            if (state != GameState.Ready || targetPlatform == null)
            {
                return;
            }

            state = GameState.Charging;
            chargeTime = 0f;
            ui.SetCharge(0f);
            ui.SetChargeVisible(true);
            ChargeAction.Apply(player, 0f);
            audioService.PlayCharge();
        }

        void CancelCharge()
        {
            state = GameState.Ready;
            chargeTime = 0f;
            ChargeAction.Clear(player);
            ui.SetChargeVisible(false);
            audioService.StopCharge();
        }

        void ReleaseJump(float chargeT)
        {
            if (targetPlatform == null)
            {
                CancelCharge();
                return;
            }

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

            bool gold = targetPlatform.IsGold && !targetPlatform.GoldRewardConsumed;
            if (gold)
            {
                targetPlatform.GoldRewardConsumed = true;
            }

            currentPlatform = targetPlatform;
            player.ResetTo(end);
            generator.Advance();
            targetPlatform = generator.NextTarget;
            bool stageCleared = targetPlatform == null;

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

            if (stageCleared)
            {
                // 下一块平台在 BarrierConfig 中没有对应步数分段：不再生成平台，直接提示恭喜通关。
                TriggerStageClear();
                return;
            }

            if (gold)
            {
                GrantGoldItem(currentPlatform.Center);
            }

            state = GameState.Ready;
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

        /// <summary>每次游戏开始赠送一个复活道具，默认放在道具格第一格。</summary>
        void GrantStartingItem()
        {
            ItemConfig revive = FindItemByBuffType(BuffType.Revive);
            if (revive != null)
            {
                inventory.SetSlot(0, revive);
            }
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

        /// <summary>到达金色台子：过滤掉当前已有的道具，从道具池随机取一个放入道具框；没有空位则跳过。</summary>
        void GrantGoldItem(Vector2 goldCenter)
        {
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
                ? cam.WorldToScreenPoint(IsoWorld.ToWorld(goldCenter))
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
                ui.Toast(ads.Enabled ? "复活道具会在坠落时使用（需观看广告）" : "复活道具会在坠落时使用");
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
            ui.ShowDeath(score, inventory.CountByBuffType(BuffType.Revive, buffConfigs),
                ads.IsReady("revive"), OnReviveClicked, OnEndClicked, ads.Enabled);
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

            state = GameState.Ready;
            ui.Toast("长按屏幕蓄力，松手起跳");
        }

        public void OnPauseClicked()
        {
            if (state != GameState.Ready && state != GameState.Charging)
            {
                return;
            }

            if (state == GameState.Charging)
            {
                ChargeAction.Clear(player);
                ui.SetChargeVisible(false);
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
                ui.SetHud(score, bestScore, combo, BuildBuffText());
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

        static bool PressedThisFrame()
        {
            if (Input.touchCount > 0)
            {
                return Input.GetTouch(0).phase == TouchPhase.Began;
            }

            return Input.GetMouseButtonDown(0);
        }

        static bool ReleasedThisFrame()
        {
            if (Input.touchCount > 0)
            {
                TouchPhase phase = Input.GetTouch(0).phase;
                return phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
            }

            return Input.GetMouseButtonUp(0);
        }

        static bool IsPointerOverUi()
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            if (Input.touchCount > 0)
            {
                return EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            }

            return EventSystem.current.IsPointerOverGameObject();
        }
    }
}
