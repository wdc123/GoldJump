Shader "GoldJump/LandEdge"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EdgeColor ("Wet Edge Tint", Color) = (0.72, 0.62, 0.44, 1)
        _EdgeWidth ("Edge Fade Width (world)", Float) = 1.1
        _NoiseScale ("Noise Scale", Float) = 1.35
        _NoiseStrength ("Noise Strength (world)", Float) = 0.42
        _WaveScale ("Wave Scale", Float) = 2.2
        _WaveStrength ("Wave Strength (world)", Float) = 0.14
        _WetWidth ("Wet Edge Width (world)", Float) = 0.6
        _WetStrength ("Wet Edge Strength", Range(0,1)) = 0.5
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
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.5
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _EdgeColor;
            float _EdgeWidth;
            float _NoiseScale;
            float _NoiseStrength;
            float _WaveScale;
            float _WaveStrength;
            float _WetWidth;
            float _WetStrength;

            // 每个河岸通过 MaterialPropertyBlock 单独传入（河道画布本地坐标系下的世界方向）
            float4 _ShoreOriginWS;
            float4 _ShoreLandDirWS;
            float4 _ShoreTangentWS;
            // 全局：河道画布当前世界位置（随镜头横向移动，保证河流始终在两侧陆地中间）
            float4 _TerrainOriginWS;

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += amp * valueNoise(p);
                    p = p * 2.03 + float2(17.1, 9.2);
                    amp *= 0.5;
                }
                return v;
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.texcoord) * i.color;

                // 用世界坐标在河岸本地平面里投影：d > 0 朝陆地内部，d < 0 朝水面一侧。
                // 世界坐标噪声不随平铺块改变，因此相邻陆地贴图之间没有接缝，摄像机移动时纹理也不会跳动。
                float3 rel = i.worldPos - _TerrainOriginWS.xyz - _ShoreOriginWS.xyz;
                float d = dot(rel, _ShoreLandDirWS.xyz);
                float t = dot(rel, _ShoreTangentWS.xyz);

                float n = fbm(float2(t * _NoiseScale, d * _NoiseScale + 11.3));
                float wave = sin(t * _WaveScale + sin(t * 0.63) * 1.4) * 0.5 + 0.5;
                float offset = (n - 0.5) * _NoiseStrength + (wave - 0.5) * _WaveStrength;

                // 只裁切靠水一侧的边缘：edge <= -half 完全透明（陆地贴图延伸到水下但被溶解掉），
                // edge >= +half 完全显示，陆地内部不受影响。
                float halfWidth = max(0.05, _EdgeWidth * 0.5);
                float edge = d - offset;
                float mask = smoothstep(-halfWidth, halfWidth, edge);

                // 靠水侧边缘叠一点湿沙 / 湿泥的暗暖色，过渡更自然。
                float wet = 1.0 - smoothstep(-halfWidth * 0.2, max(0.05, _WetWidth), edge);
                float3 wetColor = col.rgb * (0.72 + 0.28 * _EdgeColor.rgb) + _EdgeColor.rgb * 0.06;
                col.rgb = lerp(col.rgb, wetColor, saturate(wet * _WetStrength));
                col.a *= mask;

                clip(col.a - 0.004);
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
