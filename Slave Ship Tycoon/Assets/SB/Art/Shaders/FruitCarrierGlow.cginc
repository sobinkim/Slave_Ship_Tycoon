#ifndef SB_FRUIT_CARRIER_GLOW_INCLUDED
#define SB_FRUIT_CARRIER_GLOW_INCLUDED

float _FruitCarrierGlow;
float4 _MainTex_TexelSize;

float3 ApplyFruitCarrierGlow(float3 rgb, sampler2D spriteTexture, float2 uv, float alpha)
{
    if (_FruitCarrierGlow <= 0.0) return rgb;

    // Keep the rim readable at battle-camera scale, even on high-resolution sprites.
    float2 screenPixelUv = abs(ddx(uv)) + abs(ddy(uv));
    float2 stepUv = max(_MainTex_TexelSize.xy * 2.0, screenPixelUv * 2.5);
    float neighborAlpha = min(
        min(tex2D(spriteTexture, uv + float2(stepUv.x, 0)).a, tex2D(spriteTexture, uv - float2(stepUv.x, 0)).a),
        min(tex2D(spriteTexture, uv + float2(0, stepUv.y)).a, tex2D(spriteTexture, uv - float2(0, stepUv.y)).a));
    float edge = saturate((alpha - neighborAlpha) * 2.5);
    float age = max(0.0, _Time.y - (_FruitCarrierGlow - 1.0));
    float arrival = 1.0 - smoothstep(0.12, 1.35, age);
    float phase = frac(uv.x - uv.y * 0.42 - age * 0.78);
    float sweep = smoothstep(0.13, 0.21, phase) * (1.0 - smoothstep(0.25, 0.34, phase));

    float luminance = saturate(dot(rgb, float3(0.2126, 0.7152, 0.0722)));
    float3 gold = lerp(float3(0.22, 0.075, 0.008), float3(1.0, 0.57, 0.028),
        smoothstep(0.025, 0.32, luminance));
    gold = lerp(gold, float3(1.0, 0.88, 0.25), smoothstep(0.24, 0.76, luminance));

    float glint = (1.0 - smoothstep(0.014, 0.044, abs(phase - 0.23)))
        * smoothstep(0.035, 0.28, luminance);
    float surface = smoothstep(0.020, 0.19, luminance);
    float shimmer = 0.5 + 0.5 * sin(age * 5.5);
    gold = lerp(gold, float3(1.0, 0.79, 0.16), surface * (sweep * 0.36 + arrival * 0.22 + shimmer * 0.08));
    float rimGlint = edge * surface * (0.12 + sweep * 0.34);
    return lerp(gold, float3(1.0, 0.96, 0.67), saturate(glint * 0.82 + rimGlint));
}

#endif
