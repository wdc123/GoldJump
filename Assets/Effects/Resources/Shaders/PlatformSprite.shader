// 台子贴图（被河水淹没一部分）。每块台子用两个 SpriteRenderer、两个材质绘制：
//   _Part = 0：水下部分，画在河面之上（sortingOrder 3），模拟清澈河水里看到的台身：加水色、轻微晃动，
//              越深越淡并融进水色（_UnderwaterFade 深度处完全看不见）；
//   _Part = 1：水上部分，渲染队列排在水面之后，不被水面覆盖。
// 不依赖深度写入/读取，WebGL（微信小游戏）上表现一致。
// 水线：贴图是正对相机的平面，直接按高度切会是一条水平直线。这里按台身前沿的形状把水线弯下去
// （圆柱为椭圆弧，方台/三角台为 V 形），再叠加和水面相同的波浪起伏，看起来像水绕着台身。
Shader "GoldJump/PlatformSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Part ("Part (0 underwater, 1 above water)", Float) = 1
        _UnderwaterTint ("Underwater Tint", Color) = (0.74, 0.92, 0.94, 1)
        _UnderwaterWater ("Underwater Water Color", Color) = (0.30, 0.62, 0.64, 1)
        _UnderwaterFade ("Underwater Fade Depth", Float) = 0.75
        _UnderwaterDarken ("Underwater Darken At Depth", Range(0, 1)) = 0.25
        _UnderwaterAlpha ("Underwater Alpha Near Surface", Range(0, 1)) = 0.78
        _WobbleAmount ("Underwater Wobble", Float) = 0.004
        _FoamColor ("Waterline Foam Color", Color) = (0.95, 0.99, 1, 1)
        _FoamWidth ("Waterline Foam Width", Float) = 0.035
        // 以下由 PlatformView 通过 MaterialPropertyBlock 按台子设置。
        [PerRendererData] _WaterlineCurve ("Waterline Curve (world Y)", Float) = 0.15
        [PerRendererData] _WaterlineV ("Waterline V Shape (0 ellipse, 1 V)", Float) = 0
        [PerRendererData] _LevelOffset ("Sprite Plane Level Offset", Float) = 0
        // 贴图底边的世界 Y：水下部分在底边以上 _BottomFadeHeight 内淡出，底边轮廓不会透过水面露出来。
        [PerRendererData] _BottomY ("Sprite Bottom World Y", Float) = -1000
        _BottomFadeHeight ("Bottom Fade Height", Float) = 0.3
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest LEqual
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "RiverCommon.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _RendererColor;
            float _Part;
            fixed4 _UnderwaterTint;
            fixed4 _UnderwaterWater;
            float _UnderwaterAlpha;
            float _UnderwaterFade;
            float _UnderwaterDarken;
            float _WobbleAmount;
            fixed4 _FoamColor;
            float _FoamWidth;
            float _WaterlineCurve;
            float _WaterlineV;
            float _LevelOffset;
            float _BottomY;
            float _BottomFadeHeight;

            // 出图规范：顶面宽度占贴图宽度 60%，水平居中。
            static const float TopHalfWidthUv = 0.3;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color * _RendererColor;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Part < 0.5)
                {
                    uv.x += sin(i.worldPos.y * 26.0 + _RiverTime * 2.8) * _WobbleAmount;
                }

                // 先采样贴图：完全透明的像素直接返回，不再计算水线和波浪（台子贴图里透明区域占多数）。
                fixed4 c = tex2D(_MainTex, uv) * i.color;
                if (c.a < 0.004)
                {
                    return 0;
                }

                // 台身前沿形状：中间最靠前（屏幕上最低），两侧向上收。
                float u = saturate(abs(i.uv.x - 0.5) / TopHalfWidthUv);
                float front = lerp(sqrt(1 - u * u), 1 - u, _WaterlineV);

                float waveH;
                float2 waveGrad;
                RiverWaves(i.worldPos.xz, waveH, waveGrad);

                // 本像素所在高度低于水线即为水下（depth > 0）。
                // 贴图平面不在台子真实的 3D 位置上，_LevelOffset 把河面高度换算到贴图平面上。
                float waterline = _RiverLevel + _LevelOffset + waveH - _WaterlineCurve * front;
                float depth = waterline - i.worldPos.y;

                // 用屏幕空间导数做 1 像素左右的抗锯齿边。
                float aa = max(fwidth(depth), 1e-4);
                float under = saturate(depth / aa + 0.5);
                float mask = _Part < 0.5 ? under : 1 - under;

                if (_Part < 0.5)
                {
                    float fade = saturate(depth / max(_UnderwaterFade, 0.01));
                    c.rgb *= lerp(_UnderwaterTint.rgb, _UnderwaterTint.rgb * (1 - _UnderwaterDarken), fade);
                    // 越深越融进水色、越透明，到 _UnderwaterFade 深度处完全看不见（底边不会露出来）。
                    c.rgb = lerp(c.rgb, _UnderwaterWater.rgb, fade * 0.6);
                    c.a *= _UnderwaterAlpha * (1 - smoothstep(0.0, 1.0, fade));
                    c.a *= smoothstep(_BottomY, _BottomY + max(_BottomFadeHeight, 0.01), i.worldPos.y);
                }
                else
                {
                    // 水线上方一圈白沫，宽度和浓度随时间、位置变化。
                    float n = RiverNoise(float2(i.worldPos.x * 9.0 + i.worldPos.z * 9.0, _RiverTime * 1.7));
                    float width = _FoamWidth * (0.6 + 0.8 * n);
                    float above = -depth;
                    float foam = (1 - smoothstep(0, width, above)) * step(0, above) * 0.75;
                    c.rgb = lerp(c.rgb, _FoamColor.rgb, foam);
                }

                c.a *= mask;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
