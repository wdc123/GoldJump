using System;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 棋子影子特效。河面是半透明的、台子是贴图，都接收不到实时阴影，所以给棋子做一个贴在落脚面上的柔边椭圆影子：
    /// 脚下是台子时贴在台面（y=0），否则贴在河面（groundY）；沿主光方向投影，离得越高越小越淡。
    /// 挂在棋子实体上，每帧跟随棋子。
    /// </summary>
    public class PawnShadowEffect : MonoBehaviour
    {
        const float ShadowAlpha = 0.8f;
        const float ShadowWidth = 0.9f;
        const float ShadowLength = 1.15f;
        /// <summary>影子沿光线方向的偏移比例：1 为严格按光线投影；取小一些让影子靠近正下方，方便判断落点。</summary>
        const float ShadowLightOffset = 0.4f;

        PlayerPiece piece;
        Transform shadow;
        SpriteRenderer shadowRenderer;
        Func<Vector2, bool> isOverPlatform;
        float waterY = -0.8f;
        Vector3 lightDirection = new Vector3(0.3f, -0.77f, 0.56f);
        Material shadowOnPlatformMaterial;
        Material shadowOnWaterMaterial;
        static Material waterShadowMaterial;

        /// <summary>给棋子挂上影子。overPlatform：逻辑位置是否在台面上；riverY：河面高度；lightForward：主光 forward。</summary>
        public static PawnShadowEffect Attach(PlayerPiece piece, Func<Vector2, bool> overPlatform, float riverY,
            Vector3 lightForward)
        {
            var effect = piece.gameObject.GetComponent<PawnShadowEffect>();
            if (effect == null)
            {
                effect = piece.gameObject.AddComponent<PawnShadowEffect>();
                effect.piece = piece;
                effect.Build();
            }

            effect.isOverPlatform = overPlatform;
            effect.waterY = riverY;
            if (lightForward.y < -0.05f)
            {
                effect.lightDirection = lightForward.normalized;
            }

            return effect;
        }

        void Build()
        {
            var go = new GameObject("Shadow");
            go.transform.SetParent(transform, false);
            shadow = go.transform;
            shadowRenderer = go.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = SpriteFactory.SoftShadow;
            shadowRenderer.color = new Color(0.03f, 0.10f, 0.16f, ShadowAlpha);
            shadowOnPlatformMaterial = shadowRenderer.sharedMaterial;
            shadowOnWaterMaterial = WaterShadowMaterial(shadowOnPlatformMaterial);
        }

        /// <summary>
        /// 河面上的影子：排在河面（Transparent-10）之后、台子水上部分（Transparent）之前，
        /// 这样落在台子后方水面上的影子会被台身挡住，而不是画到台子上。
        /// </summary>
        static Material WaterShadowMaterial(Material spriteDefault)
        {
            if (waterShadowMaterial == null && spriteDefault != null)
            {
                waterShadowMaterial = new Material(spriteDefault) { name = "PawnShadow_Water" };
                waterShadowMaterial.renderQueue = IsoMaterials.PlatformAboveWaterQueue - 5;
            }

            return waterShadowMaterial;
        }

        /// <summary>影子落在台面上时：排在台子贴图之后，盖在台面上。</summary>
        void SetShadowSurface(bool onPlatform)
        {
            if (onPlatform || shadowOnWaterMaterial == null)
            {
                shadowRenderer.sortingOrder = 33;
                if (shadowOnPlatformMaterial != null && shadowRenderer.sharedMaterial != shadowOnPlatformMaterial)
                {
                    shadowRenderer.sharedMaterial = shadowOnPlatformMaterial;
                }
            }
            else
            {
                shadowRenderer.sortingOrder = 5;
                if (shadowRenderer.sharedMaterial != shadowOnWaterMaterial)
                {
                    shadowRenderer.sharedMaterial = shadowOnWaterMaterial;
                }
            }
        }

        void LateUpdate()
        {
            if (shadow == null || piece == null)
            {
                return;
            }

            Vector3 pos = transform.position;
            bool onPlatform = isOverPlatform != null && isOverPlatform(piece.Position) && pos.y > -0.05f;
            float surfaceY = onPlatform ? 0f : waterY;
            float height = Mathf.Max(0f, pos.y - surfaceY);
            SetShadowSurface(onPlatform);

            Vector3 hit = pos + lightDirection * (height / -lightDirection.y) * ShadowLightOffset;
            shadow.position = new Vector3(hit.x, surfaceY + 0.012f, hit.z);

            float yaw = piece.Facing != null && !piece.UsesSprite ? piece.Facing.eulerAngles.y : 0f;
            shadow.rotation = Quaternion.Euler(90f, yaw, 0f);

            float falloff = 1f / (1f + height * 0.9f);
            float size = piece.BaseScale * Mathf.Lerp(0.55f, 1f, falloff);
            float length = piece.UsesSprite ? ShadowWidth : ShadowLength;
            Vector2 spriteSize = shadowRenderer.sprite != null ? (Vector2)shadowRenderer.sprite.bounds.size : Vector2.one;
            Vector3 parentScale = transform.lossyScale;
            shadow.localScale = new Vector3(
                ShadowWidth * size / Mathf.Max(0.0001f, spriteSize.x * parentScale.x),
                length * size / Mathf.Max(0.0001f, spriteSize.y * parentScale.y),
                1f);

            Color c = shadowRenderer.color;
            c.a = ShadowAlpha * Mathf.Lerp(0.55f, 1f, falloff);
            shadowRenderer.color = c;
        }
    }
}
