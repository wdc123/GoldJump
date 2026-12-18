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

// 四组不同方向/波长的正弦波叠加，主波沿水流方向。返回高度（相对水位）和高度梯度。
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
