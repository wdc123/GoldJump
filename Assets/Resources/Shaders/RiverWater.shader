// 河流水面：顶点叠加多组正弦波形成水浪起伏，像素阶段叠加流动的细碎波纹法线和浪尖/水流白沫。
// 内置渲染管线半透明 Surface Shader（预乘 alpha，高光不随透明度衰减）。
// 渲染顺序：台子水下部分（Transparent-20）→ 水面（Transparent-10）→ 台子水上部分 / 棋子特效（Transparent）。
// 波浪参数由 RiverWater.cs 写入全局变量，和台子贴图上的水线共用 RiverCommon.cginc 里的同一套波浪。
Shader "GoldJump/RiverWater"
{
    Properties
    {
        _ShallowColor ("Water Color", Color) = (0.66, 0.86, 0.95, 1)
        _CrestColor ("Crest Color", Color) = (0.80, 0.93, 0.98, 1)
        _FoamColor ("Foam Color", Color) = (0.95, 0.99, 1, 1)
        _FlowSpeed ("Flow Speed", Float) = 0.55
        _RippleScale ("Ripple Scale", Float) = 1.6
        _RippleStrength ("Ripple Normal Strength", Float) = 0.45
        _FoamAmount ("Foam Amount", Range(0, 1)) = 0.32
        _WaterAlpha ("Water Opacity", Range(0, 1)) = 0.3
        _Glossiness ("Smoothness", Range(0, 1)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        ZWrite Off
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard vertex:vert alpha:premul noforwardadd noshadow nolightmap nodynlightmap nodirlightmap nometa nofog
        #pragma target 3.0
        #include "RiverCommon.cginc"

        fixed4 _ShallowColor;
        fixed4 _CrestColor;
        fixed4 _FoamColor;
        float _FlowSpeed;
        float _RippleScale;
        float _RippleStrength;
        float _FoamAmount;
        half _WaterAlpha;
        half _Glossiness;

        struct Input
        {
            float3 worldPos;
            float waveH;
        };

        // 细碎波纹的高度梯度（解析求导），只用于扰动法线，不改变几何。
        float2 RippleGrad(float2 p, float t)
        {
            const float2 d1 = float2(0.83, 0.56);
            const float2 d2 = float2(-0.38, 0.92);
            const float2 d3 = float2(0.97, -0.24);
            float2 g = 0;
            g += d1 * cos(dot(p, d1) * 3.1 + t * 1.7) * 3.1;
            g += d2 * cos(dot(p, d2) * 4.3 - t * 2.1) * 4.3 * 0.6;
            g += d3 * cos(dot(p, d3) * 5.7 + t * 2.6) * 5.7 * 0.35;
            return g * 0.08;
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // 水面网格不旋转不缩放，物体空间与世界空间只差平移。
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float h;
            float2 g;
            RiverWaves(wp.xz, h, g);
            v.vertex.y += h;
            v.normal = normalize(float3(-g.x, 1, -g.y));
            v.tangent = float4(normalize(float3(1, g.x, 0)), 1);
            o.waveH = h;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 f = RiverFlowDir();
            float2 q = float2(-f.y, f.x);
            float2 ps = IN.worldPos.xz - f * (_RiverTime * _FlowSpeed);

            // 切线空间：x 对应世界 +X，y 对应世界 -Z，z 为法线方向。
            float2 g = RippleGrad(ps * _RippleScale, _RiverTime) * _RippleStrength;

            // 台子落水冲击波：计算局部翻涌白沫和径向波纹梯度，叠加到法线上。
            float impactFoam;
            float2 impactGrad;
            RiverImpactFoamAndGrad(IN.worldPos.xz, impactFoam, impactGrad);
            g += impactGrad * 1.4;
            o.Normal = normalize(float3(-g.x, g.y, 1));

            float hn = saturate(IN.waveH / max(_RiverWaveAmp, 1e-3) * 0.5 + 0.5);
            float3 col = lerp(_ShallowColor.rgb, _CrestColor.rgb, smoothstep(0.5, 1.0, hn));

            // 沿水流方向拉长的两层噪声形成细碎的流动白沫条纹，浪尖处额外加一层白沫。
            float2 streakUv = float2(dot(ps, f) * 1.2, dot(ps, q) * 4.5);
            float n1 = RiverNoise(streakUv * 2.6) * 0.6 + RiverNoise(streakUv * 5.3 + 7.1) * 0.4;
            float n2 = RiverNoise(ps * 5.5 + 17.0) * 0.6 + RiverNoise(ps * 11.0 + 3.3) * 0.4;
            float streak = smoothstep(0.66, 0.92, n1) * smoothstep(0.40, 0.75, n2);
            float crest = smoothstep(0.75, 1.0, hn) * smoothstep(0.50, 0.85, n2);
            float baseFoam = saturate(streak + crest * 0.8) * _FoamAmount;
            float impactWhite = saturate(impactFoam) * 0.9;
            float foam = saturate(baseFoam + impactWhite);

            o.Albedo = lerp(col, _FoamColor.rgb, foam);
            o.Metallic = 0;
            o.Smoothness = lerp(_Glossiness, 0.3, foam);
            o.Emission = _FoamColor.rgb * foam * 0.2;
            // 清水半透明（水下台子清晰可见），浪尖略浓，白沫处更不透明。
            o.Alpha = lerp(_WaterAlpha + 0.1 * hn, 0.85, foam);
        }
        ENDCG
    }

    FallBack "Transparent/Diffuse"
}
