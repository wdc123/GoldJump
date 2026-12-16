using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>等距 3D 棋子：长按压扁、抛物线跳跃、坠落表现。逻辑位置仍然使用二维坐标。</summary>
    public class PlayerPiece : MonoBehaviour
    {
        Transform visual;
        Transform spin;
        Vector2 logicalPosition;
        float baseScale = 1.2f;
        bool visible = true;
        bool usesSprite;

        public Vector2 Position
        {
            get { return logicalPosition; }
        }

        public static PlayerPiece Create(Transform parent, GlobalConfig config)
        {
            var root = new GameObject("Player");
            root.transform.SetParent(parent, false);
            var piece = root.AddComponent<PlayerPiece>();
            piece.baseScale = Mathf.Max(0.5f, config.pawnScale);
            piece.BuildVisuals(config);
            return piece;
        }

        void BuildVisuals(GlobalConfig config)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            visual.localScale = Vector3.one * baseScale;

            // 翻滚枢轴：放在棋子中心附近，跳跃时绕中心做前滚翻，而不是绕底座甩动。
            const float pivotY = 0.28f;
            spin = new GameObject("Spin").transform;
            spin.SetParent(visual, false);
            spin.localPosition = new Vector3(0f, pivotY, 0f);

            // 优先使用 ConstConfig.pawnResourcePath 配置的棋子贴图资源；未配置或找不到时用内置 3D 棋子。
            Sprite pawnSprite = SpriteFactory.LoadPawnSprite(config != null ? config.pawnResourcePath : null);
            if (pawnSprite != null)
            {
                usesSprite = true;
                BuildSpritePawn(pawnSprite, pivotY);
            }
            else
            {
                BuildMeshPawn(pivotY);
            }
        }

        void BuildSpritePawn(Sprite sprite, float pivotY)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(spin, false);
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

        void BuildMeshPawn(float pivotY)
        {
            Vector3 down = new Vector3(0f, -pivotY, 0f);

            // 底座
            IsoMesh.Cylinder(spin, "Base", new Vector3(0f, 0.06f, 0f) + down, 0.34f, 0.06f, IsoMaterials.Pawn);
            // 身体：下粗上细的截锥
            IsoMesh.TaperedCylinder(spin, "Body", new Vector3(0f, 0.05f, 0f) + down,
                0.165f, 0.095f, 0.30f, IsoMaterials.Pawn);
            // 脖子/领口
            IsoMesh.Cylinder(spin, "Collar", new Vector3(0f, 0.41f, 0f) + down, 0.22f, 0.055f, IsoMaterials.Pawn);
            // 头
            IsoMesh.Sphere(spin, "Head", new Vector3(0f, 0.50f, 0f) + down, 0.25f, IsoMaterials.Pawn);
            // 头部高光，让深色棋子不至于成一团
            IsoMesh.Sphere(spin, "Highlight", new Vector3(-0.035f, 0.545f, -0.055f) + down, 0.075f, IsoMaterials.PawnHighlight);
        }

        public void ResetTo(Vector2 position)
        {
            gameObject.SetActive(true);
            visible = true;
            logicalPosition = position;
            transform.position = IsoWorld.ToWorld(position);
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one * baseScale;
            if (spin != null)
            {
                spin.localRotation = Quaternion.identity;
            }
        }

        public void Hide()
        {
            visible = false;
            gameObject.SetActive(false);
        }

        public void SetCharging(float t)
        {
            if (!visible || visual == null)
            {
                return;
            }

            t = Mathf.Clamp01(t);
            visual.localScale = new Vector3(
                baseScale * (1f + t * 0.20f),
                baseScale * (1f - t * 0.34f),
                baseScale * (1f + t * 0.20f));
        }

        public void ClearCharging()
        {
            if (visual == null)
            {
                return;
            }

            visual.localScale = Vector3.one * baseScale;
        }

        public IEnumerator AnimateJump(Vector2 start, Vector2 end, float duration, float arcHeight, Vector2 direction)
        {
            ClearCharging();
            Vector3 worldDirection = IsoWorld.DirectionToWorld(direction);
            worldDirection.y = 0f;
            worldDirection = worldDirection.sqrMagnitude > 0.0001f ? worldDirection.normalized : Vector3.forward;
            Vector3 tiltAxis = Vector3.Cross(Vector3.up, worldDirection);

            // 空中做一次完整前滚翻（绕与前进方向垂直的水平轴转 360°）。
            const float spinDegrees = 360f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float height = 4f * arcHeight * t * (1f - t);
                logicalPosition = Vector2.Lerp(start, end, t);
                Vector3 world = IsoWorld.ToWorld(logicalPosition) + Vector3.up * height;
                transform.position = world;

                // 用平滑曲线控制翻滚，起跳和落地附近转得更缓，空中转得最快。
                float eased = Mathf.SmoothStep(0f, 1f, t);
                spin.localRotation = Quaternion.AngleAxis(spinDegrees * eased, tiltAxis);
                yield return null;
            }

            logicalPosition = end;
            transform.position = IsoWorld.ToWorld(end);
            spin.localRotation = Quaternion.identity;
        }

        /// <summary>
        /// 坠落表现：棋子受重力下落，到达地面高度 groundY 后停在地面上并恢复站立姿态，不会穿透地面。
        /// </summary>
        public IEnumerator AnimateFall(float groundY, float gravity)
        {
            float elapsed = 0f;
            float vy = -0.4f;
            Vector3 position = transform.position;
            float timeout = 2.5f;

            while (elapsed < timeout)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                vy -= gravity * dt;
                position.y += vy * dt;
                position.x += 0.18f * dt;
                transform.position = position;

                if (position.y <= groundY)
                {
                    position.y = groundY;
                    transform.position = position;
                    break;
                }

                visual.Rotate(Vector3.right, -180f * dt, Space.Self);
                yield return null;
            }

            // 落地后保持在地面上，等待死亡面板操作（复活或结算）；不隐藏、不下沉到地面以下。
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one * baseScale;
            if (spin != null)
            {
                spin.localRotation = Quaternion.identity;
            }
        }
    }
}
