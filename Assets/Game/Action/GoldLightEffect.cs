using UnityEngine;

namespace GoldJump
{
    /// <summary>金色台子特效：台子上方的金色点光源做呼吸式明暗变化。</summary>
    public class GoldLightEffect : MonoBehaviour
    {
        const float BaseIntensity = 0.75f;
        const float PulseSpeed = 3.4f;

        Light goldLight;

        public static GoldLightEffect Attach(Transform platform)
        {
            var lightGo = new GameObject("GoldLight");
            lightGo.transform.SetParent(platform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.28f);
            light.range = 3.2f;
            light.intensity = BaseIntensity;
            light.shadows = LightShadows.None;

            var effect = lightGo.AddComponent<GoldLightEffect>();
            effect.goldLight = light;
            return effect;
        }

        void Update()
        {
            if (goldLight == null)
            {
                return;
            }

            // 不同台子按位置错开相位，避免同时亮灭。
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * PulseSpeed + transform.position.x * 0.6f);
            goldLight.intensity = Mathf.Lerp(BaseIntensity * 0.7f, BaseIntensity * 1.25f, pulse);
        }
    }
}
