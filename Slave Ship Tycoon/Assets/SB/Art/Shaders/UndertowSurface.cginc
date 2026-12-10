#ifndef UNDERTOW_SURFACE_INCLUDED
#define UNDERTOW_SURFACE_INCLUDED

float4 _UndertowSurface;
float4 _UndertowCurse;
float _UndertowRiseOffset;

float2 UndertowWaterPose(float2 world)
{
    if (abs(_UndertowSurface.w) > 0.001)
    {
        float sn, cs;
        sincos(_UndertowSurface.w, sn, cs);
        float2 offset = world - _UndertowCurse.yz;
        world = _UndertowCurse.yz + float2(cs * offset.x - sn * offset.y, sn * offset.x + cs * offset.y);
    }
    world.y -= _UndertowSurface.x;
    world.x += _UndertowRiseOffset;
    return world;
}

float4 UndertowClipPosition(float4 vertex)
{
    float3 world = mul(unity_ObjectToWorld, vertex).xyz;
    world.xy = UndertowWaterPose(world.xy);
    return UnityWorldToClipPos(world);
}

void ClipUndertowSurface(float2 originalWorld)
{
    if (_UndertowSurface.z > 0.5)
        clip(UndertowWaterPose(originalWorld).y - _UndertowSurface.y);
}

float3 ApplyUndertowCurse(float3 paint, float2 world)
{
    if (_UndertowCurse.x <= 0.001) return paint;

    float2 body = (world - _UndertowCurse.yz) / max(0.1, _UndertowCurse.w);
    float underlight = 1.0 - smoothstep(-0.50, 0.42, body.y);
    float drift = 0.5 + 0.5 * sin(body.x * 2.7 + body.y * 3.8 - _Time.y * 3.2);
    float sheen = smoothstep(0.52, 0.96, drift);

    float3 chilled = paint * float3(0.58, 0.82, 0.83) + float3(0.014, 0.124, 0.110);
    chilled += float3(0.039, 0.115, 0.097) * underlight;
    chilled += float3(0.040, 0.093, 0.074) * sheen;
    return lerp(paint, saturate(chilled), _UndertowCurse.x * 0.93);
}

#endif
