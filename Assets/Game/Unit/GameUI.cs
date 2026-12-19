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
        static readonly Color Danger = new Color(0.76f, 0.29f, 0.27f, 1f);
        static readonly Color PillColor = new Color(0.55f, 0.56f, 0.61f, 0.78f);
        static readonly Color ButtonDark = new Color(0.20f, 0.20f, 0.24f, 1f);
        static readonly Color ButtonSoft = new Color(0.92f, 0.92f, 0.93f, 1f);

        GameManager game;
        RectTransform root;
        RectTransform hudRoot;
        Text scoreText;
        Text bestText;
        Text comboText;
        Text buffText;
        Text hintText;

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

            scoreText = UiFactory.Label(hud, "Score", "0", 96, Ink, TextAnchor.MiddleLeft);
            UiFactory.SetAnchor(scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(54f, -110f), new Vector2(340f, 130f));
            scoreText.horizontalOverflow = HorizontalWrapMode.Overflow;
            scoreText.fontStyle = FontStyle.Bold;

            bestText = UiFactory.Label(hud, "Best", "最高 0", 26, Faint, TextAnchor.MiddleLeft);
            UiFactory.SetAnchor(bestText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -248f), new Vector2(620f, 42f));

            buffText = UiFactory.Label(hud, "Buffs", string.Empty, 24, Gold, TextAnchor.UpperLeft);
            UiFactory.SetAnchor(buffText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(58f, -300f), new Vector2(620f, 260f));

            comboText = UiFactory.Label(hud, "Combo", string.Empty, 42, Gold, TextAnchor.MiddleCenter, true);
            UiFactory.SetAnchor(comboText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -190f), new Vector2(360f, 72f));
            comboText.gameObject.SetActive(false);

            hintText = UiFactory.Label(hud, "Hint", "长按蓄力 · 松手跳跃", 24, Faint, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 256f), new Vector2(900f, 46f));

            BuildShareButton(hud);
            BuildAudioButtons(hud);
#if UNITY_EDITOR
            BuildDebugSureJumpButton(hud);
#endif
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
                // 空道具格不可点击；复活道具需要在坠落时使用，点击只给出提示。
                view.Button.interactable = !empty;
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

        static readonly Color HintGold = new Color(1f, 0.72f, 0.10f, 1f);
        static readonly Color HintGoldOutline = new Color(0.36f, 0.20f, 0.02f, 0.88f);

        void BuildStartPanel()
        {
            // 主界面：全屏背景 bg.png（按屏幕比例等比铺满，多余部分裁掉）+ 标题 / 玩法 / 最高记录 / 开始按钮 / 小提示。
            Image dim = UiFactory.FullScreen(root, "StartPanel", RiverWater.DeepColor);
            startPanel = dim.gameObject;

            Sprite bgSprite = Resources.Load<Sprite>("UI/bg");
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
                Debug.LogWarning("[UI] 找不到主界面背景 Resources/UI/bg，使用纯色兜底。");
            }

            // 游戏名：标题图 title.png（“小羊过河”），放在开始按钮上方，保持原图比例。
            Sprite titleSprite = Resources.Load<Sprite>("UI/title");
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
                Debug.LogWarning("[UI] 找不到标题图 Resources/UI/title，使用文字标题兜底。");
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
                Vector2.zero, new Vector2(760f, 70f));
            startBestText.fontStyle = FontStyle.Bold;
            UiFactory.AddOutline(startBestText, new Color(1f, 1f, 1f, 0.72f), 2f);

            // 开始游戏按钮：直接使用 start.png 整张图作为按钮外观（图内已包含“开始游戏”文字）。
            RectTransform buttonRect = UiFactory.CreateRect("Start", startPanel.transform);
            UiFactory.SetAnchor(buttonRect, new Vector2(0.5f, 0.31f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 565f));
            var startImage = buttonRect.gameObject.AddComponent<Image>();
            Sprite startSprite = Resources.Load<Sprite>("UI/start");
            if (startSprite != null)
            {
                startImage.sprite = startSprite;
                startImage.preserveAspect = true;
            }
            else
            {
                Debug.LogWarning("[UI] 找不到开始按钮图 Resources/UI/start，使用纯色按钮兜底。");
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
                "长按屏幕蓄力，松手起跳\n小羊会自动朝下一块台子跳去\n落在台子中心可触发连击加分\n踩到金色台子可获得神秘道具",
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
            toastRoot = UiFactory.FullScreen(root, "Toast", Color.clear).gameObject;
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

        public void SetHud(int score, int best, int combo, string buffs)
        {
            if (scoreText != null)
            {
                scoreText.text = score.ToString();
            }

            if (bestText != null)
            {
                bestText.text = "最高 " + best;
            }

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

        public void ShowStart(Action onStart, int best)
        {
            HideAllModals();
            if (startBestText != null)
            {
                startBestText.text = "历史最高记录  <color=#C98A12>" + best + "</color>";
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
            HideAd();
        }
    }
}

