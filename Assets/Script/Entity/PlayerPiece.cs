using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 棋子实体（等距 3D 小绵羊）：只负责模型搭建、逻辑位置和姿态部件。
    /// 蓄力、转向、跳跃、坠落等动作和影子特效在 Action 目录（ChargeAction / TurnAction / JumpAction / FallAction / PawnShadowEffect）。
    /// 层级：Player（位置）→ Facing（朝向）→ Visual（蓄力形变 / 坠落翻转）→ Spin（跳跃姿态）→ 模型。
    /// </summary>
    public class PlayerPiece : MonoBehaviour
    {
        /// <summary>翻滚枢轴高度：放在棋子中心附近，跳跃时绕中心转动，而不是绕底座甩动。</summary>
        const float PivotY = 0.28f;

        /// <summary>贴图棋子的绘制顺序：在台子贴图、影子、小青草之后，中心命中光圈（20）之前。</summary>
        const int SpriteSortingOrder = 35;

        /// <summary>棋子贴图原图里角色脸朝屏幕左边（sheep.png）；朝右跳时左右翻转。</summary>
        const bool SpriteArtFacesLeft = true;

        SpriteRenderer spriteRenderer;
        Sprite openEyeSprite;
        Sprite closedEyeSprite;
        Animator spriteAnimator;

        /// <summary>眨眼动画控制器（Animator/SheepBlink.controller）；没有资源时为 null，BlinkAction 走手动切换贴图兜底。</summary>
        public Animator SpriteAnimator
        {
            get { return spriteAnimator; }
        }

        Vector2 logicalPosition;

        /// <summary>逻辑平面位置（二维），落点判定使用。</summary>
        public Vector2 Position
        {
            get { return logicalPosition; }
        }

        /// <summary>朝向层：只做绕竖直轴的转向。</summary>
        public Transform Facing { get; private set; }

        /// <summary>形变层：蓄力压扁、坠落翻转。</summary>
        public Transform Visual { get; private set; }

        /// <summary>姿态层：跳跃时的俯仰 / 翻滚。</summary>
        public Transform Spin { get; private set; }

        /// <summary>整体缩放（pawnScale）。</summary>
        public float BaseScale { get; private set; }

        /// <summary>是否使用配置的贴图棋子（贴图棋子始终正对相机，不转向）。</summary>
        public bool UsesSprite { get; private set; }

        /// <summary>是否站在台面上：跳跃、坠落过程中为 false（由 JumpAction / FallAction 设置，ResetTo 恢复为 true）。</summary>
        public bool Grounded { get; set; }

        /// <summary>是否可见（开始页隐藏）。</summary>
        public bool Visible { get; private set; }

        public static PlayerPiece Create(Transform parent, ConstConfig config)
        {
            var root = new GameObject("Player");
            root.transform.SetParent(parent, false);
            var piece = root.AddComponent<PlayerPiece>();
            piece.BaseScale = config.pawnScale;
            piece.Visible = true;
            piece.BuildVisuals(config);
            return piece;
        }

        /// <summary>动作驱动逻辑位置（跳跃过程中更新），同时把实体放到对应的世界位置（台面高度）。</summary>
        public void SetLogicalPosition(Vector2 position, float height = 0f)
        {
            logicalPosition = position;
            transform.position = IsoWorld.ToWorld(position) + Vector3.up * height;
        }

        /// <summary>恢复站立姿态（不改位置）。</summary>
        public void ResetPose()
        {
            Visual.localPosition = Vector3.zero;
            Visual.localRotation = Quaternion.identity;
            Visual.localScale = Vector3.one * BaseScale;
            Spin.localRotation = Quaternion.identity;
            Spin.localScale = Vector3.one;
        }

        public void ResetTo(Vector2 position)
        {
            gameObject.SetActive(true);
            Visible = true;
            SetLogicalPosition(position);
            ResetPose();
            Grounded = true;
        }

        /// <summary>眨眼：pawnBlinkResourcePath 为空时不眨眼；配置了但找不到资源或尺寸与睁眼图不一致时抛出 ConfigException。</summary>
        void SetupBlink(Sprite openSprite, ConstConfig config)
        {
            if (string.IsNullOrWhiteSpace(config.pawnBlinkResourcePath))
            {
                return;
            }

            Sprite closedSprite = SpriteFactory.LoadPawnSprite(config.pawnBlinkResourcePath);
            if (closedSprite == null)
            {
                throw new ConfigException("pawnBlinkResourcePath 配置的闭眼贴图找不到：" + config.pawnBlinkResourcePath);
            }

            if (closedSprite.texture.width != openSprite.texture.width || closedSprite.texture.height != openSprite.texture.height)
            {
                throw new ConfigException("闭眼贴图 " + config.pawnBlinkResourcePath + " 的尺寸必须和睁眼贴图 "
                                          + config.pawnResourcePath + " 一致（两张图要对齐）");
            }

            openEyeSprite = openSprite;
            closedEyeSprite = closedSprite;

            // 眨眼动作使用 Animator/SheepBlink.anim + SheepBlink.controller（关键帧切换睁眼/闭眼贴图）。
            AssetLibrary library = AssetLibrary.Instance;
            if (spriteRenderer != null && library != null && library.sheepBlinkController != null)
            {
                spriteAnimator = spriteRenderer.gameObject.AddComponent<Animator>();
                spriteAnimator.runtimeAnimatorController = library.sheepBlinkController;
                spriteAnimator.applyRootMotion = false;
                spriteAnimator.updateMode = AnimatorUpdateMode.Normal;
                spriteAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            BlinkAction.Attach(this, config);
        }

        /// <summary>切换睁眼 / 闭眼贴图（BlinkAction 调用）。</summary>
        public void SetEyesClosed(bool eyesClosed)
        {
            if (spriteRenderer != null && closedEyeSprite != null)
            {
                spriteRenderer.sprite = eyesClosed ? closedEyeSprite : openEyeSprite;
            }
        }

        /// <summary>贴图棋子朝向：按逻辑方向在屏幕上偏左还是偏右，左右翻转贴图，让角色脸朝跳跃方向。</summary>
        public void FaceSpriteTowards(Vector2 logicalDirection)
        {
            Camera cam = Camera.main;
            if (spriteRenderer == null || cam == null || logicalDirection.sqrMagnitude < 0.0001f)
            {
                return;
            }

            float screenX = Vector3.Dot(IsoWorld.DirectionToWorld(logicalDirection), cam.transform.right);
            if (Mathf.Abs(screenX) < 0.0001f)
            {
                return;
            }

            bool towardsRight = screenX > 0f;
            spriteRenderer.flipX = SpriteArtFacesLeft ? towardsRight : !towardsRight;
        }

        public void Hide()
        {
            Visible = false;
            gameObject.SetActive(false);
        }

        void BuildVisuals(ConstConfig config)
        {
            Facing = new GameObject("Facing").transform;
            Facing.SetParent(transform, false);

            Visual = new GameObject("Visual").transform;
            Visual.SetParent(Facing, false);
            Visual.localScale = Vector3.one * BaseScale;

            Spin = new GameObject("Spin").transform;
            Spin.SetParent(Visual, false);
            Spin.localPosition = new Vector3(0f, PivotY, 0f);

            // 优先使用 ConstConfig.pawnResourcePath 配置的棋子贴图资源；未配置或找不到时用内置 3D 小绵羊。
            Sprite pawnSprite = SpriteFactory.LoadPawnSprite(config.pawnResourcePath);
            if (pawnSprite != null)
            {
                UsesSprite = true;
                BuildSpritePawn(pawnSprite, PivotY);
                SetupBlink(pawnSprite, config);
            }
            else
            {
                BuildMeshPawn(PivotY);
            }
        }

        void BuildSpritePawn(Sprite sprite, float pivotY)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(Spin, false);
            // 贴图高度已归一化为 PawnReferenceHeight(0.6)，轴心在贴图底边中点：脚底对齐台面（y=0）。
            go.transform.localPosition = new Vector3(0f, -pivotY, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer = renderer;
            renderer.sprite = sprite;
            renderer.color = Color.white;
            // 排在台子贴图（0）、影子（1）、小青草（2）之后，站在草上时不被草盖住。
            renderer.sortingOrder = SpriteSortingOrder;

            // 让贴图正对相机，保持 2D 资源替换后的立体视角观感。
            Camera cam = Camera.main;
            if (cam != null)
            {
                go.transform.rotation = cam.transform.rotation;
            }
        }

        /// <summary>
        /// 内置 3D 小绵羊：一团蓬松的白羊毛身体（主椭球 + 一圈羊毛球）、深色的脸和四条细腿、
        /// 白眼睛黑眼珠、向两侧耷拉的耳朵、头顶一撮羊毛和一个小尾巴球。模型朝向本地 +Z，
        /// 脚底在 y=0（台面高度），总高度约 0.6，与原棋子一致，保证 pawnScale 和落点观感不变。
        /// </summary>
        void BuildMeshPawn(float pivotY)
        {
            Vector3 d = new Vector3(0f, -pivotY, 0f);
            Material wool = IsoMaterials.SheepWool;
            Material face = IsoMaterials.SheepFace;
            Material hoof = IsoMaterials.SheepHoof;
            Material eyeWhite = IsoMaterials.SheepEyeWhite;
            Material eye = IsoMaterials.SheepEye;

            // 四条细腿 + 蹄子
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.08f : 0.08f;
                float z = (i < 2) ? 0.11f : -0.11f;
                IsoMesh.Cylinder(Spin, "Leg" + i, new Vector3(x, 0.18f, z) + d, 0.055f, 0.15f, face);
                IsoMesh.Cylinder(Spin, "Hoof" + i, new Vector3(x, 0.035f, z) + d, 0.064f, 0.035f, hoof);
            }

            // 羊毛身体：主椭球 + 背上、两侧、前后的羊毛球，轮廓蓬松
            IsoMesh.Ellipsoid(Spin, "Body", new Vector3(0f, 0.30f, -0.01f) + d, new Vector3(0.34f, 0.27f, 0.44f),
                Quaternion.identity, wool);
            Vector3[] puffs =
            {
                new Vector3(0f, 0.41f, 0.08f), new Vector3(0f, 0.42f, -0.07f),
                new Vector3(-0.11f, 0.38f, 0.0f), new Vector3(0.11f, 0.38f, 0.0f),
                new Vector3(-0.13f, 0.30f, 0.11f), new Vector3(0.13f, 0.30f, 0.11f),
                new Vector3(-0.13f, 0.30f, -0.12f), new Vector3(0.13f, 0.30f, -0.12f),
                new Vector3(-0.09f, 0.37f, -0.16f), new Vector3(0.09f, 0.37f, -0.16f),
                new Vector3(0f, 0.31f, 0.19f), new Vector3(0f, 0.30f, -0.21f),
            };
            for (int i = 0; i < puffs.Length; i++)
            {
                IsoMesh.Sphere(Spin, "Wool" + i, puffs[i] + d, 0.16f, wool);
            }

            // 尾巴：屁股上一个小羊毛球
            IsoMesh.Sphere(Spin, "Tail", new Vector3(0f, 0.36f, -0.27f) + d, 0.09f, wool);

            // 头：深色的脸，鼻子略朝下
            IsoMesh.Ellipsoid(Spin, "Head", new Vector3(0f, 0.42f, 0.27f) + d, new Vector3(0.15f, 0.16f, 0.21f),
                Quaternion.Euler(24f, 0f, 0f), face);
            // 头顶一撮羊毛
            IsoMesh.Sphere(Spin, "Topknot", new Vector3(0f, 0.51f, 0.24f) + d, 0.12f, wool);
            IsoMesh.Sphere(Spin, "TopknotL", new Vector3(-0.045f, 0.49f, 0.21f) + d, 0.09f, wool);
            IsoMesh.Sphere(Spin, "TopknotR", new Vector3(0.045f, 0.49f, 0.21f) + d, 0.09f, wool);
            // 眼睛：白眼睛 + 黑眼珠
            IsoMesh.Sphere(Spin, "EyeWhiteL", new Vector3(-0.042f, 0.45f, 0.345f) + d, 0.048f, eyeWhite);
            IsoMesh.Sphere(Spin, "EyeWhiteR", new Vector3(0.042f, 0.45f, 0.345f) + d, 0.048f, eyeWhite);
            IsoMesh.Sphere(Spin, "EyeL", new Vector3(-0.042f, 0.448f, 0.366f) + d, 0.024f, eye);
            IsoMesh.Sphere(Spin, "EyeR", new Vector3(0.042f, 0.448f, 0.366f) + d, 0.024f, eye);
            // 耳朵：向两侧伸出、略微耷拉
            IsoMesh.Ellipsoid(Spin, "EarL", new Vector3(-0.10f, 0.45f, 0.24f) + d, new Vector3(0.10f, 0.035f, 0.055f),
                Quaternion.Euler(0f, 15f, 25f), face);
            IsoMesh.Ellipsoid(Spin, "EarR", new Vector3(0.10f, 0.45f, 0.24f) + d, new Vector3(0.10f, 0.035f, 0.055f),
                Quaternion.Euler(0f, -15f, -25f), face);
        }
    }
}
