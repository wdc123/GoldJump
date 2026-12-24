Shader "GoldJump/RiverFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HighlightColor ("Highlight Color", Color) = (0.95, 0.99, 1, 1)
        _FlowSpeed ("Flow Speed (world/s)", Float) = 0.95
        _HighlightStrength ("Highlight Strength", Range(0,1)) = 0.30
        _RippleScale ("Ripple Noise Scale", Float) = 0.75
        _RippleSpeed ("Ripple Scroll Factor", Float) = 1.7
        _ShadeStrength ("Flowing Shade Strength", Range(0,1)) = 0.08
        _Alpha ("Alpha", Range(0,1)) = 1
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
            fixed4 _HighlightColor;
            float _FlowSpeed;
            float _HighlightStrength;
            float _RippleScale;
            float _RippleSpeed;
            float _ShadeStrength;
            float _Alpha;

            // 通过 MaterialPropertyBlock 按关卡河道传入（世界坐标）
            float4 _FlowOriginWS;   // 保留（置 0，实际原点由全局 _TerrainOriginWS 提供）
            float4 _FlowDirWS;      // xyz = 起点 -> 终点 的单位方向（沿河道轴）
            float4 _FlowSideWS;     // xyz = 垂直于河道方向的单位方向
            float4 _TileSize;       // x = 河道贴图横向宽度，y = 每块贴图沿河道方向的长度（世界单位）
            float4 _TerrainOriginWS; // 全局：河道画布当前世界位置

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
                // 底图严格按资源图原始 UV 采样：Sticker/river 的纹理、颜色、岸线形状原样显示，
                // 不做裁切 / 拉伸 / 重绘，保证和资源图展示一致。
                fixed4 col = tex2D(_MainTex, i.texcoord) * i.color;

                // 流动感由世界坐标下的程序化高光 / 明暗波纹叠加实现：
                // _FlowDirWS 指向屏幕水平向右（从左到右流动），高光与明暗波随时间向右滚动；
                // 纹理位置钉在世界空间，摄像机跟随棋子移动时不会跳动。
                float3 rel = i.worldPos - _TerrainOriginWS.xyz - _FlowOriginWS.xyz;
                float along = dot(rel, _FlowDirWS.xyz);
                float across = dot(rel, _FlowSideWS.xyz);
                float phase = along - _Time.y * _FlowSpeed * _RippleSpeed;

                float n1 = fbm(float2(across * _RippleScale * 1.6, phase * _RippleScale));
                float n2 = fbm(float2(across * _RippleScale * 3.1 + 5.2, phase * _RippleScale * 1.7 + 2.3));
                float shimmer = smoothstep(0.54, 0.86, n1 * 0.62 + n2 * 0.48);
                float streak = smoothstep(0.70, 0.95, n2) * smoothstep(0.24, 0.8, n1);
                float highlight = saturate((shimmer * 0.32 + streak * 0.42) * _HighlightStrength);

                // 轻微流动明暗波：只调制亮度 ±(_ShadeStrength)，不改变原图色相与图案。
                float wave = sin(along * 1.9 - _Time.y * _FlowSpeed * 2.6 + sin(across * 1.6) * 1.4) * 0.5 + 0.5;
                col.rgb *= 1.0 + (wave - 0.5) * 2.0 * _ShadeStrength * col.a;

                // 高光只在原图不透明的河面上叠加，透明岸线边缘保持原样。
                col.rgb = lerp(col.rgb, _HighlightColor.rgb, saturate(highlight) * col.a);
                col.a *= _Alpha;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
