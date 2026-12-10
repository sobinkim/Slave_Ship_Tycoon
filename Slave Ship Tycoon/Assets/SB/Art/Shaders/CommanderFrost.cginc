#ifndef SB_COMMANDER_FROST_INCLUDED
#define SB_COMMANDER_FROST_INCLUDED

float4 _CommanderFrostBody;
float4 _CommanderFrostThaw;
float4 _FrostArmorBounds;
float4 _FrostArmorState;

float FrostHash(float2 cell)
{
    float3 p = frac(cell.xyx * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float FrostPlateDistance(float2 offset)
{
    float2 facet = abs(offset);
    return max(facet.y * 1.27, facet.x * 0.95 + facet.y * 0.57);
}

float CommanderFrostThawCoverage(float2 local)
{
    float remainingIce = _CommanderFrostThaw.z;
    float2 grid = float2(40.0, 28.0);
    float2 body = local / max(_CommanderFrostThaw.xy, 0.01);
    float2 texel = floor(body * grid);
    body = (texel + 0.5) / grid;

    float2 upper = body - float2(0.29, 0.64);
    float2 lower = body - float2(0.72, 0.43);
    upper.y -= upper.x * 0.40;
    lower.y += lower.x * 0.30;
    float shape = min(FrostPlateDistance(upper), FrostPlateDistance(lower) + 0.08);
    float thickIce = 1.0 - smoothstep(0.0, 0.48, shape);
    float thinIce = lerp(0.27, 0.08, saturate(body.y));
    float grain = FrostHash(floor(texel * 0.5)) - 0.5;
    float thickness = lerp(thinIce, 1.02, thickIce) + grain * 0.07;
    float release = smoothstep(0.0, 1.0, _CommanderFrostThaw.w);
    float meltDepth = lerp(0.34, 1.0, 1.0 - remainingIce);
    float coverage = smoothstep(-0.10, 0.10, thickness - meltDepth);
    return lerp(1.0, coverage, release) * smoothstep(0.0, 0.19, remainingIce);
}

float3 ApplyCommanderFrost(float3 source, float2 world)
{
    if (_CommanderFrostBody.x <= 0.0) return source;

    float2 local = world - _CommanderFrostBody.yz;
    float2 pixel = floor(local * 80.0) / 80.0;
    float patch = FrostHash(floor(pixel * float2(12.0, 19.0)));
    float grain = FrostHash(floor(local * 80.0));
    float seam = abs(frac(pixel.x * 4.6 - pixel.y * 6.7
        + floor(pixel.y * 12.0) * 0.13) - 0.5);
    float glaze = (1.0 - smoothstep(0.018, 0.064, seam)) * smoothstep(0.32, 0.61, patch);
    float luminance = saturate(dot(source, float3(0.2126, 0.7152, 0.0722)));
    float3 cool = lerp(source, luminance * float3(0.70, 1.10, 1.40), 0.68);
    cool += float3(0.18, 0.37, 0.53) * (0.19 + luminance * 0.49 + patch * 0.34);
    cool += float3(0.28, 0.52, 0.65) * (glaze * 0.44 + step(0.92, grain) * 0.13);
    float age = max(0.0, _Time.y - _CommanderFrostBody.w);
    float glintDistance = abs(pixel.x * 0.43 + pixel.y * 0.68 - (age - 0.17) * 2.65);
    float glint = (1.0 - smoothstep(0.012, 0.09, glintDistance)) *
        smoothstep(0.05, 0.29, age) * (1.0 - smoothstep(0.61, 0.92, age));
    cool += float3(0.095, 0.22, 0.29) * glint * smoothstep(0.15, 0.53, luminance);
    float coverage = _CommanderFrostThaw.z > 0.0 ? CommanderFrostThawCoverage(local) : _CommanderFrostBody.x;
    return lerp(source, saturate(cool), coverage);
}

float FrostArmorPlate(float2 plateUV, float2 center, float2 halfSize)
{
    float2 d = plateUV - center;
    d.y -= d.x * 0.26;
    d = abs(d / halfSize);
    return max(max(d.x, d.y), (d.x + d.y) * 0.68);
}

float3 ApplyFrostArmor(float3 source, float2 world)
{
    float build = _FrostArmorState.z;
    if (build <= 0.0) return source;

    float2 grid = float2(80.0, 64.0);
    float2 plateUV = (floor((world - _FrostArmorBounds.xy) * _FrostArmorBounds.zw * grid) + 0.5) / grid;
    float rear = FrostArmorPlate(plateUV, float2(0.23, 0.15), float2(0.14, 0.10));
    float side = FrostArmorPlate(plateUV, float2(0.50, 0.17), float2(0.17, 0.12));
    float bow = FrostArmorPlate(plateUV, float2(0.78, 0.22), float2(0.17, 0.16));
    float plate = min(min(rear, side), bow);
    float form = saturate(build * 1.33 - (1.0 - plateUV.x) * 0.33);
    if (plate > 1.0 || form <= 0.0) return source;

    // Broad blue faces and a bright upper bevel give each plate a visible edge.
    float upper = step(0.15 + plateUV.x * 0.08, plateUV.y);
    float edge = step(0.76, plate);
    float facet = step(0.40, frac(plateUV.x * 4.0 - plateUV.y * 2.2));
    float grain = FrostHash(floor(plateUV * grid * 0.5));
    float3 ice = lerp(float3(0.12, 0.40, 0.62), float3(0.36, 0.75, 0.88), 0.26 + facet * 0.43);
    ice = lerp(ice, lerp(float3(0.10, 0.27, 0.45), float3(0.73, 0.94, 0.99), upper), edge * 0.85);
    ice += float3(0.06, 0.11, 0.13) * step(0.91, grain);

    float2 hit = plateUV - _FrostArmorState.xy;
    float dist = length(hit);
    float progress = _FrostArmorState.w;
    float flare = (1.0 - smoothstep(0.02, 0.19, dist)) * (1.0 - smoothstep(0.0, 0.30, progress));
    float pulse = 1.0 - smoothstep(0.015, 0.045, abs(dist - progress * 0.46));
    pulse *= (1.0 - smoothstep(0.18, 0.61, progress));

    float jog = (frac(floor(hit.y * 40.0) * 0.5) - 0.25) * 0.026;
    float split = min(abs(hit.x - hit.y * 0.65 + jog), abs(hit.y + hit.x * 0.47 - jog));
    float crack = (1.0 - step(0.013, split)) * (1.0 - step(0.22, dist));
    crack *= smoothstep(0.0, 0.12, progress) * (1.0 - smoothstep(0.52, 0.97, progress));
    ice = lerp(ice, float3(0.09, 0.23, 0.44), crack * 0.88);
    ice = lerp(ice, float3(0.88, 0.99, 1.0), saturate(flare * 0.95 + pulse * 0.7));
    return lerp(source, ice, form * (0.64 + edge * 0.18 + flare * 0.16));
}

#endif
