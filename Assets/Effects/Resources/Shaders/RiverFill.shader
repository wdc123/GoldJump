Shader "GoldJump/RiverFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Seamless Water Tile (Repeat)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TileSize ("Water Tile World Size", Vector) = (3.6, 3.6, 0, 0)
        _HighlightColor ("Highlight Color", Color) = (0.95, 0.99, 1, 1)
        _FlowSpeed ("Center Flow Speed (world/s, left to right)", Float) = 0.42
        _EdgeFlowSpeed ("Edge Flow Speed (world/s)", Float) = 0.07
        _FlowCycle ("Flow Phase Cycle (s)", Float) = 5
        _FlowRampWidth ("Edge-to-Center Speed Ramp Width (world)", Float) = 3
        // 两条岸线在画布局部坐标里的 Y（SceneLand 设置），流速按它们之间的位置分布：中间快、两岸慢。
        [PerRendererData] _FlowMinY ("Flow Bottom Shore Y", Float) = 0
        [PerRendererData] _FlowMaxY ("Flow Top Shore Y", Float) = 0
        _HighlightStrength ("Highlight Strength", Range(0,1)) = 0.30
        _RippleScale ("Ripple Noise Scale", Float) = 0.75
        _RippleSpeed ("Ripple Scroll Factor", Float) = 1.7
        _ShadeStrength ("Flowing Shade Strength", Range(0,1)) = 0.08
        // 两岸岸线在画布局部坐标里的 Y（下岸线 / 上岸线）：只在两条岸线之间的水面上叠加浅水渐变与泡沫水线，
        // 让河流与两侧陆地之间有层次过渡；陆地范围内被不透明陆地完全盖住，不会出现在陆地上。
        _RiverMinY ("River Bottom Shore Local Y", Float) = -1000
        _RiverMaxY ("River Top Shore Local Y", Float) = -1000
        _ShallowColor ("Shallow Water Color", Color) = (0.72, 0.94, 0.98, 1)
        _ShallowWidth ("Shallow Width (world)", Float) = 0.32
        _ShallowStrength ("Shallow Strength", Range(0,1)) = 0.38
        _FoamColor ("Shore Foam Color", Color) = (0.96, 1, 1, 1)
        _FoamWidth ("Shore Foam Width (world)", Float) = 0.085
        _FoamStrength ("Shore Foam Strength", Range(0,1)) = 0.80
        // 直接使用 Sticker/river 资源图：只取图中完全不透明的水面区域 _UvRect 重复平铺（_UseRect = 1），
        // 接缝处与错开半格的另一份采样交叉淡化，看不出拼接线，也没有镜像对称。
        // _UseRect = 0 时按旧方式把无缝水面贴图 Repeat 平铺。
        _UseRect ("Tile Source Rect (0/1)", Float) = 0
        // 清澈度：把水面颜色向浅青色 _ClearColor 收拢（_Contrast 越小，深色越浅、白色浪花越淡，水看起来越清、越平静）。
        _ClearColor ("Clear Water Color", Color) = (0.40, 0.72, 0.74, 1)
        _Contrast ("Water Contrast", Range(0, 1)) = 0.62
        _Brightness ("Water Brightness", Float) = 1.06
        _UvRect ("Source Rect (min.xy max.zw)", Vector) = (0, 0, 1, 1)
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
                float2 texcoord : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _TileSize;
            fixed4 _HighlightColor;
            float _FlowSpeed;
            float _HighlightStrength;
            float _RippleScale;
            float _RippleSpeed;
            float _ShadeStrength;
            float _RiverMinY;
            float _RiverMaxY;
            fixed4 _ShallowColor;
            float _ShallowWidth;
            float _ShallowStrength;
            fixed4 _FoamColor;
            float _FoamWidth;
            float _FoamStrength;
            float _UseRect;
            fixed4 _ClearColor;
            float _Contrast;
            float _Brightness;
            float _EdgeFlowSpeed;
            float _FlowCycle;
            float _FlowRampWidth;
            float _FlowMinY;
            float _FlowMaxY;
            float4 _UvRect;

            float2 RectUv(float2 f)
            {
                return float2(lerp(_UvRect.x, _UvRect.z, f.x), lerp(_UvRect.y, _UvRect.w, f.y));
            }

            // 区域重复平铺 + 接缝交叉淡化：f 是正常平铺坐标，g 是错开半格的坐标；
            // 靠近 f 的接缝（f 接近 0 / 1）时改用 g 的采样，两份采样只在接缝附近 20% 的范围里混合。
            fixed4 SampleRect(float2 t)
            {
                float2 f = frac(t);
                float2 g = frac(t + 0.5);
                float2 w = smoothstep(0.6, 1.0, abs(f * 2.0 - 1.0));
                fixed4 ff = tex2D(_MainTex, RectUv(f));
                fixed4 gf = tex2D(_MainTex, RectUv(float2(g.x, f.y)));
                fixed4 fg = tex2D(_MainTex, RectUv(float2(f.x, g.y)));
                fixed4 gg = tex2D(_MainTex, RectUv(g));
                return lerp(lerp(ff, gf, w.x), lerp(fg, gg, w.x), w.y);
            }

            float4 _TerrainOriginWS;
            float4 _TerrainRightWS;
            float4 _TerrainUpWS;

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

            // 本像素处的流速：河心最快（_FlowSpeed），向两岸平滑减到 _EdgeFlowSpeed。
            float FlowSpeedAt(float x, float y)
            {
                float span = _FlowMaxY - _FlowMinY;
                if (span < 0.5)
                {
                    return _FlowSpeed;
                }

                // 离最近岸线的距离 d：在 _FlowRampWidth（不超过河宽一半）内从两岸的慢速平滑加速到河心的快速；
                // d 带一点随 x 缓慢变化的起伏，快慢水的分界不是直线。
                float d = min(y - _FlowMinY, _FlowMaxY - y);
                d += (sin(x * 0.31 + 1.3) * 0.6 + sin(x * 0.13 + 4.0) * 0.4) * 0.3;
                float ramp = max(0.3, min(span * 0.5, _FlowRampWidth));
                float profile = pow(sin(saturate(d / ramp) * 1.5707963), 0.85);
                return lerp(_EdgeFlowSpeed, _FlowSpeed, profile);
            }

            // 水面颜色：资源图平铺 + 清澈调色 + 高光 / 明暗波。fx / fy 是随水流平移后的采样坐标，y 是像素真实高度。
            fixed4 WaterColorAt(float fx, float fy, float y)
            {
                float2 tile = max(_TileSize.xy, float2(0.001, 0.001));
                float2 uv = float2(fx / tile.x, fy / tile.y);
                fixed4 col = _UseRect > 0.5 ? SampleRect(uv) : tex2D(_MainTex, uv);

                // 清澈、平缓：压低原图里深色水和白色浪花的反差，整体偏浅青色。
                col.rgb = lerp(_ClearColor.rgb, col.rgb, _Contrast) * _Brightness;

                // 跟着水流走的高光与明暗波（第二个坐标随时间缓慢变化，花纹本身也在慢慢变）。
                float slow = _Time.y * 0.04 * _RippleSpeed;
                float n1 = fbm(float2(fx * _RippleScale, y * _RippleScale * 1.6 + slow));
                float n2 = fbm(float2(fx * _RippleScale * 1.7 + 2.3, y * _RippleScale * 3.1 + 5.2 - slow));
                float shimmer = smoothstep(0.54, 0.86, n1 * 0.62 + n2 * 0.48);
                float streak = smoothstep(0.70, 0.95, n2) * smoothstep(0.24, 0.8, n1);
                float highlight = saturate((shimmer * 0.32 + streak * 0.42) * _HighlightStrength);
                float wave = sin(fx * 1.9 + sin(y * 1.6) * 1.4) * 0.5 + 0.5;
                col.rgb *= 1.0 + (wave - 0.5) * 2.0 * _ShadeStrength;
                col.rgb = lerp(col.rgb, _HighlightColor.rgb, highlight);
                return col;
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
                // 世界坐标在地形屏幕平面上的局部坐标：X = 屏幕水平（向右为 +X），Y = 屏幕垂直。
                float3 rel = i.worldPos - _TerrainOriginWS.xyz;
                float localX = dot(rel, _TerrainRightWS.xyz);
                float localY = dot(rel, _TerrainUpWS.xyz);

                // 河心流得快、两岸流得慢（FlowSpeedAt）。直接按各自速度平移会让纹理随时间越拉越斜，
                // 所以拆成两部分：两岸的慢速 _EdgeFlowSpeed 是整体匀速平移；比两岸多出来的那部分速度
                // 用两个错开半周期的相位交替推进、交叉淡化（流向图做法），拉伸最多只有一个周期的量，看起来是自然的快慢水流。
                float speed = FlowSpeedAt(localX, localY);
                float extra = max(0.0, speed - _EdgeFlowSpeed);
                float cycle = max(_FlowCycle, 0.5);
                float tt = _Time.y / cycle;
                float p0 = frac(tt);
                float p1 = frac(tt + 0.5);
                float w1 = abs(p0 * 2.0 - 1.0);
                // 每个周期重新开始时换一个随机起点，避免同一段水纹来回“呼吸”；随机量按本处的快慢缩放，
                // 两岸（没有额外速度）两个相位采样完全相同，不会有任何淡入淡出。
                float fast = saturate(extra / max(_FlowSpeed - _EdgeFlowSpeed, 0.01));
                float2 jumpScale = _TileSize.xy * 0.5 * fast;
                float2 jump0 = float2(hash21(float2(floor(tt), 3.1)), hash21(float2(floor(tt), 7.7))) * jumpScale;
                float2 jump1 = float2(hash21(float2(floor(tt + 0.5), 5.3)), hash21(float2(floor(tt + 0.5), 1.9))) * jumpScale;
                float drift = _Time.y * _EdgeFlowSpeed;
                fixed4 c0 = WaterColorAt(localX - drift - extra * p0 * cycle + jump0.x, localY + jump0.y, localY);
                fixed4 c1 = WaterColorAt(localX - drift - extra * p1 * cycle + jump1.x, localY + jump1.y, localY);
                fixed4 col = lerp(c0, c1, w1) * i.color;
                // 两岸层次过渡（只在河面内）：靠岸浅水提亮 + 沿岸泡沫水线，噪声随水流从左向右移动。
                float riverLo = min(_RiverMinY, _RiverMaxY);
                float riverHi = max(_RiverMinY, _RiverMaxY);
                if (riverHi - riverLo > 0.01)
                {
                    float edgeDist = min(localY - riverLo, riverHi - localY);
                    float shoreNoise = fbm(float2(localX * 2.4 - _Time.y * 0.85, localY * 4.2 + 3.7));
                    float shallow = 1.0 - smoothstep(0.0, max(_ShallowWidth, 0.001), edgeDist);
                    col.rgb = lerp(col.rgb, _ShallowColor.rgb, saturate(shallow) * _ShallowStrength);
                    float foamWidth = _FoamWidth * (0.55 + 0.9 * shoreNoise);
                    float foam = (1.0 - smoothstep(0.0, max(foamWidth, 0.001), edgeDist)) * saturate(edgeDist * 40.0 + 0.5);
                    col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate(foam) * _FoamStrength);
                }

                col.a = 1.0;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
