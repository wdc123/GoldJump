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
        _SwashMax ("Swash Max Reach (world)", Float) = 0.32
        _SwashSpeed ("Swash Speed (rad/s)", Float) = 0.9
        _WaterColor ("Swash Water Color", Color) = (0.42, 0.74, 0.76, 1)
        _WaterAlpha ("Swash Water Alpha", Range(0,1)) = 0.5
        _WetDarken ("Wet Sand Darken", Range(0,1)) = 0.28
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
                    float phase = _Time.y * _SwashSpeed + noise1(local.x * 0.45) * 6.2832 + local.x * 0.35;
                    float k = 0.5 + 0.5 * sin(phase);
                    k = k * k * (3.0 - 2.0 * k);
                    float reach = _SwashMax * (0.12 + 0.88 * k);
                    float s = reach / imageH;
                    float front = 0.045 / imageH;
                    float aWater = landAlpha(u, v01 + toWater * s);
                    float aFront = landAlpha(u, v01 + toWater * max(0.0, s - front));
                    float aWet = landAlpha(u, v01 + toWater * (_SwashMax * 1.05 / imageH));

                    float covered = a * (1.0 - aWater);
                    float frontLine = a * (1.0 - aWater) * aFront;
                    float wet = a * (1.0 - aWet);

                    col.rgb *= 1.0 - _WetDarken * wet;
                    col.rgb = lerp(col.rgb, _WaterColor.rgb, covered * _WaterAlpha);
                    // 水面上一点点向右流动的反光
                    float glint = smoothstep(0.72, 0.95, noise1(local.x * 3.1 - _Time.y * 0.9 + local.y * 5.0));
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, covered * glint * 0.35);
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate(frontLine) * 0.85);
                }

                // 靠水一侧的柔和泡沫：透明像素（河面）往陆地方向 f 距离内有陆地时画泡沫，宽度随位置和时间轻微起伏。
                float foam = 0.0;
                if (_FoamStrength > 0.001 && a < 0.99)
                {
                    float w = _FoamWidth * (0.6 + 0.8 * noise1(local.x * 1.3 + _Time.y * 0.35));
                    float aLand = landAlpha(u, v01 + _LandDirY * (w / imageH));
                    float aLandNear = landAlpha(u, v01 + _LandDirY * (w * 0.45 / imageH));
                    foam = (1.0 - a) * (aLand * 0.55 + aLandNear * 0.45);
                    foam *= _FoamStrength * (0.75 + 0.25 * sin(_Time.y * 1.7 + local.x * 2.3));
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
