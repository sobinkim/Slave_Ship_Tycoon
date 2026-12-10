Shader "SB/Commander/IroncladShield"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Visibility ("Visibility", Range(0,1)) = 1
        _HitFlash ("Hit Flash", Range(0,1)) = 0
        _Age ("Age", Float) = 0
        _Assemble ("Assembly", Range(0,1)) = 1
        _Break ("Break Apart", Range(0,1)) = 0
        _Gold ("Gold", Color) = (1,0.71,0.12,1)
        _Rim ("Rim Light", Color) = (1,0.95,0.58,1)
        _FillOpacity ("Face Opacity", Range(0,1)) = 0.16
        _PixelResolution ("Pixel Grid", Range(16,64)) = 32
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            float _Visibility, _HitFlash, _Age, _FillOpacity, _Assemble, _Break, _PixelResolution;
            fixed4 _Gold, _Rim;
            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            float band(float radius, float center, float width, float aa)
            {
                return 1 - smoothstep(width, width + aa, abs(radius - center));
            }
            float shieldDistance(float2 p)
            {
                const int cornerCount = 8;
                const float2 corners[cornerCount] = {
                    float2(-0.267, 0.334), float2(0, 0.365), float2(0.267, 0.334),
                    float2(0.308, 0.286), float2(0.268, -0.129), float2(0, -0.372),
                    float2(-0.268, -0.129), float2(-0.308, 0.286)
                };
                float distance = -1;
                [unroll]
                for (int edge = 0; edge < cornerCount; edge++)
                {
                    float2 a = corners[edge];
                    float2 b = corners[(edge + 1) % cornerCount];
                    float2 direction = b - a;
                    float2 normal = normalize(float2(-direction.y, direction.x));
                    distance = max(distance, dot(p - a, normal));
                }
                return distance;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (floor(i.uv * _PixelResolution) + 0.5) / _PixelResolution - 0.5;
                float r = length(p);
                float aa = 0.0001;
                float angle = atan2(p.y, p.x);
                float sectorIndex = min(7, floor((angle + UNITY_PI) / (UNITY_PI / 4)));
                float sector = -UNITY_PI + (sectorIndex + 0.5) * (UNITY_PI / 4);
                float2 radial = float2(cos(sector), sin(sector));
                float assembly = saturate(_Assemble * 1.55 - sectorIndex * 0.075);
                float arrival = 1 - pow(1 - assembly, 3);
                float separation = _Break;
                float2 tangent = float2(-radial.y, radial.x);
                float side = fmod(sectorIndex, 2) * 2 - 1;
                float scatter = 0.11 + fmod(sectorIndex, 3) * 0.025;
                float2 segmentPoint = p - radial * (0.105 * (1 - arrival) + separation * scatter);
                segmentPoint -= tangent * (side * separation * 0.075);
                segmentPoint.y += separation * separation * (0.07 + sectorIndex * 0.005);
                float localAngle = atan2(segmentPoint.y, segmentPoint.x) - sector;
                localAngle = atan2(sin(localAngle), cos(localAngle));
                float seam = 1 - smoothstep(0.365, 0.39, abs(localAngle));
                float assembled = smoothstep(0.82, 1, _Assemble) * (1 - smoothstep(0, 0.2, _Break));
                seam = lerp(seam, 1, assembled);
                float segmentVisible = smoothstep(0, 0.16, assembly) * seam;

                // A broad top, sloping sides and pointed base give the energy a shield silhouette.
                float edgeDistance = shieldDistance(segmentPoint);
                float outerLip = band(edgeDistance, 0.0075, 0.0225, aa) * segmentVisible;
                float rim = band(edgeDistance, 0.009, 0.013, aa) * segmentVisible;
                float bevel = band(edgeDistance, 0.018, 0.006, aa) * segmentVisible;
                float innerBevel = band(edgeDistance, -0.009, 0.004, aa) * segmentVisible;
                float faceDistance = shieldDistance(p);
                float face = 1 - smoothstep(-0.015, -0.015 + aa, faceDistance);
                face *= smoothstep(r, r + 0.025, _Assemble * 0.52);
                face *= 1 - smoothstep(0.06, 0.45, _Break);
                float faceHighlight = step(p.x, -0.03125) * face * 0.045;
                float glint = band(faceDistance, -0.05, 0.015, aa) * step(0.24, p.y) * step(p.x, -0.04) * face;
                float verticalMark = step(abs(p.x), 0.03125) * step(abs(p.y - 0.015625), 0.234375);
                float crossbar = step(abs(p.y - 0.125), 0.03125) * step(abs(p.x), 0.203125);
                float crest = max(verticalMark, crossbar) * face * smoothstep(0.42, 0.88, _Assemble);

                float highlight = pow(saturate(dot(normalize(p + 0.0001), normalize(float2(-0.5, 1)))), 4);
                float3 color = _Gold.rgb * 0.45;
                color = lerp(color, _Gold.rgb, saturate(rim + face));
                float edgeLight = floor(saturate(bevel * (0.5 + highlight * 0.5) + innerBevel * 0.5 + glint) * 3 + 0.5) / 3;
                color = lerp(color, _Rim.rgb, edgeLight);
                float3 crestGold = lerp(_Gold.rgb * 0.72, _Rim.rgb, step(p.x, 0) * 0.33);
                color = lerp(color, crestGold, crest);
                float alpha = max(outerLip * 0.92, face * _FillOpacity + faceHighlight);
                alpha = max(alpha, max(glint * 0.6, crest * 0.66));

                // A brief expanding pulse and flying square chips mark assembly and release.
                float onset = (1 - smoothstep(0.48, 1, _Assemble)) * smoothstep(0, 0.1, _Assemble);
                float wave = band(shieldDistance(p / lerp(0.2, 1.35, _Assemble)), 0, 0.01, aa) * onset;
                float breakFlash = sin(saturate(_Break / 0.24) * UNITY_PI);
                float lockFlash = pow(saturate(1 - abs(assembly - 0.72) / 0.2), 2) * (1 - step(0.99, _Assemble));
                color = lerp(color, _Rim.rgb, saturate(lockFlash * rim + breakFlash * outerLip + _HitFlash * 0.6));
                float chipTravel = _Break > 0 ? _Break : _Assemble;
                float chipRadius = _Break > 0 ? 0.34 + chipTravel * 0.2 : 0.12 + chipTravel * 0.34;
                float2 chipPoint = p - radial * chipRadius;
                chipPoint.y += separation * 0.055;
                float chipSize = lerp(0.012, 0.006, chipTravel);
                float chip = 1 - smoothstep(chipSize, chipSize + aa, max(abs(chipPoint.x), abs(chipPoint.y)));
                chip *= max(onset, smoothstep(0, 0.12, _Break)) * seam;
                float ripple = band(faceDistance, lerp(-0.27, -0.04, 1 - _HitFlash), 0.01, aa) * _HitFlash * face;
                float spark = max(wave, max(chip, ripple));
                color = lerp(color, _Rim.rgb, saturate(spark));
                alpha = max(alpha, spark * 0.9);
                return fixed4(color * i.color.rgb, saturate(alpha * _Visibility * i.color.a));
            }
            ENDCG
        }
    }
}
