#ifndef SB_PETRIFICATION_INCLUDED
#define SB_PETRIFICATION_INCLUDED

float4 _PetrifyStone;
float4 _PetrifyBounds;

float PetrificationMotionTime()
{
    return _PetrifyStone.z > 0.5 ? _PetrifyStone.w : _Time.y;
}

float PetrificationNoise(float2 cell)
{
    return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
}

float3 ApplyPetrification(float3 source, float2 world)
{
    if (_PetrifyStone.x <= 0.0) return source;

    float2 local = world - _PetrifyBounds.xy;
    float2 pixels = floor(local * 83.0) / 83.0;
    float grit = PetrificationNoise(floor(local * 83.0));
    float block = PetrificationNoise(floor(local * 19.0));
    float edge = saturate(pixels.y / _PetrifyBounds.z + (block - 0.5) * 0.18);
    float front = lerp(-0.06, 1.06, _PetrifyStone.x);
    float coverage = 1.0 - smoothstep(front - 0.05, front + 0.02, edge);
    float rim = coverage * smoothstep(front - 0.09, front - 0.018, edge);

    float vein = abs(frac(pixels.x * 4.5 + pixels.y * 2.3
        + floor(pixels.y * 11.0) * 0.12 + block * 0.12) - 0.5);
    float crack = (1.0 - smoothstep(0.033, 0.088, vein)) * smoothstep(0.35, 0.52, block);
    float release = _PetrifyStone.y;
    float fracture = sin(release * UNITY_PI);
    float debris = 1.0 - smoothstep(block - 0.08, block + 0.08, lerp(-0.09, 1.09, release));
    coverage *= debris;
    float luminance = dot(source, float3(0.2126, 0.7152, 0.0722));
    float shade = 0.08 + luminance * 0.82 + (grit - 0.5) * 0.075 + (block - 0.5) * 0.11;
    float3 stone = saturate(shade * float3(0.95, 0.98, 1.07)
        - crack * (0.14 + fracture * 0.3));
    stone += rim * float3(0.28, 0.12, 0.20) + crack * fracture * float3(0.25, 0.18, 0.20);
    return lerp(source, stone, coverage);
}

#endif
