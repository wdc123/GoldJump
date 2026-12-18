// 河流公共函数：水面 RiverWater.shader 和台子 PlatformSprite.shader 共用同一套波浪，
// 保证台身上的水线和水面一起起伏。参数由 RiverWater.cs 每帧写入全局变量。
#ifndef GOLDJUMP_RIVER_COMMON_INCLUDED
#define GOLDJUMP_RIVER_COMMON_INCLUDED

float _RiverTime;
float _RiverLevel;
float4 _RiverFlowDir;
float _RiverWaveAmp;
float _RiverWaveLength;
float _RiverWaveSpeed;

// 台子落水冲击波（由 RiverWater.AddImpact 写入全局变量）：
// xy = 落点世界 xz，z = 起始时间（unscaledTime），w = 冲击强度（<=0 表示空槽）。
float4 _RiverImpact0;
float4 _RiverImpact1;
float4 _RiverImpact2;
float4 _RiverImpact3;

float2 RiverFlowDir()
{
    float2 f = _RiverFlowDir.xz;
    return dot(f, f) > 1e-6 ? normalize(f) : float2(1, 0);
}

void RiverAddWave(float2 p, float2 d, float k, float a, float t, inout float h, inout float2 grad)
{
    float ph = k * dot(d, p) - t;
    h += a * sin(ph);
    grad += a * k * cos(ph) * d;
}

// 单次落水冲击：向外扩散的环形浪涌 + 浪峰翻卷。叠加到高度 h、梯度 grad 和翻涌白沫 foam。
void RiverImpactOne(float2 p, float4 imp, inout float h, inout float2 grad, inout float foam)
{
    float strength = imp.w;
    if (strength <= 0.0001)
    {
        return;
    }

    float age = _RiverTime - imp.z;
    if (age < 0.0 || age > 2.0)
    {
        return;
    }

    float2 d = p - imp.xy;
    float dist = length(d);
    float2 dir = d / max(dist, 0.001);

    float decay = saturate(1.0 - age / 2.0);
    decay *= decay;

    // 浪圈随时间向外扩散，波幅随 age 衰减。
    float front = 0.25 + age * 3.1;
    float band = (dist - front) * 1.15;
    float env = exp(-band * band);
    float k = 3.4;
    float ph = (dist - front) * k;
    float amp = strength * 0.24 * decay;
    h += amp * env * cos(ph);

    float dEnv = -2.0 * band * 1.15 * env;
    float df = dEnv * cos(ph) - env * k * sin(ph);
    grad += amp * df * dir;

    // 落点中心的水花翻涌：中心最浓、向外扩散变淡。
    float churn = saturate(1.0 - dist / (0.6 + age * 1.5));
    churn *= churn;
    foam += strength * decay * (churn * 1.5 + env * 0.55);
}

void RiverImpactAll(float2 p, inout float h, inout float2 grad, inout float foam)
{
    RiverImpactOne(p, _RiverImpact0, h, grad, foam);
    RiverImpactOne(p, _RiverImpact1, h, grad, foam);
    RiverImpactOne(p, _RiverImpact2, h, grad, foam);
    RiverImpactOne(p, _RiverImpact3, h, grad, foam);
}

// 四组不同方向/波长的正弦波叠加（主波沿水流方向）+ 台子落水冲击波。返回高度（相对水位）和高度梯度。
void RiverWaves(float2 p, out float h, out float2 grad)
{
    float2 f = RiverFlowDir();
    float2 q = float2(-f.y, f.x);
    float k = 6.2831853 / max(_RiverWaveLength, 0.05);
    float t = _RiverTime * _RiverWaveSpeed;
    float a = _RiverWaveAmp;
    h = 0;
    grad = 0;
    RiverAddWave(p, f, k, a * 0.55, t, h, grad);
    RiverAddWave(p, normalize(f * 0.8 + q * 0.6), k * 1.37, a * 0.30, t * 1.10, h, grad);
    RiverAddWave(p, normalize(f * 0.6 - q * 0.8), k * 0.83, a * 0.25, t * 0.90, h, grad);
    RiverAddWave(p, normalize(f + q * 0.25), k * 2.00, a * 0.12, t * 1.60, h, grad);

    float foam = 0.0;
    RiverImpactAll(p, h, grad, foam);
}

// 只取冲击波的白沫强度和高度梯度（用于水面像素阶段的法线扰动与白沫）。
void RiverImpactFoamAndGrad(float2 p, out float foam, out float2 grad)
{
    float h = 0.0;
    grad = 0.0;
    foam = 0.0;
    RiverImpactAll(p, h, grad, foam);
}

float RiverHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float RiverNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3 - 2 * f);
    float a = RiverHash21(i);
    float b = RiverHash21(i + float2(1, 0));
    float c = RiverHash21(i + float2(0, 1));
    float d = RiverHash21(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

#endif
