using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 棋子实体（等距 3D 矮脚马）：只负责模型搭建、逻辑位置和姿态部件。
    /// 蓄力、转向、跳跃、坠落等动作和影子特效在 Action 目录（ChargeAction / TurnAction / JumpAction / FallAction / PawnShadowEffect）。
    /// 层级：Player（位置）→ Facing（朝向）→ Visual（蓄力形变 / 坠落翻转）→ Spin（跳跃姿态）→ 模型。
    /// </summary>
    public class PlayerPiece : MonoBehaviour
    {
        /// <summary>翻滚枢轴高度：放在棋子中心附近，跳跃时绕中心转动，而不是绕底座甩动。</summary>
        const float PivotY = 0.28f;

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

        /// <summary>是否可见（开始页隐藏）。</summary>
        public bool Visible { get; private set; }

        public static PlayerPiece Create(Transform parent, GlobalConfig config)
        {
            var root = new GameObject("Player");
            root.transform.SetParent(parent, false);
            var piece = root.AddComponent<PlayerPiece>();
            piece.BaseScale = Mathf.Max(0.5f, config.pawnScale);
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
        }

        public void ResetTo(Vector2 position)
        {
            gameObject.SetActive(true);
            Visible = true;
            SetLogicalPosition(position);
            ResetPose();
        }

        public void Hide()
        {
            Visible = false;
            gameObject.SetActive(false);
        }

        void BuildVisuals(GlobalConfig config)
        {
            Facing = new GameObject("Facing").transform;
            Facing.SetParent(transform, false);

            Visual = new GameObject("Visual").transform;
            Visual.SetParent(Facing, false);
            Visual.localScale = Vector3.one * BaseScale;

            Spin = new GameObject("Spin").transform;
            Spin.SetParent(Visual, false);
            Spin.localPosition = new Vector3(0f, PivotY, 0f);

            // 优先使用 ConstConfig.pawnResourcePath 配置的棋子贴图资源；未配置或找不到时用内置 3D 矮脚马。
            Sprite pawnSprite = SpriteFactory.LoadPawnSprite(config != null ? config.pawnResourcePath : null);
            if (pawnSprite != null)
            {
                UsesSprite = true;
                BuildSpritePawn(pawnSprite, PivotY);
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
            // 贴图高度已归一化为 PawnReferenceHeight(0.6)，中心对齐内置 3D 棋子的中心(约 y=0.03)。
            go.transform.localPosition = new Vector3(0f, 0.03f - pivotY, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;

            // 让贴图正对相机，保持 2D 资源替换后的立体视角观感。
            Camera cam = Camera.main;
            if (cam != null)
            {
                go.transform.rotation = cam.transform.rotation;
            }
        }

        /// <summary>
        /// 内置 3D 矮脚马：圆滚滚的身体、四条短粗腿、大头、深色鬃毛和尾巴。模型朝向本地 +Z，
        /// 脚底在 y=0（台面高度），总高度约 0.62，与原棋子一致，保证 pawnScale 和落点观感不变。
        /// </summary>
        void BuildMeshPawn(float pivotY)
        {
            Vector3 d = new Vector3(0f, -pivotY, 0f);
            Material coat = IsoMaterials.PonyCoat;
            Material mane = IsoMaterials.PonyMane;
            Material hoof = IsoMaterials.PonyHoof;
            Material muzzle = IsoMaterials.PonyMuzzle;
            Material eye = IsoMaterials.PonyEye;

            // 四条短腿 + 蹄子
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.075f : 0.075f;
                float z = (i < 2) ? 0.115f : -0.115f;
                IsoMesh.Cylinder(Spin, "Leg" + i, new Vector3(x, 0.17f, z) + d, 0.078f, 0.14f, coat);
                IsoMesh.Cylinder(Spin, "Hoof" + i, new Vector3(x, 0.035f, z) + d, 0.088f, 0.035f, hoof);
            }

            // 身体：横向略扁、前后拉长的椭球
            IsoMesh.Ellipsoid(Spin, "Body", new Vector3(0f, 0.25f, 0f) + d, new Vector3(0.25f, 0.21f, 0.40f),
                Quaternion.identity, coat);
            // 脖子：向前上方倾斜
            IsoMesh.Ellipsoid(Spin, "Neck", new Vector3(0f, 0.36f, 0.16f) + d, new Vector3(0.13f, 0.24f, 0.14f),
                Quaternion.Euler(32f, 0f, 0f), coat);
            // 头：鼻子略朝下
            IsoMesh.Ellipsoid(Spin, "Head", new Vector3(0f, 0.475f, 0.255f) + d, new Vector3(0.145f, 0.145f, 0.23f),
                Quaternion.Euler(28f, 0f, 0f), coat);
            // 口鼻：浅色
            IsoMesh.Ellipsoid(Spin, "Muzzle", new Vector3(0f, 0.43f, 0.355f) + d, new Vector3(0.12f, 0.10f, 0.11f),
                Quaternion.Euler(28f, 0f, 0f), muzzle);
            // 鼻孔
            IsoMesh.Sphere(Spin, "NostrilL", new Vector3(-0.03f, 0.44f, 0.405f) + d, 0.018f, eye);
            IsoMesh.Sphere(Spin, "NostrilR", new Vector3(0.03f, 0.44f, 0.405f) + d, 0.018f, eye);
            // 眼睛
            IsoMesh.Sphere(Spin, "EyeL", new Vector3(-0.066f, 0.50f, 0.29f) + d, 0.032f, eye);
            IsoMesh.Sphere(Spin, "EyeR", new Vector3(0.066f, 0.50f, 0.29f) + d, 0.032f, eye);
            // 耳朵
            IsoMesh.Ellipsoid(Spin, "EarL", new Vector3(-0.045f, 0.575f, 0.225f) + d, new Vector3(0.035f, 0.08f, 0.03f),
                Quaternion.Euler(-10f, 0f, 15f), coat);
            IsoMesh.Ellipsoid(Spin, "EarR", new Vector3(0.045f, 0.575f, 0.225f) + d, new Vector3(0.035f, 0.08f, 0.03f),
                Quaternion.Euler(-10f, 0f, -15f), coat);

            // 鬃毛：沿脖子背面一条，再加额前一撮刘海
            IsoMesh.Ellipsoid(Spin, "Mane", new Vector3(0f, 0.415f, 0.115f) + d, new Vector3(0.06f, 0.27f, 0.10f),
                Quaternion.Euler(32f, 0f, 0f), mane);
            IsoMesh.Ellipsoid(Spin, "Forelock", new Vector3(0f, 0.555f, 0.27f) + d, new Vector3(0.07f, 0.05f, 0.07f),
                Quaternion.identity, mane);
            // 尾巴：从臀部垂下，末端向后散开
            IsoMesh.Ellipsoid(Spin, "Tail", new Vector3(0f, 0.20f, -0.215f) + d, new Vector3(0.075f, 0.22f, 0.085f),
                Quaternion.Euler(22f, 0f, 0f), mane);
        }
    }
}
