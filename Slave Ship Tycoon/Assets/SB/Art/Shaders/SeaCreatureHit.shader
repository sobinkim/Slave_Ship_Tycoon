Shader "Fleet/Sea Creature Hit"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline", Color) = (0.19,0.16,0.12,1)
        _OutlineWidth ("Outline Width", Range(0,0.12)) = 0.045
        [Enum(Contact Burst,0,Water Chip,1)] _Shape ("Shape", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "WaterPixel.cginc"
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _Shape;

            v2f vert(appdata input)
            {
                v2f output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float2 centeredUv = input.uv - 0.5;
                float angle = atan2(centeredUv.y, centeredUv.x);
                float rays = pow(abs(cos(angle * 4.0)), 6.0);
                float burstDistance = length(centeredUv) - (0.22 + rays * 0.26);
                float signedDistance = burstDistance;
                float2 waterUv = WaterPixelSample(input.uv, input.position.xy) - 0.5;
                if (_Shape >= 0.5)
                {
                    float chip = abs(waterUv.x) * 0.9 + abs(waterUv.y) * 0.8;
                    float highlight = step(0.0, waterUv.y + 0.035);
                    float3 water = input.color.rgb * lerp(float3(0.53, 0.77, 0.82), 1.0, highlight);
                    return fixed4(water, step(chip, 0.38) * input.color.a);
                }

                // The final hit is emitted in white. Keep the normal golden contact
                // burst intact, but give the finishing flash a finer, irregular silhouette.
                if (input.color.g > 0.97 && input.color.b > 0.97)
                {
                    float a = angle;
                    float ray1 = pow(saturate(cos(a - 0.18)), 90.0) * 0.27;
                    float ray2 = pow(saturate(cos(a - 1.48)), 120.0) * 0.31;
                    float ray3 = pow(saturate(cos(a - 2.35)), 85.0) * 0.25;
                    float ray4 = pow(saturate(cos(a + 2.68)), 105.0) * 0.23;
                    float ray5 = pow(saturate(cos(a + 1.42)), 110.0) * 0.30;
                    float ray6 = pow(saturate(cos(a + 0.65)), 95.0) * 0.27;
                    float radius = length(centeredUv);
                    float core = 0.105 + 0.018 * cos(a * 5.0 + 0.4);
                    float distanceToFlash = radius - (core + max(max(max(ray1, ray2), max(ray3, ray4)), max(ray5, ray6)));
                    float antialias = max(fwidth(distanceToFlash), 0.002);
                    float bright = 1.0 - smoothstep(-antialias, antialias, distanceToFlash);
                    float halo = (1.0 - smoothstep(0.0, 0.045, distanceToFlash)) * 0.23;
                    return fixed4(input.color.rgb, saturate(max(bright, halo)) * input.color.a);
                }

                float edge = max(fwidth(signedDistance), 0.002);
                float coverage = 1.0 - smoothstep(-edge, edge, signedDistance);
                float fill = 1.0 - smoothstep(-_OutlineWidth - edge, -_OutlineWidth + edge, signedDistance);
                fixed3 color = lerp(_OutlineColor.rgb, input.color.rgb, fill);
                return fixed4(color, coverage * input.color.a);
            }
            ENDCG
        }
    }
}
