using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>参考 demo.jpg 的浅色极简 UI：左上分数、右上胶囊按钮、左下分享，白色悬浮面板。</summary>
    public class GameUI : MonoBehaviour
    {
        class ItemSlotView
        {
            public GameObject Root;
            public Button Button;
            public Image Background;
            public Text Title;
            public Text Subtitle;
            public Image Icon;
        }

        static readonly Color Ink = new Color(0.16f, 0.16f, 0.19f, 1f);
        static readonly Color Muted = new Color(0.44f, 0.45f, 0.49f, 1f);
        static readonly Color Faint = new Color(0.61f, 0.62f, 0.66f, 1f);
        static readonly Color PanelColor = new Color(1f, 1f, 1f, 0.975f);
        static readonly Color SoftColor = new Color(0.945f, 0.945f, 0.952f, 1f);
        static readonly Color Gold = new Color(0.93f, 0.67f, 0.17f, 1f);
        static readonly Color GoldDeep = new Color(0.34f, 0.24f, 0.04f, 1f);
        // 游戏内 HUD 文字统一使用的奶白色。
        static readonly Color CreamText = new Color(1f, 0.965f, 0.86f, 1f);
        static readonly Color Danger = new Color(0.76f, 0.29f, 0.27f, 1f);
        static readonly Color PillColor = new Color(0.55f, 0.56f, 0.61f, 0.78f);
        static readonly Color ButtonDark = new Color(0.20f, 0.20f, 0.24f, 1f);
        static readonly Color ButtonSoft = new Color(0.92f, 0.92f, 0.93f, 1f);

        GameManager game;
        RectTransform root;
        RectTransform hudRoot;
        Text scoreText;
        Text bestText;
        Text levelText;
        Text skipText;
        Text comboText;
        Text buffText;
        Text hintText;

        RectTransform energyBarRoot;
        Image energyGlow;
        Image energyFill;
        Text energyTitleText;
        Text energyValueText;
        Image energyClickArea;
        RectTransform energyGuideRoot;
        Text energyGuideText;
        bool energyGuideActive;
        readonly List<Image> energySparks = new List<Image>();
        float energyRatio;
        bool energyFullState;

        GameObject energyTutorialPanel;
        Text energyTutorialBodyText;
        Button energyTutorialButton;

        GameObject chargeRoot;
        Image chargeFill;

        readonly List<ItemSlotView> itemSlots = new List<ItemSlotView>();

        GameObject deathPanel;
        Text deathScoreText;
        Text deathInfoText;
        Button reviveButton;
        Text reviveLabel;
        Text deathNoteText;
        Button endButton;

        GameObject resultPanel;
        Text resultTitleText;
        Text resultScoreText;
        Text resultBestText;
        GameObject newRecordRoot;
        Button restartButton;

        GameObject pausePanel;
        Button resumeButton;
        Button pauseRestartButton;

        GameObject continuePanel;
        Text continueTitleText;
        Text continueSubtitleText;
        Text continueNoteText;
        Button continueButton;
        Button continueExitButton;

        GameObject goldTutorialPanel;
        Text goldTutorialBodyText;
        Button goldTutorialButton;

        GameObject startPanel;
        GameObject introPopup;
        Text startBestText;
        Button startButton;

        GameObject adPanel;
        Text adTitleText;
        Text adSubtitleText;
        Image adProgressFill;

        GameObject toastRoot;
        Text toastText;
        CanvasGroup toastGroup;
        Coroutine toastRoutine;

        public void Build(GameManager manager)
        {
            game = manager;

            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGo = UiFactory.CreateCanvas("Canvas");
                canvasGo.transform.SetParent(transform, false);
                canvas = canvasGo.GetComponent<Canvas>();
            }

            root = canvas.GetComponent<RectTransform>();

            BuildHud();
            BuildItemBar();
            BuildChargeBar();
            BuildDeathPanel();
            BuildResultPanel();
            BuildPausePanel();
            BuildContinuePanel();
            BuildGoldTutorialPanel();
            BuildEnergyTutorialPanel();
            BuildStartPanel();
            BuildAdPanel();
            BuildToast();
        }

        // ---------------------------------------------------------------- HUD

        void BuildHud()
        {
            RectTransform hud = UiFactory.CreateRect("HUD", root);
            UiFactory.Stretch(hud);
            hudRoot = hud;

            // 游戏内 HUD 全部竖排（从上到下依次成列），字体统一奶白色并带深色阴影保证可读性。
            scoreText = UiFactory.Label(hud, "Score", "0", 88, CreamText, TextAnchor.MiddleLeft, true);
            UiFactory.SetAnchor(scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(54f, -92f), new Vector2(520f, 112f));
            scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
            scoreText.fontStyle = FontStyle.Bold;

            bestText = UiFactory.Label(hud, "Best", "最高 0", 30, CreamText, TextAnchor.MiddleLeft, true);
            UiFactory.SetAnchor(bestText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -210f), new Vector2(520f, 40f));
            bestText.horizontalOverflow = HorizontalWrapMode.Overflow;

            levelText = UiFactory.Label(hud, "Level", "第 1 关", 30, CreamText, TextAnchor.MiddleLeft, true);
            UiFactory.SetAnchor(levelText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -254f), new Vector2(520f, 40f));

            skipText = UiFactory.Label(hud, "Skip", "跳过 0 台", 30, CreamText, TextAnchor.MiddleLeft, true);
            UiFactory.SetAnchor(skipText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -298f), new Vector2(520f, 40f));

            comboText = UiFactory.Label(hud, "Combo", string.Empty, 32, CreamText, TextAnchor.MiddleLeft, true);
            UiFactory.SetAnchor(comboText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -346f), new Vector2(420f, 48f));
            comboText.gameObject.SetActive(false);

            buffText = UiFactory.Label(hud, "Buffs", string.Empty, 24, CreamText, TextAnchor.UpperLeft, true);
            UiFactory.SetAnchor(buffText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -404f), new Vector2(520f, 220f));

            hintText = UiFactory.Label(hud, "Hint", "长按蓄力 · 松手跳跃", 24, CreamText, TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 256f), new Vector2(900f, 46f));

            BuildShareButton(hud);
            BuildAudioButtons(hud);
            BuildEnergyBar(hud);
#if UNITY_EDITOR
            BuildDebugSureJumpButton(hud);
            BuildDebugResetLevelButton(hud);
#endif
        }

        /// <summary>屏幕右侧竖着的能量条：小羊得分充能，充满后下一个出现的台子变成金色台子。</summary>
        void BuildEnergyBar(RectTransform hud)
        {
            RectTransform barRoot = UiFactory.CreateRect("EnergyBar", hud);
            UiFactory.SetAnchor(barRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-34f, 30f), new Vector2(46f, 400f));
            energyBarRoot = barRoot;

            // 能量越接近上限越明显的光晕，放在能量条背后。
            energyGlow = UiFactory.Panel(barRoot, "Glow", new Vector2(80f, 404f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(1f, 0.78f, 0.25f, 0f), true);
            energyGlow.raycastTarget = false;

            Image bg = UiFactory.Panel(barRoot, "Background", new Vector2(36f, 360f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(0.16f, 0.16f, 0.19f, 0.20f), true);
            bg.raycastTarget = false;

            RectTransform fillRect = UiFactory.CreateRect("Fill", bg.transform);
            UiFactory.Stretch(fillRect, 4f, 4f, 4f, 4f);
            energyFill = fillRect.gameObject.AddComponent<Image>();
            energyFill.sprite = UiFactory.RoundedSprite;
            energyFill.type = Image.Type.Filled;
            energyFill.fillMethod = Image.FillMethod.Vertical;
            energyFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            energyFill.fillAmount = 0f;
            energyFill.color = Gold;
            energyFill.raycastTarget = false;

            energyTitleText = UiFactory.Label(barRoot, "Title", "能量", 22, CreamText, TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(energyTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(140f, 30f));

            energyValueText = UiFactory.Label(barRoot, "Value", "0/0", 20, CreamText, TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(energyValueText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -4f), new Vector2(120f, 28f));

            // 能量接近上限时沿能量条两侧上升的星光点。
            for (int i = 0; i < 5; i++)
            {
                Image spark = UiFactory.Panel(barRoot, "Spark" + i, new Vector2(9f, 9f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Color(1f, 0.92f, 0.5f, 0f), true);
                spark.raycastTarget = false;
                energySparks.Add(spark);
            }

            // 第 8 关教学用：点击右侧能量条的透明点击区域（平时关闭，不遮挡操作）。
            energyClickArea = UiFactory.Panel(barRoot, "ClickArea", new Vector2(96f, 430f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(1f, 1f, 1f, 0f), false);
            energyClickArea.raycastTarget = true;
            var clickButton = energyClickArea.gameObject.AddComponent<Button>();
            clickButton.targetGraphic = energyClickArea;
            clickButton.transition = Selectable.Transition.None;
            clickButton.onClick.AddListener(() =>
            {
                if (game != null)
                {
                    game.OnEnergyBarClicked();
                }
            });
            energyClickArea.gameObject.SetActive(false);

            // 指引提示“点击右侧能量条 →”，显示在能量条左侧。
            energyGuideRoot = UiFactory.CreateRect("EnergyGuide", hud);
            UiFactory.SetAnchor(energyGuideRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-96f, 30f), new Vector2(520f, 78f));
            Image guideBg = UiFactory.Panel(energyGuideRoot, "Bg", new Vector2(520f, 78f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(0.16f, 0.16f, 0.19f, 0.86f), true);
            guideBg.raycastTarget = false;
            energyGuideText = UiFactory.Label(energyGuideRoot, "Text", "点击右侧能量条 →", 30, CreamText,
                TextAnchor.MiddleCenter, true);
            UiFactory.Stretch(energyGuideText.rectTransform, 18f, 18f, 6f, 6f);
            energyGuideText.fontStyle = FontStyle.Bold;
            energyGuideRoot.gameObject.SetActive(false);

            UpdateEnergyVisuals();
        }

        public bool EnergyGuideActive
        {
            get { return energyGuideActive; }
        }

        /// <summary>第 8 关教学：高亮右侧能量条并提示玩家点击。</summary>
        public void ShowEnergyBarGuide()
        {
            energyGuideActive = true;
            if (energyGuideRoot != null)
            {
                energyGuideRoot.gameObject.SetActive(true);
            }

            if (energyClickArea != null)
            {
                energyClickArea.gameObject.SetActive(true);
            }
        }

        public void HideEnergyBarGuide()
        {
            energyGuideActive = false;
            if (energyGuideRoot != null)
            {
                energyGuideRoot.gameObject.SetActive(false);
            }

            if (energyClickArea != null)
            {
                energyClickArea.gameObject.SetActive(false);
            }
        }

        void UpdateEnergyGuidePulse()
        {
            float time = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5f);
            if (energyGuideRoot != null)
            {
                float s = 1f + 0.05f * pulse;
                energyGuideRoot.localScale = new Vector3(s, s, 1f);
            }

            if (energyGuideText != null)
            {
                energyGuideText.color = Color.Lerp(CreamText, new Color(1f, 0.86f, 0.30f, 1f), pulse);
            }

            if (energyGlow != null && energyBarRoot != null && energyBarRoot.gameObject.activeInHierarchy)
            {
                energyGlow.color = new Color(1f, 0.78f, 0.25f, 0.22f + 0.34f * pulse);
                float sx = 1f + 0.08f + 0.08f * pulse;
                float sy = 1f + 0.02f + 0.04f * pulse;
                energyGlow.rectTransform.localScale = new Vector3(sx, sy, 1f);
            }
        }

        /// <summary>更新右侧能量条：energy / energyMax，满时高亮并显示“能量已满”。</summary>
        public void SetEnergy(int energy, int energyMax)
        {
            if (energyFill == null)
            {
                return;
            }

            // 关卡配置 energyMax 为 0 时关闭能量条功能，整个能量条不显示。
            bool showEnergyBar = energyMax > 0;
            if (energyBarRoot != null && energyBarRoot.gameObject.activeSelf != showEnergyBar)
            {
                energyBarRoot.gameObject.SetActive(showEnergyBar);
            }

            if (!showEnergyBar)
            {
                energyRatio = 0f;
                energyFullState = false;
                energyFill.fillAmount = 0f;
                return;
            }

            energyRatio = Mathf.Clamp01((float)energy / energyMax);
            energyFullState = energyMax > 0 && energy >= energyMax;
            energyFill.fillAmount = energyRatio;
            if (energyTitleText != null)
            {
                energyTitleText.text = energyFullState ? "能量已满" : "能量";
            }

            if (energyValueText != null)
            {
                energyValueText.text = energy + "/" + energyMax;
            }

            UpdateEnergyVisuals();
        }

        void Update()
        {
            if (energyFill != null && (energyBarRoot == null || energyBarRoot.gameObject.activeInHierarchy))
            {
                UpdateEnergyVisuals();
            }

            if (energyGuideActive)
            {
                UpdateEnergyGuidePulse();
            }
        }

        /// <summary>
        /// 能量条动态特效：能量比例越高（越接近上限）光晕越亮、填充色越亮、脉动越快越强，
        /// 同时能量条两侧出现并增强上升星光；充满时整体高亮闪烁。
        /// </summary>
        void UpdateEnergyVisuals()
        {
            float ratio = Mathf.Clamp01(energyRatio);
            Color baseGold = new Color(0.93f, 0.67f, 0.17f, 1f);
            Color hotGold = new Color(1f, 0.92f, 0.42f, 1f);
            Color sparkColor = new Color(1f, 0.95f, 0.62f, 1f);

            if (ratio <= 0.001f)
            {
                energyFill.color = baseGold;
                if (energyGlow != null)
                {
                    energyGlow.color = new Color(1f, 0.78f, 0.25f, 0f);
                    energyGlow.rectTransform.localScale = Vector3.one;
                }

                if (energyTitleText != null)
                {
                    energyTitleText.color = CreamText;
                    energyTitleText.rectTransform.localScale = Vector3.one;
                }

                if (energyValueText != null)
                {
                    energyValueText.color = CreamText;
                }

                for (int i = 0; i < energySparks.Count; i++)
                {
                    Image spark = energySparks[i];
                    if (spark != null)
                    {
                        Color c = spark.color;
                        c.a = 0f;
                        spark.color = c;
                    }
                }

                return;
            }

            // hot 随能量比例接近 1 快速增大：0.5 时约 0.32，0.8 时约 0.70，1 时为 1。
            float hot = Mathf.Pow(ratio, 1.6f);
            float time = Time.unscaledTime;
            float pulseSpeed = 2.2f + 7.5f * hot;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * pulseSpeed);
            float glowPulse = 0.5f + 0.5f * Mathf.Sin(time * (pulseSpeed * 0.72f) + 0.6f);

            // 填充颜色从金黄逐渐变亮，充满时亮白闪烁。
            Color fillColor = Color.Lerp(baseGold, hotGold, Mathf.Clamp01(hot * (0.55f + 0.45f * pulse)));
            if (energyFullState)
            {
                fillColor = Color.Lerp(hotGold, Color.white, 0.25f + 0.45f * pulse);
            }

            energyFill.color = fillColor;

            if (energyGlow != null)
            {
                float glowAlpha = hot * (0.14f + 0.30f * glowPulse) * (energyFullState ? 1.45f : 1f);
                energyGlow.color = new Color(1f, 0.78f, 0.25f, Mathf.Clamp01(glowAlpha));
                float sx = 1f + hot * (0.06f + 0.08f * glowPulse) + (energyFullState ? 0.04f * glowPulse : 0f);
                float sy = 1f + hot * (0.02f + 0.05f * glowPulse);
                energyGlow.rectTransform.localScale = new Vector3(sx, sy, 1f);
            }

            if (energyTitleText != null)
            {
                // 字体保持奶白色，越接近满值越亮（奶白 -> 亮白）。
                energyTitleText.color = Color.Lerp(CreamText, Color.white, hot * (0.55f + 0.25f * pulse));
                float ts = 1f + hot * (0.04f + 0.06f * pulse);
                energyTitleText.rectTransform.localScale = new Vector3(ts, ts, 1f);
            }

            if (energyValueText != null)
            {
                energyValueText.color = Color.Lerp(CreamText, new Color(1f, 0.99f, 0.92f, 1f), hot);
            }

            // 星光：能量越高，出现越多、越亮、上升越快。
            for (int i = 0; i < energySparks.Count; i++)
            {
                Image spark = energySparks[i];
                if (spark == null)
                {
                    continue;
                }

                float threshold = 0.10f + i * 0.17f;
                if (hot < threshold)
                {
                    Color hidden = spark.color;
                    hidden.a = 0f;
                    spark.color = hidden;
                    continue;
                }

                float cycle = Mathf.Repeat(time * (0.28f + 0.55f * hot) + i * 0.23f, 1f);
                float fade = Mathf.Sin(cycle * Mathf.PI);
                float side = (i % 2 == 0) ? -1f : 1f;
                float x = side * (25f + 6f * Mathf.Sin(cycle * 6.283f + i * 1.4f));
                float y = Mathf.Lerp(-128f, 142f, cycle);
                spark.rectTransform.anchoredPosition = new Vector2(x, y);
                float scale = (0.65f + 1.0f * hot * fade) * (energyFullState ? 1.15f : 1f);
                spark.rectTransform.localScale = new Vector3(scale, scale, 1f);
                float sparkle = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(time * (3.5f + 5f * hot) + i * 1.9f));
                Color c = sparkColor;
                c.a = Mathf.Clamp01(hot * fade * sparkle * (energyFullState ? 1.25f : 1f));
                spark.color = c;
            }
        }

#if UNITY_EDITOR
        /// <summary>编辑器调试按钮：音乐 / 音效开关下方，点击后百分百跳到下一个台子中心点。只在 Unity 编辑器里有。</summary>
        void BuildDebugSureJumpButton(RectTransform hud)
        {
            Button button = UiFactory.CreateButton(hud, "DebugSureJump", "必中", new Vector2(AudioButtonSize * 2f + 16f, 80f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-42f, AudioButtonTop - AudioButtonSize - 16f),
                new Color(0.85f, 0.25f, 0.25f, 0.85f), () =>
                {
                    if (game != null)
                    {
                        game.OnDebugSureJumpClicked();
                    }
                }, 26);
            SetButtonText(button, "必中", 30, Color.white);
            button.image.sprite = UiFactory.RoundedSprite;
            button.image.type = Image.Type.Sliced;
        }

        /// <summary>编辑器调试按钮：“必中”下方，点击后把关卡进度重置回第 1 关并重新开始。只在 Unity 编辑器里有。</summary>
        void BuildDebugResetLevelButton(RectTransform hud)
        {
            const float buttonHeight = 80f;
            const float gap = 12f;
            float top = AudioButtonTop - AudioButtonSize - 16f - buttonHeight - gap;
            Button button = UiFactory.CreateButton(hud, "DebugResetLevel", "重置关卡",
                new Vector2(AudioButtonSize * 2f + 16f, buttonHeight),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-42f, top),
                new Color(0.20f, 0.52f, 0.86f, 0.88f), () =>
                {
                    if (game != null)
                    {
                        game.OnDebugResetLevelClicked();
                    }
                }, 26);
            SetButtonText(button, "重置关卡", 26, Color.white);
            button.image.sprite = UiFactory.RoundedSprite;
            button.image.type = Image.Type.Sliced;
        }
#endif

        // ---------------------------------------------------------------- 音乐 / 音效开关

        class ToggleView
        {
            public Button Button;
            public Text Title;
            public Text State;
            public Image Slash;
        }

        ToggleView musicToggle;
        ToggleView sfxToggle;

        /// <summary>
        /// 右上角的“音乐”“音效”开关。微信小游戏右上角有系统胶囊按钮（约占顶部 200 设计像素），
        /// 所以按钮放在胶囊下方。
        /// </summary>
        const float AudioButtonTop = -210f;
        const float AudioButtonSize = 96f;

        void BuildAudioButtons(RectTransform hud)
        {
            musicToggle = BuildToggle(hud, "MusicToggle", "音乐",
                new Vector2(-42f - AudioButtonSize - 16f, AudioButtonTop), () => game.OnMusicToggleClicked());
            sfxToggle = BuildToggle(hud, "SfxToggle", "音效",
                new Vector2(-42f, AudioButtonTop), () => game.OnSfxToggleClicked());
        }

        ToggleView BuildToggle(RectTransform hud, string name, string title, Vector2 position, Action onClick)
        {
            Button button = UiFactory.CreateButton(hud, name, string.Empty, new Vector2(AudioButtonSize, AudioButtonSize),
                new Vector2(1f, 1f), new Vector2(1f, 1f), position, PillColor, () =>
                {
                    if (game != null)
                    {
                        onClick();
                    }
                }, 22);
            button.image.sprite = UiFactory.RoundedSprite;
            button.image.type = Image.Type.Sliced;
            Text existing = button.GetComponentInChildren<Text>();
            if (existing != null)
            {
                existing.gameObject.SetActive(false);
            }

            Text titleText = UiFactory.Label(button.transform, "Title", title, 24, Color.white);
            UiFactory.SetAnchor(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 13f), new Vector2(AudioButtonSize, 32f));
            titleText.raycastTarget = false;

            Text stateText = UiFactory.Label(button.transform, "State", "开", 18, Color.white);
            UiFactory.SetAnchor(stateText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f), new Vector2(AudioButtonSize, 26f));
            stateText.raycastTarget = false;

            // 关闭时显示的斜线。
            RectTransform slashRect = UiFactory.CreateRect("Slash", button.transform);
            UiFactory.SetAnchor(slashRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(AudioButtonSize * 1.05f, 5f));
            slashRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var slash = slashRect.gameObject.AddComponent<Image>();
            slash.color = new Color(1f, 1f, 1f, 0.85f);
            slash.raycastTarget = false;
            slash.enabled = false;

            return new ToggleView { Button = button, Title = titleText, State = stateText, Slash = slash };
        }

        /// <summary>刷新右上角音乐 / 音效开关的显示。</summary>
        public void SetAudioToggles(bool musicOn, bool sfxOn)
        {
            ApplyToggle(musicToggle, musicOn);
            ApplyToggle(sfxToggle, sfxOn);
        }

        void ApplyToggle(ToggleView view, bool on)
        {
            if (view == null)
            {
                return;
            }

            view.State.text = on ? "开" : "关";
            view.Slash.enabled = !on;
            view.Button.image.color = on ? PillColor : new Color(PillColor.r, PillColor.g, PillColor.b, 0.4f);
            Color text = on ? Color.white : new Color(1f, 1f, 1f, 0.75f);
            view.Title.color = text;
            view.State.color = text;
        }

        /// <summary>界面下方三个道具框，用来存放当局获得的道具。</summary>
        void BuildItemBar()
        {
            int slotCount = Mathf.Clamp(
                game.Config.itemSlotCount,
                1, 6);
            const float slotHeight = 136f;
            const float gap = 12f;
            const float maxTotalWidth = 1000f;
            float slotWidth = Mathf.Min(196f, (maxTotalWidth - (slotCount - 1) * gap) / slotCount);
            float spacing = slotWidth + gap;
            float startX = -(slotCount - 1) * spacing * 0.5f;

            for (int i = 0; i < slotCount; i++)
            {
                int slotIndex = i;
                Image image = UiFactory.Panel(hudRoot, "ItemSlot" + i, new Vector2(slotWidth, slotHeight),
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(startX + i * spacing, 42f), SoftColor, true);

                image.raycastTarget = false; // 由 SetItemSlots 按格子是否有道具决定
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.ColorTint;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(0.95f, 0.95f, 0.96f, 1f);
                colors.pressedColor = new Color(0.85f, 0.85f, 0.88f, 1f);
                colors.disabledColor = new Color(0.82f, 0.82f, 0.85f, 0.75f);
                colors.fadeDuration = 0.08f;
                button.colors = colors;
                button.onClick.AddListener(() => OnItemSlotClicked(slotIndex));

                Text title = UiFactory.Label(image.transform, "Title", "空", 24, Ink, TextAnchor.MiddleCenter);
                UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -78f), new Vector2(slotWidth - 12f, 30f));

                Text subtitle = UiFactory.Label(image.transform, "Subtitle", string.Empty, 15, Muted, TextAnchor.UpperCenter);
                UiFactory.SetAnchor(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -106f), new Vector2(slotWidth - 12f, 28f));

                // 道具图标：格子上半部分。获得道具时飞行动画的终点。
                RectTransform iconRect = UiFactory.CreateRect("Icon", image.transform);
                UiFactory.SetAnchor(iconRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -8f), new Vector2(SlotIconSize, SlotIconSize));
                var icon = iconRect.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.enabled = false;

                itemSlots.Add(new ItemSlotView
                {
                    Root = image.gameObject,
                    Button = button,
                    Background = image,
                    Title = title,
                    Subtitle = subtitle,
                    Icon = icon,
                });
            }
        }

        const float SlotIconSize = 66f;

        void OnItemSlotClicked(int index)
        {
            if (game != null)
            {
                game.OnItemSlotClicked(index);
            }
        }

        public void SetItemSlots(List<ItemSlotDisplay> slots)
        {
            lastSlotDisplays = slots;
            for (int i = 0; i < itemSlots.Count; i++)
            {
                ItemSlotView view = itemSlots[i];
                ItemSlotDisplay data = slots != null && i < slots.Count ? slots[i] : null;
                // 道具还在飞向该格子时，先按空格显示，飞到后再显示图标和文字。
                bool empty = data == null || data.Empty || pendingSlots.Contains(i);
                view.Title.text = empty ? "空" : (data.Title ?? string.Empty);
                view.Subtitle.text = empty ? string.Empty : (data.Subtitle ?? string.Empty);
                view.Title.color = empty ? Faint : Ink;
                view.Subtitle.color = empty ? Faint : Muted;
                view.Background.color = empty ? new Color(0.945f, 0.945f, 0.952f, 0.55f) : SoftColor;
                view.Icon.sprite = empty ? null : data.Icon;
                view.Icon.enabled = !empty && data.Icon != null;
                // 没有图标时文字回到格子中间。
                bool hasIcon = view.Icon.enabled;
                view.Title.rectTransform.anchoredPosition = new Vector2(0f, hasIcon ? -78f : -34f);
                view.Subtitle.rectTransform.anchoredPosition = new Vector2(0f, hasIcon ? -106f : -70f);
                // 空道具格不可点击、也不拦截射线（否则底部的空格子会吞掉蓄力按压）；
                // 复活道具需要在坠落时使用，点击只给出提示。
                view.Button.interactable = !empty;
                view.Background.raycastTarget = !empty;
            }
        }

        // ------------------------------------------------------------ 获得道具表现

        List<ItemSlotDisplay> lastSlotDisplays;
        readonly HashSet<int> pendingSlots = new HashSet<int>();
        readonly List<GameObject> gainEffects = new List<GameObject>();

        /// <summary>“恭喜获得神秘道具”的位置：画面中上方，避开道具从台子往上冒的路径。</summary>
        const float GainTextY = 420f;

        /// <summary>
        /// 金色台子获得道具：屏幕中上方飘出“恭喜获得神秘道具”并渐隐（FloatingTextEffect）；道具图标从金色台子里冒出，
        /// 再沿弧线飞进目标道具格（ItemFlyEffect），到达后格子才显示该道具并弹一下（PunchScaleAction）。
        /// </summary>
        public void PlayItemGain(Sprite icon, Vector3 sourceScreenPoint, int slotIndex)
        {
            gainEffects.Add(FloatingTextEffect.Spawn(root, "恭喜获得神秘道具", GainTextY).gameObject);

            if (slotIndex < 0 || slotIndex >= itemSlots.Count)
            {
                return;
            }

            if (icon == null)
            {
                // 没有图标资源时跳过飞行动画，格子直接显示。
                PunchScaleAction.Play(itemSlots[slotIndex].Root.transform);
                return;
            }

            // 道具还在飞时，目标格子先按空格显示。
            pendingSlots.Add(slotIndex);
            SetItemSlots(lastSlotDisplays);
            ItemFlyEffect fly = ItemFlyEffect.Spawn(root, icon, sourceScreenPoint,
                itemSlots[slotIndex].Icon.rectTransform, SlotIconSize, () => OnItemArrived(slotIndex));
            gainEffects.Add(fly.gameObject);
        }

        void OnItemArrived(int slotIndex)
        {
            pendingSlots.Remove(slotIndex);
            SetItemSlots(lastSlotDisplays);
            PunchScaleAction.Play(itemSlots[slotIndex].Root.transform);
        }

        /// <summary>落地加分时在棋子头顶飘出“+N”：combo 为 0（没跳到中心）为白色，否则按连击档位着色、连击越高越醒目。</summary>
        public void ShowScorePop(Camera worldCamera, Vector3 headWorldPosition, int gain, int combo, int comboMax)
        {
            gainEffects.Add(ScorePopEffect.Spawn(root, worldCamera, headWorldPosition, gain, combo, comboMax).gameObject);
        }

        /// <summary>重新开局时清掉还在播放的获得道具表现。</summary>
        public void ClearItemGainEffects()
        {
            for (int i = 0; i < gainEffects.Count; i++)
            {
                if (gainEffects[i] != null)
                {
                    Destroy(gainEffects[i]);
                }
            }

            gainEffects.Clear();
            pendingSlots.Clear();
            for (int i = 0; i < itemSlots.Count; i++)
            {
                PunchScaleAction.Stop(itemSlots[i].Root.transform);
            }
        }

        /// <summary>左下角“分享”：拉起微信转发给朋友；编辑器里只提示。</summary>
        void OnShareClicked()
        {
            if (!WeChatPlatform.Share())
            {
                Toast("分享仅在微信中可用");
            }
        }

        void BuildShareButton(RectTransform hud)
        {
            Button share = UiFactory.CreateButton(hud, "Share", "分享", new Vector2(96f, 96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 44f),
                PillColor, OnShareClicked, 22);
            SetButtonText(share, "分享", 22, Color.white);
            share.image.sprite = UiFactory.RoundedSprite;
            share.image.type = Image.Type.Sliced;
        }

        void BuildChargeBar()
        {
            RectTransform chargeRect = UiFactory.CreateRect("ChargeBar", root);
            UiFactory.SetAnchor(chargeRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 204f), new Vector2(540f, 10f));
            chargeRoot = chargeRect.gameObject;

            Image bg = chargeRect.gameObject.AddComponent<Image>();
            bg.sprite = UiFactory.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.16f, 0.16f, 0.19f, 0.12f);
            bg.raycastTarget = false;

            RectTransform fillRect = UiFactory.CreateRect("Fill", chargeRect);
            UiFactory.Stretch(fillRect);
            chargeFill = fillRect.gameObject.AddComponent<Image>();
            chargeFill.sprite = UiFactory.RoundedSprite;
            chargeFill.type = Image.Type.Filled;
            chargeFill.fillMethod = Image.FillMethod.Horizontal;
            chargeFill.fillAmount = 0f;
            chargeFill.color = Ink;
            chargeFill.raycastTarget = false;

            chargeRoot.SetActive(false);
        }

        // ------------------------------------------------------------ panels

        void BuildDeathPanel()
        {
            deathPanel = CreateModal("DeathPanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(800f, 830f), out RectTransform panel);

            Text title = UiFactory.Label(panel, "Title", "坠落台下", 58, Danger, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(600f, 84f));

            Text label = UiFactory.Label(panel, "ScoreLabel", "本局得分", 26, Muted);
            UiFactory.SetAnchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -154f), new Vector2(400f, 40f));

            deathScoreText = UiFactory.Label(panel, "Score", "0", 104, Ink, TextAnchor.MiddleCenter);
            deathScoreText.fontStyle = FontStyle.Bold;
            UiFactory.SetAnchor(deathScoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -196f), new Vector2(600f, 120f));

            deathInfoText = UiFactory.Label(panel, "Info", "剩余复活次数 0", 26, Muted);
            UiFactory.SetAnchor(deathInfoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -320f), new Vector2(620f, 44f));

            reviveButton = MakeButton(panel, "Revive", "观看广告复活", new Vector2(660f, 120f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -390f),
                Gold, GoldDeep, 34, null);
            reviveLabel = reviveButton.GetComponentInChildren<Text>();

            endButton = MakeButton(panel, "End", "结束本局", new Vector2(660f, 108f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -532f),
                ButtonSoft, Ink, 30, null);

            deathNoteText = UiFactory.Label(panel, "Note", "复活后保留本局分数与增益，回到上一个成功平台", 22, Faint);
            UiFactory.SetAnchor(deathNoteText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(720f, 74f));
        }

        void BuildResultPanel()
        {
            resultPanel = CreateModal("ResultPanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(800f, 860f), out RectTransform panel);

            resultTitleText = UiFactory.Label(panel, "Title", "本局结算", 48, Muted, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(resultTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(600f, 76f));

            Text label = UiFactory.Label(panel, "ScoreLabel", "本局得分", 24, Faint);
            UiFactory.SetAnchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(400f, 38f));

            resultScoreText = UiFactory.Label(panel, "Score", "0", 118, Ink, TextAnchor.MiddleCenter);
            resultScoreText.fontStyle = FontStyle.Bold;
            UiFactory.SetAnchor(resultScoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -192f), new Vector2(700f, 140f));

            resultBestText = UiFactory.Label(panel, "Best", "历史最高 0", 30, Muted);
            UiFactory.SetAnchor(resultBestText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -348f), new Vector2(600f, 44f));

            RectTransform newRecordRect = UiFactory.CreateRect("NewRecord", panel);
            UiFactory.SetAnchor(newRecordRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -408f), new Vector2(600f, 54f));
            newRecordRoot = newRecordRect.gameObject;
            Text newRecord = UiFactory.Label(newRecordRect, "Text", "新纪录！", 38, Gold, TextAnchor.MiddleCenter);
            UiFactory.Stretch(newRecord.rectTransform);
            newRecordRoot.SetActive(false);

            restartButton = MakeButton(panel, "Restart", "再来一局", new Vector2(660f, 120f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f),
                ButtonDark, Color.white, 36, null);
        }

        void BuildPausePanel()
        {
            pausePanel = CreateModal("PausePanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(720f, 620f), out RectTransform panel);

            Text title = UiFactory.Label(panel, "Title", "暂停", 58, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -70f), new Vector2(500f, 90f));

            resumeButton = MakeButton(panel, "Resume", "继续游戏", new Vector2(600f, 120f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -210f),
                ButtonDark, Color.white, 34, null);

            pauseRestartButton = MakeButton(panel, "Restart", "重新开始", new Vector2(600f, 110f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -356f),
                ButtonSoft, Ink, 30, null);

            Text note = UiFactory.Label(panel, "Note", "当前进度不会保存", 22, Faint);
            UiFactory.SetAnchor(note.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(500f, 44f));
        }

        void BuildContinuePanel()
        {
            continuePanel = CreateModal("ContinuePanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(800f, 700f), out RectTransform panel);

            continueTitleText = UiFactory.Label(panel, "Title", "恭喜你帮助小羊成功来到河对岸", 44, Gold,
                TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(continueTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -58f), new Vector2(730f, 84f));
            continueTitleText.fontStyle = FontStyle.Bold;

            continueSubtitleText = UiFactory.Label(panel, "Subtitle", "第 1 关完成，是否继续游戏？", 32, Ink,
                TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(continueSubtitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(680f, 54f));

            continueNoteText = UiFactory.Label(panel, "Note", string.Empty, 23, Faint, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(continueNoteText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -228f), new Vector2(720f, 110f));

            continueButton = MakeButton(panel, "Continue", "继续游戏", new Vector2(660f, 112f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -372f),
                Gold, GoldDeep, 34, null);

            continueExitButton = MakeButton(panel, "Exit", "退出主界面", new Vector2(660f, 104f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -506f),
                ButtonSoft, Ink, 30, null);
        }

        /// <summary>第一次遇到金色台子时的说明弹窗。</summary>
        void BuildGoldTutorialPanel()
        {
            goldTutorialPanel = CreateModal("GoldTutorialPanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(820f, 620f), out RectTransform panel);

            Text title = UiFactory.Label(panel, "Title", "金色台子", 52, Gold, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -62f), new Vector2(700f, 82f));
            title.fontStyle = FontStyle.Bold;

            goldTutorialBodyText = UiFactory.Label(panel, "Body",
                "右侧能量值充满后，下个台子会出现金色台子\n金色台子可以获得神秘道具", 32, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(goldTutorialBodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -196f), new Vector2(740f, 170f));
            goldTutorialBodyText.lineSpacing = 1.4f;

            goldTutorialButton = MakeButton(panel, "Ok", "知道了", new Vector2(600f, 114f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -444f),
                Gold, GoldDeep, 36, null);
        }

        /// <summary>第 8 关点击右侧能量条后的说明弹窗。</summary>
        void BuildEnergyTutorialPanel()
        {
            energyTutorialPanel = CreateModal("EnergyTutorialPanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(820f, 640f), out RectTransform panel);

            Text title = UiFactory.Label(panel, "Title", "能量条", 52, Gold, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -62f), new Vector2(700f, 82f));
            title.fontStyle = FontStyle.Bold;

            energyTutorialBodyText = UiFactory.Label(panel, "Body",
                "小羊获得的积分会转换为能量值\n能量值充满后，会出现金色台子\n金色台子可以获得神秘道具", 32, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(energyTutorialBodyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -214f), new Vector2(740f, 210f));
            energyTutorialBodyText.lineSpacing = 1.35f;

            energyTutorialButton = MakeButton(panel, "Ok", "知道了", new Vector2(600f, 114f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -462f),
                Gold, GoldDeep, 36, null);
        }

        static readonly Color HintGold = new Color(1f, 0.72f, 0.10f, 1f);
        static readonly Color HintGoldOutline = new Color(0.36f, 0.20f, 0.02f, 0.88f);

        void BuildStartPanel()
        {
            // 主界面：全屏背景 bg.png（按屏幕比例等比铺满，多余部分裁掉）+ 标题 / 玩法 / 最高记录 / 开始按钮 / 小提示。
            Image dim = UiFactory.FullScreen(root, "StartPanel", RiverWater.DeepColor);
            startPanel = dim.gameObject;

            Sprite bgSprite = SpriteFactory.LoadStickerSprite("bg");
            if (bgSprite != null)
            {
                RectTransform bgRect = UiFactory.CreateRect("Background", startPanel.transform);
                UiFactory.Stretch(bgRect);
                var bgImage = bgRect.gameObject.AddComponent<Image>();
                bgImage.sprite = bgSprite;
                bgImage.color = Color.white;
                bgImage.raycastTarget = false;
                var fitter = bgRect.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = bgSprite.rect.width / Mathf.Max(1f, bgSprite.rect.height);
            }
            else
            {
                Debug.LogWarning("[UI] 找不到主界面背景 Sticker/bg，使用纯色兜底。");
            }

            // 游戏名：标题图 title.png（“小羊过河”），放在开始按钮上方，保持原图比例。
            Sprite titleSprite = SpriteFactory.LoadStickerSprite("title");
            if (titleSprite != null)
            {
                RectTransform titleRect = UiFactory.CreateRect("Title", startPanel.transform);
                UiFactory.SetAnchor(titleRect, new Vector2(0.5f, 0.69f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(760f, 650f));
                var titleImage = titleRect.gameObject.AddComponent<Image>();
                titleImage.sprite = titleSprite;
                titleImage.preserveAspect = true;
                titleImage.raycastTarget = false;
            }
            else
            {
                Debug.LogWarning("[UI] 找不到标题图 Sticker/title，使用文字标题兜底。");
                Text title = UiFactory.Label(startPanel.transform, "Title", "小羊过河", 138,
                    new Color(1f, 0.55f, 0.15f), TextAnchor.MiddleCenter, true);
                UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 0.87f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(960f, 190f));
                title.fontStyle = FontStyle.Bold;
                UiFactory.AddOutline(title, new Color(1f, 1f, 1f, 0.92f), 4f);
            }

            // 感叹号标志：背景透明，只显示“!”，点击后弹出玩法介绍。
            Button helpButton = UiFactory.CreateButton(startPanel.transform, "HowToPlay", "!", new Vector2(88f, 88f),
                new Vector2(0.83f, 0.87f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(1f, 1f, 1f, 0f), ShowIntro, 64);
            helpButton.image.sprite = null;
            helpButton.image.color = new Color(1f, 1f, 1f, 0f);
            helpButton.transition = Selectable.Transition.None;
            SetButtonText(helpButton, "!", 64, new Color(1f, 0.62f, 0.08f, 1f));
            Text helpLabel = helpButton.GetComponentInChildren<Text>();
            if (helpLabel != null)
            {
                helpLabel.fontStyle = FontStyle.Bold;
                UiFactory.AddOutline(helpLabel, Color.white, 3f);
            }

            // 历史最高记录：直接显示文字，不加额外背景，放在开始游戏按钮下方。
            startBestText = UiFactory.Label(startPanel.transform, "Best", "历史最高记录  0", 36, Ink,
                TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(startBestText.rectTransform, new Vector2(0.5f, 0.16f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(940f, 70f));
            startBestText.fontStyle = FontStyle.Bold;
            UiFactory.AddOutline(startBestText, new Color(1f, 1f, 1f, 0.72f), 2f);

            // 开始游戏按钮：直接使用 start.png 整张图作为按钮外观（图内已包含“开始游戏”文字）。
            RectTransform buttonRect = UiFactory.CreateRect("Start", startPanel.transform);
            UiFactory.SetAnchor(buttonRect, new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 565f));
            var startImage = buttonRect.gameObject.AddComponent<Image>();
            Sprite startSprite = SpriteFactory.LoadStickerSprite("start");
            if (startSprite != null)
            {
                startImage.sprite = startSprite;
                startImage.preserveAspect = true;
            }
            else
            {
                Debug.LogWarning("[UI] 找不到开始按钮图 Sticker/start，使用纯色按钮兜底。");
                startImage.sprite = UiFactory.RoundedSprite;
                startImage.type = Image.Type.Sliced;
                startImage.color = ButtonDark;
                Text fallbackLabel = UiFactory.Label(buttonRect, "Label", "开始游戏", 42, Color.white,
                    TextAnchor.MiddleCenter, true);
                UiFactory.Stretch(fallbackLabel.rectTransform);
            }

            startImage.raycastTarget = true;
            startButton = buttonRect.gameObject.AddComponent<Button>();
            startButton.targetGraphic = startImage;
            startButton.transition = Selectable.Transition.ColorTint;
            var buttonColors = startButton.colors;
            buttonColors.normalColor = Color.white;
            buttonColors.highlightedColor = new Color(0.95f, 0.96f, 1f, 1f);
            buttonColors.pressedColor = new Color(0.84f, 0.85f, 0.92f, 1f);
            buttonColors.selectedColor = Color.white;
            buttonColors.fadeDuration = 0.08f;
            startButton.colors = buttonColors;
            // 触碰时按钮放大并向上抬起，松开回落。
            UiRaisePressEffect.Attach(startButton.gameObject, 1.08f, 14f);

            // 小提示（金色）。
            Text hint = UiFactory.Label(startPanel.transform, "Hint", "小提示：落在台子中心可以触发连击加分",
                27, HintGold, TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(hint.rectTransform, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 50f));
            hint.fontStyle = FontStyle.Bold;
            UiFactory.AddOutline(hint, HintGoldOutline, 1.5f);

            BuildIntroPopup();
        }

        /// <summary>玩法介绍弹窗：默认隐藏，点击主界面的感叹号后弹出，点击关闭按钮或暗色遮罩收起。</summary>
        void BuildIntroPopup()
        {
            RectTransform popupRoot = UiFactory.CreateRect("IntroPopup", startPanel.transform);
            UiFactory.Stretch(popupRoot);
            introPopup = popupRoot.gameObject;

            Image dim = UiFactory.FullScreen(popupRoot, "Dim", new Color(0.04f, 0.12f, 0.20f, 0.46f));
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.targetGraphic = dim;
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(HideIntro);

            RectTransform shadow = UiFactory.CreateRect("IntroShadow", popupRoot);
            UiFactory.SetAnchor(shadow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -10f), new Vector2(810f, 510f));
            var shadowImage = shadow.gameObject.AddComponent<Image>();
            shadowImage.sprite = UiFactory.RoundedSprite;
            shadowImage.type = Image.Type.Sliced;
            shadowImage.color = new Color(0f, 0f, 0f, 0.16f);
            shadowImage.raycastTarget = false;

            Image panelImage = UiFactory.Panel(popupRoot, "IntroPanel", new Vector2(790f, 490f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Color(1f, 1f, 1f, 0.985f), true);
            panelImage.raycastTarget = true;
            RectTransform panel = panelImage.rectTransform;

            Text introTitle = UiFactory.Label(panel, "IntroTitle", "玩法介绍", 44, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(introTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(680f, 62f));
            introTitle.fontStyle = FontStyle.Bold;

            Text introText = UiFactory.Label(panel, "IntroText",
                "长按屏幕蓄力，松手起跳\n小羊会自动朝下一块台子跳去\n落在台子中心可触发连击加分",
                29, new Color(0.28f, 0.31f, 0.38f, 1f), TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(introText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(700f, 240f));
            introText.lineSpacing = 1.22f;

            MakeButton(panel, "Close", "知道了", new Vector2(330f, 88f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f),
                ButtonDark, Color.white, 32, HideIntro);

            introPopup.SetActive(false);
        }

        void ShowIntro()
        {
            if (introPopup != null)
            {
                introPopup.SetActive(true);
            }
        }

        void HideIntro()
        {
            if (introPopup != null)
            {
                introPopup.SetActive(false);
            }
        }

        void BuildAdPanel()
        {
            adPanel = CreateModal("AdPanel", new Color(0.08f, 0.08f, 0.1f, 0.42f),
                new Vector2(740f, 470f), out RectTransform panel);

            adTitleText = UiFactory.Label(panel, "Title", "激励视频", 42, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(adTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -60f), new Vector2(650f, 64f));

            adSubtitleText = UiFactory.Label(panel, "Subtitle", string.Empty, 23, Muted, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(adSubtitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -136f), new Vector2(670f, 160f));

            RectTransform bar = UiFactory.CreateRect("ProgressBg", panel);
            UiFactory.SetAnchor(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 82f), new Vector2(600f, 14f));
            Image bg = bar.gameObject.AddComponent<Image>();
            bg.sprite = UiFactory.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.16f, 0.16f, 0.19f, 0.1f);
            bg.raycastTarget = false;

            RectTransform fill = UiFactory.CreateRect("ProgressFill", bar);
            UiFactory.Stretch(fill);
            adProgressFill = fill.gameObject.AddComponent<Image>();
            adProgressFill.sprite = UiFactory.RoundedSprite;
            adProgressFill.type = Image.Type.Filled;
            adProgressFill.fillMethod = Image.FillMethod.Horizontal;
            adProgressFill.fillAmount = 0f;
            adProgressFill.color = Gold;
            adProgressFill.raycastTarget = false;

            Text tip = UiFactory.Label(panel, "Tip", "广告播放完成后才发放奖励", 21, Faint);
            UiFactory.SetAnchor(tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 36f), new Vector2(600f, 38f));
        }

        void BuildToast()
        {
            Image toastBg = UiFactory.FullScreen(root, "Toast", Color.clear);
            // 全屏 Toast 只负责显示，明确关闭射线检测，避免淡出期间挡住蓄力按压。
            toastBg.raycastTarget = false;
            toastRoot = toastBg.gameObject;
            toastGroup = toastRoot.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;

            RectTransform pill = UiFactory.CreateRect("ToastPill", toastRoot.transform);
            UiFactory.SetAnchor(pill, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 340f), new Vector2(640f, 76f));
            var bg = pill.gameObject.AddComponent<Image>();
            bg.sprite = UiFactory.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.16f, 0.16f, 0.19f, 0.88f);
            bg.raycastTarget = false;

            toastText = UiFactory.Label(pill, "ToastText", string.Empty, 27, Color.white);
            UiFactory.Stretch(toastText.rectTransform, 24f, 24f, 6f, 6f);

            toastRoot.SetActive(false);
        }

        // ------------------------------------------------------------ helpers

        Button MakeButton(Transform parent, string name, string text, Vector2 size, Vector2 anchor, Vector2 pivot,
            Vector2 position, Color background, Color textColor, int fontSize, Action onClick)
        {
            Button button = UiFactory.CreateButton(parent, name, text, size, anchor, pivot, position,
                background, onClick, fontSize);
            SetButtonText(button, text, fontSize, textColor);
            return button;
        }

        static void SetButtonText(Button button, string text, int fontSize, Color color)
        {
            Text label = button.GetComponentInChildren<Text>();
            if (label == null)
            {
                return;
            }

            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
        }

        GameObject CreateModal(string name, Color dimColor, Vector2 panelSize, out RectTransform panel)
        {
            Image dim = UiFactory.FullScreen(root, name, dimColor);
            RectTransform dimRect = dim.rectTransform;

            RectTransform shadow = UiFactory.CreateRect("CardShadow", dimRect);
            UiFactory.SetAnchor(shadow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -16f), panelSize + new Vector2(18f, 18f));
            var shadowImage = shadow.gameObject.AddComponent<Image>();
            shadowImage.sprite = UiFactory.RoundedSprite;
            shadowImage.type = Image.Type.Sliced;
            shadowImage.color = new Color(0f, 0f, 0f, 0.09f);
            shadowImage.raycastTarget = false;

            Image panelImage = UiFactory.Panel(dimRect, "Panel", panelSize,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                PanelColor, true);
            panel = panelImage.rectTransform;

            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        // ------------------------------------------------------------ public

        public void SetHud(int score, int best, int combo, string buffs, int levelId = 0, int skippedPlatforms = 0,
            int energy = 0, int energyMax = 0)
        {
            if (scoreText != null)
            {
                scoreText.text = score.ToString();
            }

            if (bestText != null)
            {
                bestText.text = "最高 " + best;
            }

            if (levelText != null)
            {
                levelText.text = levelId > 0 ? "第 " + levelId + " 关" : string.Empty;
            }

            if (skipText != null)
            {
                skipText.text = "跳过 " + skippedPlatforms + " 台";
            }

            SetEnergy(energy, energyMax);

            if (comboText != null)
            {
                bool show = combo > 0;
                if (comboText.gameObject.activeSelf != show)
                {
                    comboText.gameObject.SetActive(show);
                }

                comboText.text = "连击 ×" + combo;
            }

            if (buffText != null)
            {
                bool show = !string.IsNullOrEmpty(buffs);
                if (buffText.gameObject.activeSelf != show)
                {
                    buffText.gameObject.SetActive(show);
                }

                buffText.text = buffs;
            }
        }

        public void SetChargeVisible(bool visible)
        {
            if (chargeRoot != null && chargeRoot.activeSelf != visible)
            {
                chargeRoot.SetActive(visible);
            }

            if (hintText != null)
            {
                hintText.gameObject.SetActive(!visible);
            }
        }

        public void SetCharge(float t)
        {
            if (chargeFill == null)
            {
                return;
            }

            t = Mathf.Clamp01(t);
            chargeFill.fillAmount = t;
            chargeFill.color = Color.Lerp(Ink, Gold, t);
        }

        public void ShowStart(Action onStart, int best, int levelId = 0, int levelCount = 0)
        {
            HideAllModals();
            if (startBestText != null)
            {
                // 主界面不显示总关卡数，只显示当前关卡。
                startBestText.text = "历史最高记录  <color=#C98A12>" + best + "</color>"
                                     + (levelId > 0 ? "    第 " + levelId + " 关" : string.Empty);
            }

            startButton.onClick.RemoveAllListeners();
            if (onStart != null)
            {
                startButton.onClick.AddListener(() => onStart());
            }

            if (hudRoot != null)
            {
                hudRoot.gameObject.SetActive(false);
            }

            HideIntro();
            startPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideStart()
        {
            HideIntro();
            if (startPanel != null)
            {
                startPanel.SetActive(false);
            }

            if (hudRoot != null)
            {
                hudRoot.gameObject.SetActive(true);
            }
        }

        public void ShowDeath(int score, int reviveItemCount, bool reviveAdReady, Action onRevive, Action onEnd,
            bool adEnabled = true)
        {
            deathScoreText.text = score.ToString();
            deathInfoText.text = "复活道具 ×" + reviveItemCount;

            bool canRevive = reviveItemCount > 0;
            reviveButton.gameObject.SetActive(canRevive);
            reviveButton.interactable = canRevive && reviveAdReady;

            if (canRevive)
            {
                if (adEnabled)
                {
                    reviveLabel.text = reviveAdReady
                        ? "看广告使用复活道具（剩 " + reviveItemCount + " 个）"
                        : "广告未就绪（剩 " + reviveItemCount + " 个）";
                    deathNoteText.text = "观看完整广告后消耗复活道具，回到上一个成功平台";
                }
                else
                {
                    reviveLabel.text = "使用复活道具（剩 " + reviveItemCount + " 个）";
                    deathNoteText.text = "消耗复活道具，回到上一个成功平台";
                }

                deathNoteText.gameObject.SetActive(true);
            }
            else
            {
                deathNoteText.gameObject.SetActive(false);
            }

            reviveButton.onClick.RemoveAllListeners();
            if (onRevive != null)
            {
                reviveButton.onClick.AddListener(() => onRevive());
            }

            endButton.onClick.RemoveAllListeners();
            if (onEnd != null)
            {
                endButton.onClick.AddListener(() => onEnd());
            }

            Vector2 endPos = canRevive ? new Vector2(0f, -532f) : new Vector2(0f, -400f);
            UiFactory.SetAnchor(endButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), endPos, new Vector2(660f, 108f));

            deathPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideDeath()
        {
            if (deathPanel != null)
            {
                deathPanel.SetActive(false);
            }
        }

        public void ShowResult(int score, int best, bool newRecord, Action onRestart, bool stageCleared = false)
        {
            if (resultTitleText != null)
            {
                resultTitleText.text = stageCleared ? "恭喜通关！" : "本局结算";
                resultTitleText.color = stageCleared ? Gold : Muted;
            }

            resultScoreText.text = score.ToString();
            resultBestText.text = "历史最高 " + best;
            newRecordRoot.SetActive(newRecord);

            restartButton.onClick.RemoveAllListeners();
            if (onRestart != null)
            {
                restartButton.onClick.AddListener(() => onRestart());
            }

            resultPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideResult()
        {
            if (resultPanel != null)
            {
                resultPanel.SetActive(false);
            }
        }

        public void ShowPause(Action onResume, Action onRestart)
        {
            resumeButton.onClick.RemoveAllListeners();
            if (onResume != null)
            {
                resumeButton.onClick.AddListener(() => onResume());
            }

            pauseRestartButton.onClick.RemoveAllListeners();
            if (onRestart != null)
            {
                pauseRestartButton.onClick.AddListener(() => onRestart());
            }

            pausePanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HidePause()
        {
            if (pausePanel != null)
            {
                pausePanel.SetActive(false);
            }
        }

        /// <summary>完成一关后的“是否继续游戏”弹窗。</summary>
        public void ShowContinue(int clearedLevelId, int nextLevelId, Action onContinue, Action onExit)
        {
            if (continuePanel == null)
            {
                return;
            }

            if (continueTitleText != null)
            {
                continueTitleText.text = "恭喜你帮助小羊成功来到河对岸";
            }

            if (continueSubtitleText != null)
            {
                continueSubtitleText.text = "第 " + clearedLevelId + " 关完成，是否继续游戏？";
            }

            if (continueNoteText != null)
            {
                continueNoteText.text = "继续：从第 " + nextLevelId + " 关岸边起点重新起跳\n退出：返回主界面，点击开始游戏将从第 " + nextLevelId + " 关岸边起点开始";
            }

            continueButton.onClick.RemoveAllListeners();
            if (onContinue != null)
            {
                continueButton.onClick.AddListener(() => onContinue());
            }

            continueExitButton.onClick.RemoveAllListeners();
            if (onExit != null)
            {
                continueExitButton.onClick.AddListener(() => onExit());
            }

            continuePanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideContinue()
        {
            if (continuePanel != null)
            {
                continuePanel.SetActive(false);
            }
        }

        /// <summary>第一次遇到金色台子时弹出说明弹窗。</summary>
        public void ShowGoldTutorial(Action onClose)
        {
            if (goldTutorialPanel == null)
            {
                return;
            }

            if (goldTutorialBodyText != null)
            {
                goldTutorialBodyText.text = "右侧能量值充满后，下个台子会出现金色台子\n金色台子可以获得神秘道具";
            }

            goldTutorialButton.onClick.RemoveAllListeners();
            if (onClose != null)
            {
                goldTutorialButton.onClick.AddListener(() => onClose());
            }

            goldTutorialPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideGoldTutorial()
        {
            if (goldTutorialPanel != null)
            {
                goldTutorialPanel.SetActive(false);
            }
        }

        /// <summary>第 8 关点击能量条后的说明弹窗：积分转换为能量值，充满出现金色台子，金色台子获得神秘道具。</summary>
        public void ShowEnergyTutorial(Action onClose)
        {
            if (energyTutorialPanel == null)
            {
                return;
            }

            if (energyTutorialBodyText != null)
            {
                energyTutorialBodyText.text = "小羊获得的积分会转换为能量值\n能量值充满后，会出现金色台子\n金色台子可以获得神秘道具";
            }

            energyTutorialButton.onClick.RemoveAllListeners();
            if (onClose != null)
            {
                energyTutorialButton.onClick.AddListener(() => onClose());
            }

            energyTutorialPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideEnergyTutorial()
        {
            if (energyTutorialPanel != null)
            {
                energyTutorialPanel.SetActive(false);
            }
        }

        public void ShowAd(string title, string subtitle)
        {
            adTitleText.text = title;
            adSubtitleText.text = subtitle;
            adProgressFill.fillAmount = 0f;
            adPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void SetAdProgress(float t)
        {
            if (adProgressFill != null)
            {
                adProgressFill.fillAmount = Mathf.Clamp01(t);
            }
        }

        public void HideAd()
        {
            if (adPanel != null)
            {
                adPanel.SetActive(false);
            }
        }

        public void Toast(string message)
        {
            if (toastRoot == null)
            {
                return;
            }

            toastText.text = message;
            toastRoot.SetActive(true);
            toastGroup.alpha = 1f;
            if (toastRoutine != null)
            {
                StopCoroutine(toastRoutine);
            }

            toastRoutine = StartCoroutine(ToastRoutine());
        }

        IEnumerator ToastRoutine()
        {
            float hold = game.Config.toastSeconds;
            yield return new WaitForSecondsRealtime(hold);
            float t = 0f;
            while (t < 0.28f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = 1f - Mathf.Clamp01(t / 0.28f);
                yield return null;
            }

            toastRoot.SetActive(false);
            toastRoutine = null;
        }

        public void HideAllModals()
        {
            HideStart();
            HideDeath();
            HideResult();
            HidePause();
            HideContinue();
            HideGoldTutorial();
            HideEnergyTutorial();
            HideEnergyBarGuide();
            HideAd();
        }
    }
}

