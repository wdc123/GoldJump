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
        class GoldCard
        {
            public GameObject Root;
            public Text Title;
            public Text Description;
            public Button Button;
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

        GameObject goldPanel;
        readonly List<GoldCard> goldCards = new List<GoldCard>();
        Button goldCloseButton;

        GameObject deathPanel;
        Text deathScoreText;
        Text deathInfoText;
        Button reviveButton;
        Text reviveLabel;
        Text deathNoteText;
        Button endButton;

        GameObject resultPanel;
        Text resultScoreText;
        Text resultBestText;
        GameObject newRecordRoot;
        Button restartButton;

        GameObject pausePanel;
        Button resumeButton;
        Button pauseRestartButton;

        GameObject startPanel;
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
            BuildChargeBar();
            BuildGoldPanel();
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
                new Vector2(0f, 152f), new Vector2(900f, 46f));

            BuildTopPill(hud);
            BuildShareButton(hud);
        }

        void BuildTopPill(RectTransform hud)
        {
            RectTransform pill = UiFactory.CreateRect("TopPill", hud);
            UiFactory.SetAnchor(pill, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-38f, -70f), new Vector2(246f, 86f));
            var bg = pill.gameObject.AddComponent<Image>();
            bg.sprite = UiFactory.RoundedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = PillColor;
            bg.raycastTarget = true;

            Button pause = UiFactory.CreateButton(pill, "Pause", "Ⅱ", new Vector2(110f, 70f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f),
                new Color(1f, 1f, 1f, 0.001f), () => game.OnPauseClicked(), 30);
            SetButtonText(pause, "Ⅱ", 30, Color.white);

            Button info = UiFactory.CreateButton(pill, "Info", "···", new Vector2(110f, 70f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f),
                new Color(1f, 1f, 1f, 0.001f), () => Toast("长按蓄力，松手跳到下一块台子"), 30);
            SetButtonText(info, "···", 30, Color.white);
        }

        void BuildShareButton(RectTransform hud)
        {
            Button share = UiFactory.CreateButton(hud, "Share", "分享", new Vector2(96f, 96f),
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 44f),
                PillColor, () => Toast("分享功能待接入"), 22);
            SetButtonText(share, "分享", 22, Color.white);
            share.image.sprite = UiFactory.RoundedSprite;
            share.image.type = Image.Type.Sliced;
        }

        void BuildChargeBar()
        {
            RectTransform chargeRect = UiFactory.CreateRect("ChargeBar", root);
            UiFactory.SetAnchor(chargeRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 104f), new Vector2(540f, 10f));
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

        void BuildGoldPanel()
        {
            goldPanel = CreateModal("GoldPanel", new Color(0.08f, 0.08f, 0.1f, 0.32f),
                new Vector2(880f, 1120f), out RectTransform panel);

            Text title = UiFactory.Label(panel, "Title", "金色台子", 58, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -64f), new Vector2(700f, 90f));

            Text subtitle = UiFactory.Label(panel, "Subtitle", "选择一项增益 · 观看完整广告后生效", 26, Muted);
            UiFactory.SetAnchor(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -142f), new Vector2(760f, 44f));

            for (int i = 0; i < 3; i++)
            {
                goldCards.Add(CreateGoldCard(panel, i));
            }

            goldCloseButton = MakeButton(panel, "Close", "放弃增益", new Vector2(360f, 78f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f),
                new Color(1f, 1f, 1f, 0.001f), Muted, 26, null);
        }

        GoldCard CreateGoldCard(RectTransform parent, int index)
        {
            Image image = UiFactory.Panel(parent, "Card" + index, new Vector2(760f, 182f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -198f - index * 198f), SoftColor, true);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.96f, 0.96f, 0.97f, 1f);
            colors.pressedColor = new Color(0.88f, 0.88f, 0.9f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Image accent = UiFactory.Panel(image.transform, "Accent", new Vector2(7f, 118f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), Gold, false);
            accent.raycastTarget = false;

            Text title = UiFactory.Label(image.transform, "CardTitle", "增益", 36, Ink, TextAnchor.MiddleLeft);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(60f, -28f), new Vector2(640f, 50f));

            Text desc = UiFactory.Label(image.transform, "CardDesc", string.Empty, 23, Muted, TextAnchor.UpperLeft);
            UiFactory.SetAnchor(desc.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(60f, -84f), new Vector2(650f, 74f));

            return new GoldCard { Root = image.gameObject, Title = title, Description = desc, Button = button };
        }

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

            Text title = UiFactory.Label(panel, "Title", "本局结算", 48, Muted, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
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

        void BuildStartPanel()
        {
            // 全屏浅色底 + 中间白色卡片，保持和 demo 一样的干净留白。
            Image dim = UiFactory.FullScreen(root, "StartPanel", new Color(0.845f, 0.85f, 0.875f, 1f));
            startPanel = dim.gameObject;

            RectTransform shadow = UiFactory.CreateRect("CardShadow", startPanel.transform);
            UiFactory.SetAnchor(shadow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(830f, 1010f));
            var shadowImage = shadow.gameObject.AddComponent<Image>();
            shadowImage.sprite = UiFactory.RoundedSprite;
            shadowImage.type = Image.Type.Sliced;
            shadowImage.color = new Color(0f, 0f, 0f, 0.08f);
            shadowImage.raycastTarget = false;

            Image panelImage = UiFactory.Panel(startPanel.transform, "StartCard", new Vector2(810f, 990f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PanelColor, true);
            RectTransform panel = panelImage.rectTransform;

            Text title = UiFactory.Label(panel, "Title", "跃光", 118, Ink, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -120f), new Vector2(700f, 160f));

            Text subtitle = UiFactory.Label(panel, "Subtitle",
                "长按蓄力 · 松手跳跃\n棋子会自动朝下一块台子起跳", 30, Muted, TextAnchor.MiddleCenter);
            UiFactory.SetAnchor(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -320f), new Vector2(720f, 150f));

            startBestText = UiFactory.Label(panel, "Best", "历史最高 0", 26, Faint);
            UiFactory.SetAnchor(startBestText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -494f), new Vector2(600f, 44f));

            startButton = MakeButton(panel, "Start", "开始游戏", new Vector2(620f, 122f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -600f),
                ButtonDark, Color.white, 38, null);

            Text hint = UiFactory.Label(panel, "Hint", "落在台子中心可以触发连击加分", 23, Faint);
            UiFactory.SetAnchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 66f), new Vector2(700f, 46f));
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
                new Vector2(0f, 240f), new Vector2(640f, 76f));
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
                startBestText.text = "历史最高 " + best;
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

            startPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideStart()
        {
            if (startPanel != null)
            {
                startPanel.SetActive(false);
            }

            if (hudRoot != null)
            {
                hudRoot.gameObject.SetActive(true);
            }
        }

        public void ShowGoldPanel(List<BuffOption> options, Action<BuffType> onPick, Action onClose)
        {
            for (int i = 0; i < goldCards.Count; i++)
            {
                GoldCard card = goldCards[i];
                bool show = options != null && i < options.Count;
                card.Root.SetActive(show);
                if (!show)
                {
                    continue;
                }

                BuffOption option = options[i];
                card.Title.text = option.Title;
                card.Description.text = option.Description;
                card.Button.onClick.RemoveAllListeners();
                BuffType type = option.Type;
                card.Button.onClick.AddListener(() => onPick(type));
            }

            goldCloseButton.onClick.RemoveAllListeners();
            if (onClose != null)
            {
                goldCloseButton.onClick.AddListener(() => onClose());
            }

            goldPanel.SetActive(true);
            SetChargeVisible(false);
        }

        public void HideGoldPanel()
        {
            if (goldPanel != null)
            {
                goldPanel.SetActive(false);
            }
        }

        public void ShowDeath(int score, int revivesLeft, bool reviveReady, Action onRevive, Action onEnd)
        {
            deathScoreText.text = score.ToString();
            deathInfoText.text = "剩余复活次数 " + revivesLeft;

            bool canRevive = revivesLeft > 0;
            reviveButton.gameObject.SetActive(canRevive);
            reviveButton.interactable = reviveReady;

            if (canRevive)
            {
                reviveLabel.text = reviveReady
                    ? "观看广告复活（剩 " + revivesLeft + " 次）"
                    : "广告未就绪（剩 " + revivesLeft + " 次）";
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

        public void ShowResult(int score, int best, bool newRecord, Action onRestart)
        {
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
            float hold = game != null && game.Config != null ? game.Config.toastSeconds : 1.1f;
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
            HideGoldPanel();
            HideDeath();
            HideResult();
            HidePause();
            HideAd();
        }
    }
}

