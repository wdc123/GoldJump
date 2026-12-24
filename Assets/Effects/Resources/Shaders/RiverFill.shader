Shader "GoldJump/RiverFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Seamless Water Tile (Repeat)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TileSize ("Water Tile World Size", Vector) = (3.6, 3.6, 0, 0)
        _HighlightColor ("Highlight Color", Color) = (0.95, 0.99, 1, 1)
        _FlowSpeed ("Flow Speed (world/s, left to right)", Float) = 0.95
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

                // 无缝水面贴图按世界坐标平铺（Repeat），UV.x 随时间增加方向偏移会让纹理特征向屏幕左方还是右方？
                // uv.x = localX / tile - t * speed / tile，固定纹理特征满足 localX = const + t * speed，即从屏幕左侧向右侧流动。
                float2 tile = max(_TileSize.xy, float2(0.001, 0.001));
                float2 uv = float2(localX / tile.x - _Time.y * _FlowSpeed / tile.x, localY / tile.y);
                fixed4 col = tex2D(_MainTex, uv) * i.color;

                // 叠加向右流动的高光与明暗波（世界坐标噪声，从左到右）。
                float phase = localX - _Time.y * _FlowSpeed * _RippleSpeed;
                float n1 = fbm(float2(phase * _RippleScale, localY * _RippleScale * 1.6));
                float n2 = fbm(float2(phase * _RippleScale * 1.7 + 2.3, localY * _RippleScale * 3.1 + 5.2));
                float shimmer = smoothstep(0.54, 0.86, n1 * 0.62 + n2 * 0.48);
                float streak = smoothstep(0.70, 0.95, n2) * smoothstep(0.24, 0.8, n1);
                float highlight = saturate((shimmer * 0.32 + streak * 0.42) * _HighlightStrength);
                float wave = sin(localX * 1.9 - _Time.y * _FlowSpeed * 2.6 + sin(localY * 1.6) * 1.4) * 0.5 + 0.5;
                col.rgb *= 1.0 + (wave - 0.5) * 2.0 * _ShadeStrength;
                col.rgb = lerp(col.rgb, _HighlightColor.rgb, highlight);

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
