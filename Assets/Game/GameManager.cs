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

        public GlobalConfig Config { get; private set; }
        public PlayerDataStore PlayerData { get; private set; }

        Camera cam;
        GameUI ui;
        AdService ads;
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

        ItemInventory inventory = new ItemInventory();
        int stepDoubleStacks;
        int stepDoubleRemaining;
        int timeDoubleStacks;
        float timeDoubleRemaining;
        bool newRecord;
        float hudTimer;
        Vector3 smoothedFocus;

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

            Config = ConfigLoader.LoadGlobal();
            barriers = ConfigLoader.LoadBarriers();
            platformConfigs = ConfigLoader.LoadPlatforms();
            itemConfigs = ConfigLoader.LoadItems();
            buffConfigs = ConfigLoader.LoadBuffs(Config);
            inventory = new ItemInventory(Config.itemSlotCount);

            PlayerData = new PlayerDataStore();
            PlayerData.Load(Config.gameVersion);
            bestScore = PlayerData.BestScore;

            SetupCamera();
            BuildEnvironment();

            platformRoot = new GameObject("Platforms").transform;
            effectRoot = new GameObject("Effects").transform;

            GameObject canvasGo = UiFactory.CreateCanvas("Canvas");
            ui = canvasGo.AddComponent<GameUI>();
            ui.Build(this);

            ads = gameObject.AddComponent<AdService>();
            ads.Init(Config, ui);

            player = PlayerPiece.Create(transform, Config);
            generator = new PlatformGenerator(Config, barriers, platformConfigs);

            StartNewGame(true);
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
            cam.backgroundColor = new Color(0.845f, 0.85f, 0.875f, 1f);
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
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowDistance = 60f;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 4);

            // 不创建可见地面：背景保持纯色，groundY 仅作为棋子坠落停止高度。
            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.985f, 0.96f);
            sun.intensity = Config.lightIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = Config.shadowStrength;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.25f;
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

            platformRoot = new GameObject("Platforms").transform;
            generator = new PlatformGenerator(Config, barriers, platformConfigs);
            generator.Initialize(platformRoot);

            currentPlatform = generator.Current;
            targetPlatform = generator.NextTarget;
            if (currentPlatform != null)
            {
                currentPlatform.Reveal(platformRoot, Config);
                player.ResetTo(currentPlatform.Center);
            }

            ui.HideAllModals();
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
                player.ResetTo(currentPlatform != null ? currentPlatform.Center : Vector2.zero);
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
                float t = Mathf.Clamp01(chargeTime / Mathf.Max(0.05f, Config.maxChargeTime));
                ui.SetCharge(t);
                player.SetCharging(t);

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
                return;
            }

            Vector3 focus = CameraFocus();
            float k = 1f - Mathf.Exp(-Config.cameraFollowLerp * Time.unscaledDeltaTime);

            // 关键：焦点做平滑，位置和朝向都用它
            smoothedFocus = Vector3.Lerp(smoothedFocus, focus, k);

            cam.transform.position = smoothedFocus + CameraOffset();
            cam.transform.LookAt(smoothedFocus, Vector3.up);   // 显式 up，避免极端角度 roll 抖动

            if (generator != null)
            {
                generator.CullOffscreen(cam);
            }
        }

        Vector3 CameraFocus()
        {
            // 只跟随棋子，不朝“下一块台子”重新取景。
            // 这样平台创建/销毁以及落点推进时，画面不会因为目标台子变化而发生平移。
            return IsoWorld.ToWorld(player.Position) + Vector3.up * Config.cameraLookUp;
        }

        void SnapCamera()
        {
            Vector3 focus = CameraFocus();
            smoothedFocus = focus;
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
            player.SetCharging(0f);
        }

        void CancelCharge()
        {
            state = GameState.Ready;
            chargeTime = 0f;
            player.ClearCharging();
            ui.SetChargeVisible(false);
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
            player.ClearCharging();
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
            Vector2 toTarget = targetPlatform.Center - start;
            Vector2 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.up;

            float distanceWorld = Mathf.Lerp(Config.minChargeDistance, Config.maxChargeDistance, Mathf.Clamp01(chargeT))
                                  / ConfigLoader.PixelsPerUnit;
            Vector2 end = start + direction * distanceWorld;
            float duration01 = distanceWorld / Mathf.Max(0.01f, Config.maxChargeDistance / ConfigLoader.PixelsPerUnit);
            float duration = Mathf.Lerp(Config.jumpDurationMin, Config.jumpDurationMax, Mathf.Clamp01(duration01));
            float arc = Config.jumpArcHeight * Mathf.Lerp(0.82f, 1.28f, Mathf.Clamp01(chargeT));

            yield return player.AnimateJump(start, end, duration, arc, direction);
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
            bool center = PlatformShape.ContainsCenter(localTarget, targetPlatform.InnerRadiusWorld);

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

            if (center)
            {
                SpawnCenterBurst(end, currentPlatform.SizeWorld);
                ui.Toast("+" + gain + "  中心命中 ×" + combo);
            }
            else if (gold)
            {
                ui.Toast("金色台子！");
            }
            else
            {
                ui.Toast("+" + gain);
            }

            if (stageCleared)
            {
                // 下一块平台在 BarrierConfig 中没有对应步数分段：不再生成平台，直接提示恭喜通关。
                TriggerStageClear();
                return;
            }

            if (gold)
            {
                GrantGoldItem();
            }

            state = GameState.Ready;
        }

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
                });
            }

            ui.SetItemSlots(displays);
        }

        /// <summary>到达金色台子：过滤掉当前已有的道具，从道具池随机取一个放入道具框；没有空位则跳过。</summary>
        void GrantGoldItem()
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
            if (inventory.Add(picked) < 0)
            {
                return;
            }

            RefreshItems();
            BuffConfig buff = ConfigLoader.FindBuff(buffConfigs, picked.BuffId);
            string title = buff != null && !string.IsNullOrEmpty(buff.Name) ? buff.Name : picked.Desc;
            ui.Toast("获得道具：" + title + "（点击下方道具框使用）");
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
            player.ClearCharging();
            RefreshHud();
            RefreshItems();
            StartCoroutine(SureJumpItemRoutine());
        }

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
            Vector2 end = targetPlatform.Center;
            Vector2 direction = end - start;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.up;
            float distanceWorld = Vector2.Distance(start, end);
            float maxWorld = Mathf.Max(0.01f, Config.maxChargeDistance / ConfigLoader.PixelsPerUnit);
            float duration = Mathf.Lerp(Config.jumpDurationMin, Config.jumpDurationMax,
                Mathf.Clamp01(distanceWorld / maxWorld));
            yield return player.AnimateJump(start, end, duration, Config.jumpArcHeight, direction);
            player.ResetTo(end);
            LandOnTarget(end, Vector2.zero);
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
            StartCoroutine(DieRoutine());
        }

        IEnumerator DieRoutine()
        {
            // 棋子下落到地面高度后停在地面上，不再穿透地面继续下落。
            yield return player.AnimateFall(Config.groundY, Config.fallGravity);
            Time.timeScale = 0f;
            ShowDeathPanel();
        }

        void ShowDeathPanel()
        {
            ui.ShowDeath(score, inventory.CountByBuffType(BuffType.Revive, buffConfigs),
                ads.IsReady("revive"), OnReviveClicked, OnEndClicked);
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
                player.ResetTo(currentPlatform != null ? currentPlatform.Center : Vector2.zero);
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
                player.ClearCharging();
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
            get { return Mathf.Clamp(Config.scoreDoubleMaxStacks, 1, 20); }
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

        void SpawnCenterBurst(Vector2 position, float platformSize)
        {
            if (effectRoot == null)
            {
                return;
            }

            Vector3 world = IsoWorld.ToWorld(position);

            var ringGo = new GameObject("CenterRing");
            ringGo.transform.SetParent(effectRoot, false);
            ringGo.transform.position = world + Vector3.up * 0.045f;
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var ring = ringGo.AddComponent<SpriteRenderer>();
            ring.sprite = SpriteFactory.Ring;
            ring.sortingOrder = 20;
            ring.color = new Color(1f, 0.82f, 0.28f, 1f);

            var sparks = new List<Transform>();
            var velocities = new List<Vector3>();
            var scales = new List<float>();
            for (int i = 0; i < 10; i++)
            {
                float size = Random.Range(0.07f, 0.13f);
                GameObject go = IsoMesh.Sphere(effectRoot, "Spark" + i, world + Vector3.up * 0.06f,
                    size, IsoMaterials.EffectGold);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(0.9f, 1.9f);
                velocity.y = Random.Range(1.0f, 2.2f);
                sparks.Add(go.transform);
                velocities.Add(velocity);
                scales.Add(size);
            }

            StartCoroutine(CenterBurstRoutine(ring, ringGo, sparks, velocities, scales, platformSize));
        }

        IEnumerator CenterBurstRoutine(SpriteRenderer ring, GameObject ringGo, List<Transform> sparks,
            List<Vector3> velocities, List<float> scales, float platformSize)
        {
            float duration = 0.55f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / duration);
                if (ringGo != null)
                {
                    float scale = Mathf.Lerp(0.25f, platformSize * 1.55f, 1f - Mathf.Pow(1f - t, 3f));
                    ringGo.transform.localScale = new Vector3(scale, scale, 1f);
                    Color color = ring.color;
                    color.a = 1f - t;
                    ring.color = color;
                }

                for (int i = 0; i < sparks.Count; i++)
                {
                    if (sparks[i] == null)
                    {
                        continue;
                    }

                    Vector3 velocity = velocities[i];
                    velocity.y -= 5.2f * dt;
                    velocities[i] = velocity;
                    sparks[i].position += velocity * dt;
                    float s = scales[i] * (1f - t);
                    sparks[i].localScale = Vector3.one * Mathf.Max(0.001f, s);
                }

                yield return null;
            }

            if (ringGo != null)
            {
                Destroy(ringGo);
            }

            for (int i = 0; i < sparks.Count; i++)
            {
                if (sparks[i] != null)
                {
                    Destroy(sparks[i].gameObject);
                }
            }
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
