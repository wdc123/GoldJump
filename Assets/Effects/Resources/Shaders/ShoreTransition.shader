Shader "GoldJump/ShoreTransition"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WetColor ("Wet Sand Color", Color) = (0.38, 0.30, 0.19, 1)
        _ShallowColor ("Shallow Water Color", Color) = (0.58, 0.88, 0.94, 1)
        _FoamColor ("Foam Color", Color) = (1, 1, 1, 1)
        _HalfWidth ("Band Half Width (world)", Float) = 2.2
        _ShallowWidth ("Shallow Water Width (world)", Float) = 1.5
        _ShallowAlpha ("Shallow Water Alpha", Range(0,1)) = 0.28
        _WetWidth ("Wet Sand Width (world)", Float) = 0.55
        _WetAlpha ("Wet Sand Alpha", Range(0,1)) = 0.38
        _FoamWidth ("Foam Width (world)", Float) = 0.10
        _FoamAlpha ("Foam Alpha", Range(0,1)) = 0.82
        _BankShadowWidth ("Bank Shadow Width (world)", Float) = 0.65
        _BankShadowAlpha ("Bank Shadow Alpha", Range(0,1)) = 0.35
        _BankShadowColor ("Bank Shadow Color", Color) = (0.03, 0.10, 0.15, 1)
        _WallHeight ("Bank Wall Height (world)", Float) = 0.6
        _WallAlpha ("Bank Wall Alpha", Range(0,1)) = 0.96
        _WallNoise ("Bank Wall Noise Scale", Float) = 3.0
        _WallColor ("Bank Wall Lower Color", Color) = (0.28, 0.20, 0.11, 1)
        _WallTopColor ("Bank Wall Top Color", Color) = (0.55, 0.44, 0.25, 1)
        _NoiseScale ("Shore Noise Scale", Float) = 1.35
        _ShoreNoiseStrength ("Shore Noise Strength (world)", Float) = 0.35
        _FoamNoiseScale ("Foam Noise Scale", Float) = 2.4
        _FlowSpeed ("Flow Speed (world/s)", Float) = 0.42
        _WetSandTint ("Wet Sand Strength", Range(0,1)) = 0.7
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
            fixed4 _WetColor;
            fixed4 _ShallowColor;
            fixed4 _FoamColor;
            float _HalfWidth;
            float _ShallowWidth;
            float _ShallowAlpha;
            float _WetWidth;
            float _WetAlpha;
            float _FoamWidth;
            float _FoamAlpha;
            float _BankShadowWidth;
            float _BankShadowAlpha;
            fixed4 _BankShadowColor;
            float _WallHeight;
            float _WallAlpha;
            float _WallNoise;
            fixed4 _WallColor;
            fixed4 _WallTopColor;
            float _NoiseScale;
            float _ShoreNoiseStrength;
            float _FoamNoiseScale;
            float _FlowSpeed;
            float _WetSandTint;

            // 每个河岸通过 MaterialPropertyBlock 传入（河道画布本地坐标系下的世界方向）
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

            fixed4 Over(fixed4 dst, fixed4 src)
            {
                float outA = src.a + dst.a * (1.0 - src.a);
                float3 outRgb = (src.rgb * src.a + dst.rgb * dst.a * (1.0 - src.a)) / max(outA, 0.0001);
                return fixed4(outRgb, outA);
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
                float3 rel = i.worldPos - _TerrainOriginWS.xyz - _ShoreOriginWS.xyz;
                float d = dot(rel, _ShoreLandDirWS.xyz);      // + 陆地侧，- 水侧
                float t = dot(rel, _ShoreTangentWS.xyz);      // 沿岸线方向
                float time = _Time.y;

                // 用世界坐标噪声让岸线整体缓慢起伏（不规则形状），不随摄像机移动跳动；横向可无限平铺。
                float shoreWave = (fbm(float2(t * _NoiseScale, 3.7)) - 0.5) * 2.0 * _ShoreNoiseStrength;
                float x = d - shoreWave;                     // 相对不规则岸线：+ 陆地侧，- 水侧

                // 岸壁（陆地凹槽侧壁）：在水侧 x∈[wallBottom, 0] 画出一条有厚度的土/草侧壁，
                // 顶边与陆地顶面（台子高度）齐平，底边落到下方水面，形成“两侧陆地在上、河流在凹槽里”的层次感。
                float wallBottom = -_WallHeight - (fbm(float2(t * _WallNoise, 7.7)) - 0.5) * 0.24;
                float xw = x - wallBottom;                  // 水侧特征相对岸壁底（水线）的坐标：>0 岸壁/陆地侧，<0 河水
                float wallMask = smoothstep(wallBottom - 0.05, wallBottom + 0.05, x)
                                 * (1.0 - smoothstep(0.02, 0.10, x));
                float wallV = saturate(x / min(wallBottom, -0.001));   // 1 = 岸壁顶部，0 = 岸壁底部
                float strata = fbm(float2(t * _WallNoise * 1.7, wallV * 5.0 + 2.1));
                float3 wallRgb = lerp(_WallColor.rgb * 0.5, _WallTopColor.rgb, pow(wallV, 0.6));
                wallRgb *= 0.80 + 0.38 * strata;
                // 顶部一条略亮的土沿 / 草沿高光，底部压暗表现凹陷阴影。
                wallRgb += _WallTopColor.rgb * 0.25 * smoothstep(0.82, 1.0, wallV) * (0.5 + 0.5 * strata);
                wallRgb *= 0.72 + 0.28 * smoothstep(0.0, 0.35, wallV);
                fixed4 wall = fixed4(wallRgb, saturate(wallMask * _WallAlpha) * i.color.a);

                // 1) 湿沙 / 湿泥边缘：在陆地侧紧贴岸线的一条柔和暗色带，噪声打散边缘。
                float wetNoise = fbm(float2(t * 2.1, x * 3.1 + 5.7));
                float wetMask = smoothstep(-0.28, 0.06, x)
                                * (1.0 - smoothstep(0.05, _WetWidth + (wetNoise - 0.5) * 0.35, x));
                wetMask *= 0.55 + 0.45 * wetNoise;
                fixed4 wet = fixed4(_WetColor.rgb * (0.85 + 0.2 * wetNoise),
                                    saturate(wetMask * _WetAlpha * _WetSandTint) * i.color.a);

                // 2) 浅水半透明渐变：从岸壁底部水线向河心由亮到透明，叠加世界坐标滚动的波纹亮纹。
                float shallowMask = 1.0 - smoothstep(-_ShallowWidth, 0.04, xw);
                shallowMask = pow(saturate(shallowMask), 1.35);
                float ripplePhase = xw + time * _FlowSpeed;
                float ripple = fbm(float2(t * 1.7, ripplePhase * 2.2));
                float ripple2 = fbm(float2(t * 2.9 + 4.1, ripplePhase * 3.4 + 1.3));
                float glint = smoothstep(0.58, 0.86, ripple * 0.55 + ripple2 * 0.55) * shallowMask;
                float shallowA = saturate(shallowMask * (0.62 + 0.28 * ripple) * _ShallowAlpha) * i.color.a;
                float3 shallowRgb = lerp(_ShallowColor.rgb, _FoamColor.rgb, saturate(glint * 0.55));
                shallowA = saturate(shallowA + glint * 0.28 * i.color.a * _ShallowAlpha);
                fixed4 shallow = fixed4(shallowRgb, shallowA);

                // 3) 白色柔和泡沫水线：贴着岸壁底部水线的三条不规则泡沫线，随世界坐标缓慢漂移并被打散。
                float foamScroll = time * _FlowSpeed * 0.85;
                float foamNoise = fbm(float2(t * _FoamNoiseScale + time * 0.05, xw * 2.6 - foamScroll));
                float foamBreak = smoothstep(0.30, 0.74, foamNoise);
                float line1 = 1.0 - smoothstep(0.0, _FoamWidth, abs(xw - 0.02 + 0.06 * sin(t * 2.2 + time * 0.4)));
                float line2 = 1.0 - smoothstep(0.0, _FoamWidth * 0.75, abs(xw + 0.21 + 0.05 * sin(t * 3.1 + 1.4)));
                float line3 = 1.0 - smoothstep(0.0, _FoamWidth * 0.5, abs(xw + 0.46 + 0.04 * sin(t * 4.0 + 2.2)));
                float foamMask = saturate(line1 * 0.95 + line2 * 0.6 + line3 * 0.32) * foamBreak;
                float foamA = saturate(foamMask * _FoamAlpha) * i.color.a;
                fixed4 foam = fixed4(_FoamColor.rgb, foamA);

                // 4) 岸壁阴影：在岸壁底部往河心方向压一条深色阴影带，强化陆地高、河流低的凹陷层次。
                float shadowMask = smoothstep(-_BankShadowWidth, -0.02, xw) * (1.0 - smoothstep(-0.02, 0.08, xw));
                fixed4 shadow = fixed4(_BankShadowColor.rgb,
                                       saturate(shadowMask * _BankShadowAlpha * (0.75 + 0.35 * wetNoise)) * i.color.a);

                // 叠加顺序：岸壁阴影 → 岸壁立面 → 湿沙 → 浅水 → 白色泡沫。
                fixed4 col = fixed4(0.0, 0.0, 0.0, 0.0);
                col = Over(col, shadow);
                col = Over(col, wall);
                col = Over(col, wet);
                col = Over(col, shallow);
                col = Over(col, foam);
                col.rgb *= i.color.rgb;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
