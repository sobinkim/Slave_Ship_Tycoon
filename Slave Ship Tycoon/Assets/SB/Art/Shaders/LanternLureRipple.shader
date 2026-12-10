Shader "Fleet/Lantern Lure Ripple"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [PerRendererData] _RippleAge ("Time Since Activation", Float) = 0
        [PerRendererData] _RippleShutdown ("Final Emission Time And Opacity", Vector) = (-1,1,0,0)
        _RippleColor ("Ripple Color", Color) = (1,.65,.26,1)
        _RippleStrength ("Ripple Strength", Range(0,1)) = .62
        _RippleInterval ("Seconds Between Ripples", Range(.25,1.5)) = .65
        _RippleIrregularity ("Contour Irregularity", Range(0,.15)) = .078
        _RipplePixelGrid ("Pixels Across Diameter", Range(64,256)) = 112
        _RippleFillOpacity ("Background Opacity", Range(0,.18)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off
        Blend SrcAlpha One
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _RippleAge, _RippleStrength, _RippleInterval, _RippleIrregularity, _RipplePixelGrid;
            float _RippleFillOpacity;
            float4 _RippleShutdown;
            fixed4 _RippleColor;

            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Fragment { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };

            Fragment vert(Input input)
            {
                Fragment output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float2 Ripple(float distance, float angle, float progress, float seed)
            {
                float radius = lerp(.08, .99, progress);
                // Low harmonics bend the full contour while the smaller ridges travel along it.
                float drift = progress * 1.9;
                float contour = sin(angle * 3.0 + seed + drift) * .56
                    + sin(angle * 5.0 - seed * .73 + drift * .69) * .30
                    + sin(angle * 9.0 + seed * 1.47 - drift) * .14;
                float deformation = smoothstep(0.0, .19, progress) * (1.0 - .70 * progress);
                radius += contour * deformation * _RippleIrregularity;

                float crest = .5 + .5 * sin(angle * 7.0 + seed + drift);
                float width = lerp(.012, .021, crest) * lerp(1.0, .78, progress);
                float offset = distance - radius;
                float ridge = 1.0 - smoothstep(width * .37, width, abs(offset));
                ridge = floor(ridge * 3.999) / 3.0;
                float shoulder = 1.0 - smoothstep(width * .7, width * 3.5, abs(offset + width * .48));
                shoulder = floor(shoulder * 3.999) / 3.0;
                float fade = smoothstep(0.0, .11, progress) * (1.0 - smoothstep(.68, 1.0, progress));
                return float2(ridge * lerp(.14, .70, crest), shoulder * lerp(.07, .23, crest)) * fade;
            }

            fixed4 frag(Fragment input) : SV_Target
            {
                float2 pixel = (floor(input.uv * _RipplePixelGrid) + .5) / _RipplePixelGrid * 2.0 - 1.0;
                float distance = length(pixel);
                if (distance >= 1.0) return 0;

                float angle = atan2(pixel.y, pixel.x);
                float cycle = _RippleAge / _RippleInterval;
                float finalEmission = _RippleShutdown.x;
                float current = floor(finalEmission < 0.0 ? cycle : min(cycle, finalEmission / _RippleInterval));
                float2 light = 0.0;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    float index = current - i;
                    if (index < 0.0) continue;
                    float progress = (cycle - index) / 3.0;
                    if (progress >= 1.0) continue;
                    float seed = frac(index * .618034) * 6.283185;
                    light += Ripple(distance, angle, progress, seed);
                }

                float edgeFade = 1.0 - smoothstep(.955, 1.0, distance);
                float fill = (1.0 - smoothstep(.17, .96, distance)) * _RippleFillOpacity;
                fill *= smoothstep(0.0, .72, cycle);
                float brightness = (light.x + light.y) * _RippleStrength + fill;
                float3 crestColor = lerp(_RippleColor.rgb, float3(1.0, .91, .64), .62);
                float3 color = lerp(_RippleColor.rgb, crestColor, light.x * _RippleStrength / max(brightness, .001));
                return fixed4(color, saturate(brightness * edgeFade * _RippleColor.a * _RippleShutdown.y));
            }
            ENDCG
        }
    }
}
