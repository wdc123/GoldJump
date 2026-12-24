Shader "GoldJump/LandFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Land Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TileSize ("Tile Size (world x,y)", Vector) = (2.8, 2.8, 0, 0)
        _ShoreY ("Shore Local Y", Float) = 0
        _LandDirY ("Land Dir Y (+1 above / -1 below)", Float) = 1
        // 0 = 源图矩形镜像平铺（干草陆地 hay）
        // 1 = 源图矩形上方纯青草区域镜像平铺（青草陆地内部填充）
        // 2 = 岸线剖面带：水平镜像平铺，垂直方向把源图矩形从岸线铺到 _BankHeight 高
        _FillMode ("Fill Mode (0/1/2)", Float) = 0
        _BankHeight ("Bank Strip Height (world)", Float) = 5.2
        // 采样的源图 UV 矩形 (uMin, vMin, uMax, vMax)，用来裁掉 AI 资源图右下角的水印区域
        _UvRect ("Source UV Rect (min.xy max.zw)", Vector) = (0, 0, 1, 1)
        // 草地内部填充与岸线剖面带交叠时的羽化高度（world）：距 _ShoreY 该高度内 alpha 由 0 渐变到 1
        _FadeHeight ("Top Fade Height (world)", Float) = 0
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
            float _ShoreY;
            float _LandDirY;
            float _FillMode;
            float _BankHeight;
            float4 _UvRect;
            float _FadeHeight;

            // 全局地形坐标（画布原点世界坐标与屏幕右 / 上方向）
            float4 _TerrainOriginWS;
            float4 _TerrainRightWS;
            float4 _TerrainUpWS;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            // 镜像平铺坐标：0 -> 0，0.5 -> 1，1 -> 0，首尾连续，原始贴图直接平铺也不会出现接缝。
            float mirror01(float t)
            {
                return abs(frac(t) * 2.0 - 1.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 rel = i.worldPos - _TerrainOriginWS.xyz;
                float2 local = float2(dot(rel, _TerrainRightWS.xyz), dot(rel, _TerrainUpWS.xyz));

                // 陆地严格裁切在岸线以内：岸线以外（河面一侧）不绘制任何陆地像素；
                // 岸线以内始终完全不透明（alpha = 1），河水层不会透过陆地显示，保证两侧陆地上没有水。
                float d = (local.y - _ShoreY) * _LandDirY;
                clip(d + 0.0001);

                float2 tile = max(_TileSize.xy, float2(0.001, 0.001));
                float u01;
                float v01;
                float alpha = 1.0;
                if (_FillMode > 1.5)
                {
                    // 岸线剖面带：水平方向镜像平铺；垂直方向 0 在岸线（源图矩形底边，层次泥土），
                    // 1 在岸线带顶部（源图矩形顶边，草地内部）。
                    u01 = mirror01(local.x / tile.x);
                    v01 = saturate(d / max(_BankHeight, 0.001));
                }
                else
                {
                    float2 t = local / tile;
                    u01 = mirror01(t.x);
                    v01 = mirror01(t.y);
                    if (_FillMode > 0.5 && _FadeHeight > 0.001)
                    {
                        // 草地区域填充与下方不透明岸线带的草地部分交叠羽化，消除拼接缝；
                        // 羽化区下面是同一张 grass 图的岸线带（也是陆地），不会透出河水。
                        alpha = smoothstep(0.0, _FadeHeight, d);
                    }
                }

                float2 uv = float2(lerp(_UvRect.x, _UvRect.z, u01), lerp(_UvRect.y, _UvRect.w, v01));
                fixed4 col = tex2D(_MainTex, uv) * i.color;

                // 陆地 alpha 只可能因顶部羽化为 0~1，其余恒为 1：不会透出河水。
                col.a *= alpha;
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
