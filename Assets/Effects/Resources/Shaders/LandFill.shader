Shader "GoldJump/LandFill"
{
    // 关卡两侧陆地（SceneLand 在地形屏幕平面上铺设，按地形世界坐标采样，镜头移动时纹理不滑动）。
    //   _FillMode = 1  岸边剖面带：整张资源图（land_up / land_down）按原比例铺在岸线处，
    //                  资源图自带的不规则透明岸边直接露出下面的河水；靠水一侧画一圈柔和泡沫；
    //                  _Swash = 1 时（下方陆地）河水周期性缓慢冲上岸边再退回，退水后岸边留下湿润的深色。
    //   _FillMode = 0  内部填充：从剖面带外边开始，把资源图里完全不透明的那一段（_UvRect）向远离河面的方向重复平铺，
    //                  和剖面带首尾采样同一行，接缝处连续。
    // 水平方向按资源图宽度（_TileSize.x / 2）重复平铺，接缝处与错开半格的采样交叉淡化，不做镜像。
    Properties
    {
        [PerRendererData] _MainTex ("Land Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TileSize ("Mirror Period (world x = 2 x image width, y = fill period)", Vector) = (10, 3, 0, 0)
        _ShoreY ("Strip: shore line / Fill: start line (local Y)", Float) = 0
        _LandDirY ("Land Dir Y (+1 land above shore / -1 land below shore)", Float) = 1
        _FillMode ("Fill Mode (0 fill / 1 shore strip)", Float) = 1
        _UvRect ("Fill: opaque source rect (min.xy max.zw)", Vector) = (0, 0, 1, 1)
        _EdgeV ("Strip: texture V that sits on the shore line", Float) = 0.5
        _ImageHeight ("Strip: image height (world)", Float) = 5

        _FoamColor ("Shore Foam Color", Color) = (0.95, 1, 1, 1)
        _FoamWidth ("Shore Foam Width (world)", Float) = 0.09
        _FoamStrength ("Shore Foam Strength", Range(0,1)) = 0.75

        _Swash ("Swash: water washes up the shore (0/1)", Float) = 0
        _SwashMax ("Swash Max Reach (world)", Float) = 0.34
        _SwashSpeed ("Swash Speed (rad/s)", Float) = 0.75
        _WaterColor ("Swash Water Color", Color) = (0.34, 0.60, 0.62, 1)
        _WaterAlpha ("Swash Water Alpha", Range(0,1)) = 0.42
        _WetDarken ("Wet Sand Darken", Range(0,1)) = 0.30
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
            #pragma target 3.0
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
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _TileSize;
            float _ShoreY;
            float _LandDirY;
            float _FillMode;
            float4 _UvRect;
            float _EdgeV;
            float _ImageHeight;
            fixed4 _FoamColor;
            float _FoamWidth;
            float _FoamStrength;
            float _Swash;
            float _SwashMax;
            float _SwashSpeed;
            fixed4 _WaterColor;
            float _WaterAlpha;
            float _WetDarken;

            // 全局地形坐标（画布原点世界坐标与屏幕右 / 上方向）
            float4 _TerrainOriginWS;
            float4 _TerrainRightWS;
            float4 _TerrainUpWS;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                return o;
            }

            // 镜像平铺坐标：0 -> 1，0.5 -> 0，1 -> 1，首尾连续，原图直接平铺不会出现接缝。
            float mirror01(float t)
            {
                return abs(frac(t) * 2.0 - 1.0);
            }

            // 内部填充的 v：m = 0 是靠近河面的那一行，m = 1 是远离河面的那一行。
            float FillV(float m)
            {
                // 保持资源图原方向：上方陆地往上 v 增大，下方陆地往下 v 减小。
                return _LandDirY > 0.0 ? lerp(_UvRect.y, _UvRect.w, m) : lerp(_UvRect.w, _UvRect.y, m);
            }

            float hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float noise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(hash11(i), hash11(i + 1.0), f);
            }

            float landAlpha(float u, float v)
            {
                return tex2D(_MainTex, float2(u, saturate(v))).a;
            }

            // 冲上岸的浅水覆盖量（0~1）：从岸边到当前水线之间由深到浅平滑衰减。
            // 沿“往河面方向”取 4 个采样点：采样点落到水里（alpha=0）说明该处已被水淹没，
            // 越靠近岸边命中的采样点越多、覆盖量越大；在推进的水线前沿自然衰减到 0，不会出现硬边或整片平涂。
            float swashCover(float u, float v, float toWater, float sUV)
            {
                float c1 = 1.0 - landAlpha(u, v + toWater * (sUV * 0.25));
                float c2 = 1.0 - landAlpha(u, v + toWater * (sUV * 0.50));
                float c3 = 1.0 - landAlpha(u, v + toWater * (sUV * 0.75));
                float c4 = 1.0 - landAlpha(u, v + toWater * sUV);
                return saturate((c1 + c2 + c3 + c4) * 0.25);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 rel = i.worldPos - _TerrainOriginWS.xyz;
                float2 local = float2(dot(rel, _TerrainRightWS.xyz), dot(rel, _TerrainUpWS.xyz));
                float2 tile = max(_TileSize.xy, float2(0.001, 0.001));
                // 水平：按资源图宽度（tile.x / 2）重复平铺，接缝处和错开半格的采样交叉淡化（不再镜像对称）。
                float tx = local.x / (tile.x * 0.5);
                float ua = frac(tx);
                float ub = frac(tx + 0.5);
                float wx = smoothstep(0.6, 1.0, abs(ua * 2.0 - 1.0));

                if (_FillMode < 0.5)
                {
                    // 内部填充：从起始线向远离河面的方向重复平铺不透明区域；起始线处采样剖面带外边同一行。
                    float t = (local.y - _ShoreY) * _LandDirY;
                    clip(t + 0.0001);
                    // 竖直：按不透明区域高度（tile.y / 2）重复平铺；第一格从起始线开始不淡化，保证和剖面带外边对齐。
                    float ty = t / (tile.y * 0.5);
                    float fa = frac(ty);
                    float fb = frac(ty + 0.5);
                    float wy = smoothstep(0.6, 1.0, abs(fa * 2.0 - 1.0)) * step(0.5, ty);
                    float va = FillV(fa);
                    float vb = FillV(fb);
                    float uA = lerp(_UvRect.x, _UvRect.z, ua);
                    float uB = lerp(_UvRect.x, _UvRect.z, ub);
                    fixed4 aa = tex2D(_MainTex, float2(uA, va));
                    fixed4 ba = tex2D(_MainTex, float2(uB, va));
                    fixed4 ab = tex2D(_MainTex, float2(uA, vb));
                    fixed4 bb = tex2D(_MainTex, float2(uB, vb));
                    fixed4 fill = lerp(lerp(aa, ba, wx), lerp(ab, bb, wx), wy);
                    // 起始线处：剖面带外边是资源图最外一行，和平铺格的首行接不上；
                    // 所以起始线附近先用"以外边为轴的倒影"接上剖面带（连续无缝），再淡入正常平铺。
                    float regionUv = abs(_UvRect.w - _UvRect.y);
                    float vm = _LandDirY > 0.0 ? 1.0 - ty * regionUv : ty * regionUv;
                    fixed4 near = lerp(tex2D(_MainTex, float2(uA, vm)), tex2D(_MainTex, float2(uB, vm)), wx);
                    fill = lerp(near, fill, smoothstep(0.08, 0.4, ty)) * i.color;
                    fill.a = 1.0;
                    return fill;
                }

                // 岸边剖面带：整张资源图按原比例铺，_EdgeV 那一行正好在岸线上。
                float imageH = max(_ImageHeight, 0.001);
                float v01 = _EdgeV + (local.y - _ShoreY) / imageH;
                clip(v01);
                clip(1.0 - v01);
                float u = ua;
                fixed4 col = lerp(tex2D(_MainTex, float2(ua, v01)), tex2D(_MainTex, float2(ub, v01)), wx) * i.color;
                float a = col.a;

                // 河水冲上岸边（下方陆地）：岸边往里 s 距离内的陆地像素被水盖住；
                // 判断方法：往河面方向挪 s 后是透明的（已经是河面），说明这个像素离岸边不到 s。
                // s 随时间缓慢涨落，并按横坐标错开相位，水线沿着资源图自带的不规则岸边一起推进、后退。
                float toWater = -_LandDirY;
                if (_Swash > 0.5 && a > 0.01)
                {
                    float t = _Time.y * _SwashSpeed;
                    // 整条岸线缓慢涌动：低频正弦 + 沿 x 平缓错开的相位（不再用高频噪声，避免水线抽搐、抖动）。
                    float offPhase = 0.50 * sin(local.x * 0.42 + 0.6)
                        + 0.28 * sin(local.x * 0.90 - t * 0.18 + 1.1);
                    float k = 0.5 + 0.5 * sin(t + offPhase);
                    k = k * k * (3.0 - 2.0 * k); // 在涨到最远 / 退到最低时自然停顿一下
                    float breath = 0.92 + 0.08 * sin(t * 0.5 + local.x * 0.25 + 1.7);
                    float reach = _SwashMax * (0.08 + 0.92 * k) * breath;
                    float s = reach / imageH;

                    // 柔和的覆盖量（0=未覆盖，1=靠岸深水处），推进前沿平滑渐隐。
                    float cover = a * swashCover(u, v01, toWater, s);
                    // 湿沙范围：曾到达的最远水线以内，同样用多采样做柔和过渡，不再是一圈硬边。
                    float wetCover = swashCover(u, v01, toWater, _SwashMax * 1.05 / imageH);
                    float wet = saturate(max(wetCover * 0.85, cover * 0.95));
                    float shimmer = 0.5 + 0.5 * sin(_Time.y * 0.8 + local.x * 0.7 + local.y * 2.5);
                    col.rgb *= 1.0 - _WetDarken * wet * (0.9 + 0.1 * shimmer);

                    // 浅水薄膜：靠岸深一些、前沿薄一些，颜色接近河水；再叠一条很轻的流动高光。
                    float film = cover * _WaterAlpha * (0.45 + 0.55 * cover);
                    col.rgb = lerp(col.rgb, _WaterColor.rgb, film);
                    float glintWave = 0.5 + 0.5 * sin(local.x * 2.4 - _Time.y * 0.55 + local.y * 3.6);
                    float glint = smoothstep(0.62, 0.92, glintWave) * cover;
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, glint * 0.22 * _WaterAlpha);

                    // 水线前沿的柔和白沫：只出现在推进前沿附近，随 x 缓慢起伏，不再是一条生硬白线。
                    float frontFoam = smoothstep(0.015, 0.26, cover) * (1.0 - smoothstep(0.30, 0.66, cover));
                    float foamPulse = 0.70 + 0.30 * (0.5 + 0.5 * sin(local.x * 1.7 - _Time.y * 0.35 + 0.9));
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate(frontFoam * a) * _FoamStrength * 0.78 * foamPulse);
                }

                // 靠水一侧的柔和泡沫：透明像素（河面）往陆地方向 f 距离内有陆地时画泡沫，宽度随位置和时间轻微起伏。
                float foam = 0.0;
                if (_FoamStrength > 0.001 && a < 0.99)
                {
                    float w = _FoamWidth * (0.6 + 0.8 * noise1(local.x * 1.3 + _Time.y * 0.35));
                    float aLand = landAlpha(u, v01 + _LandDirY * (w / imageH));
                    float aLandNear = landAlpha(u, v01 + _LandDirY * (w * 0.45 / imageH));
                    foam = (1.0 - a) * (aLand * 0.55 + aLandNear * 0.45);
                    float foamBreath = 0.78 + 0.14 * sin(_Time.y * 0.85 + local.x * 1.6)
                        + 0.08 * sin(_Time.y * 1.45 - local.x * 2.7 + 1.3);
                    foam *= _FoamStrength * foamBreath;
                }

                float outA = saturate(max(a, foam));
                float3 rgb = col.rgb * a + _FoamColor.rgb * foam * (1.0 - a);
                rgb /= max(a + foam * (1.0 - a), 0.0001);
                return fixed4(rgb, outA);
            }
            ENDCG
        }
    }
    Fallback Off
}
