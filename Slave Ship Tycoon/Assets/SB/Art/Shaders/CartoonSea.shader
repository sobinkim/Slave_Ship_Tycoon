Shader "Fleet/Cartoon Sea"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Alpha", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FarColor ("Horizon Color", Color) = (0.28,0.61,0.65,1)
        _NearColor ("Foreground Color", Color) = (0.065,0.32,0.41,1)
        _HorizonY ("Horizon World Y", Float) = 3.16
        _DepthHeight ("Depth Height (World Units)", Float) = 5.56
        _BandStrength ("Broad Current Strength", Range(0,0.15)) = 0.025
        _RippleColor ("Ripple Color", Color) = (0.57,0.85,0.85,1)
        _RippleOpacity ("Ripple Opacity", Range(0,1)) = 0.32
        _RippleDensity ("Ripple Density", Range(0,1)) = 0.42
        _RippleScale ("Ripple Spacing", Range(0.3,3)) = 1
        _RippleLength ("Ripple Length", Range(0.1,0.34)) = 0.3
        _RippleThickness ("Ripple Thickness", Range(0.01,0.1)) = 0.035
        _RippleSpeed ("Ripple Drift Speed", Range(0,1)) = 0.34
        _SwaySpeed ("Wave Sway Speed", Range(0,3)) = 1.4
        _SwayAmount ("Wave Sway Amount", Range(0,0.3)) = 0.12
        _CurrentSpeed ("Broad Current Speed", Range(0,2)) = 0.45
        [PerRendererData] _TravelOffset ("Sailing Distance", Float) = 0
        _SwellScale ("Large Wave Size", Range(0.5,2)) = 1
        _SwellStrength ("Large Wave Shading", Range(0,1)) = 0.5
        _WaveLifetime ("Wave Lifetime (Seconds)", Range(3,14)) = 7
        _FoamColor ("Crest Foam Color", Color) = (0.68,0.9,0.88,1)
        _FoamOpacity ("Crest Foam Opacity", Range(0,1)) = 0.48
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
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
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 worldXY : TEXCOORD1;
                fixed4 color : COLOR;
            };
            sampler2D _MainTex;
            fixed4 _Color, _FarColor, _NearColor, _RippleColor, _FoamColor;
            float _HorizonY, _DepthHeight, _BandStrength;
            float _RippleOpacity, _RippleDensity, _RippleScale, _RippleLength, _RippleThickness, _RippleSpeed;
            float _SwaySpeed, _SwayAmount, _CurrentSpeed;
            float _TravelOffset;
            // Freeze progress, thaw opacity, allied fleet front X, signed travel width.
            float4 _CommanderFrostSea;
            float _CommanderSeaIceStrength;
            float _CommanderFocusSeaDesaturation;
            // Elapsed seconds, ice glow strength, water desaturation during wave launch.
            float4 _CommanderSeaIceGlow;
            float4 _CommanderFrostWaveSnapshot;
            float _SwellScale, _SwellStrength, _WaveLifetime, _FoamOpacity;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldXY = mul(unity_ObjectToWorld, v.vertex).xy;
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float2 Hash2(float2 cell)
            {
                float3 p = frac(float3(cell.x, cell.y, cell.x) * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.xx + p.yz) * p.zy);
            }

            // x: lit wave body, y: crest, z: broken foam, w: shadow below the crest.
            float4 Wavelet(float2 p, float2 cell, float time, float lengthScale, bool frozen)
            {
                float2 seed = Hash2(cell);
                float variation = frac(seed.x * 17.43 + seed.y * 4.27);
                float lifetime = max(_WaveLifetime, 0.01) * lerp(0.75, 1.3, variation);
                float phase = frac(time / lifetime + seed.x);
                float life = smoothstep(0.0, 0.22, phase) * (1.0 - smoothstep(0.62, 1.0, phase));
                float growth = lerp(0.6, 1.0, smoothstep(0.0, 0.5, phase));
                float2 local = p - cell - 0.5 - (seed - 0.5) * float2(0.74, 0.26);
                float halfLength = _RippleLength * lengthScale * lerp(0.8, 1.2, variation) * growth;
                float x = local.x / max(halfLength, 0.01);
                float cap = saturate(1.0 - x * x);
                float taper = sqrt(cap);
                float bend = 0.06 + 0.025 * sin(time * _SwaySpeed * 0.6 + seed.y * 6.283);
                float crestY = bend * sin(x * 2.1 + seed.y * 2.4)
                    + (variation - 0.5) * 0.12 * x + 0.025 * x * cap;
                float stripe = local.y - crestY;
                float thickness = _RippleThickness * lerp(0.8, 1.35, variation) * taper * growth;
                float occupancy = Hash2(cell + float2(19.37, 5.73)).x;
                float envelope = step(0.04, cap) * life * step(occupancy, _RippleDensity);
                if (frozen)
                {
                    // The crests are pressed into the sheet as shallow relief.
                    float lip = step(abs(stripe - thickness * 0.4), thickness * 0.67);
                    float face = step(-0.105 * taper, stripe) * step(stripe, thickness);
                    float crestTip = lip * smoothstep(0.65, 1.0, sin(x * 12.5 + seed.y * 8.0));
                    float baseShadow = step(abs(stripe + 0.095 * taper), 0.029 * taper);
                    return float4(face, lip, crestTip, baseShadow) * envelope;
                }
                float crest = step(abs(stripe), thickness);
                float body = step(abs(stripe + 0.043), 0.071 * taper);
                float shadow = step(abs(stripe + 0.086), 0.028 * taper);
                float foamLife = smoothstep(0.16, 0.4, phase) * (1.0 - smoothstep(0.48, 0.82, phase));
                float breaks = sin(x * 8.0 + seed.y * 12.0 + phase * 3.0);
                crest *= lerp(0.36, 1.0, step(-0.15, breaks));
                float foam = crest * step(0.42, breaks) * foamLife * step(variation, 0.35);
                return float4(body, crest, foam, shadow) * envelope;
            }

            float4 WaveLayer(float2 p, float time, float lengthScale, bool frozen)
            {
                float2 cell = floor(p);
                float4 waves = 0;
                // Horizontal neighbors let long crests cross cells; vertical extents stay within their row.
                [unroll]
                for (int x = -1; x <= 1; x++)
                    waves = max(waves, Wavelet(p, cell + float2(x, 0), time, lengthScale, frozen));
                return waves;
            }

            void SampleWaterWaves(float2 surface, float perspective, float motionFade,
                float travelOffset, float cameraX, float time, bool frozen, out float4 largeWaves, out float4 smallWaves)
            {
                // The moving sea and its frozen pose use the same wave field.
                float2 world = surface;
                world.x = (surface.x - cameraX) / perspective + cameraX + travelOffset;
                world.y += sin(world.x * 1.3 - time * _SwaySpeed) * _SwayAmount * 0.34 * motionFade;
                world.x += sin(world.y * 1.7 - time * _SwaySpeed * 0.73) * _SwayAmount * 0.2 * motionFade;
                float2 largeP = float2(world.x + world.y * 0.28, world.y)
                    / (float2(1.9, 0.85) * max(_SwellScale, 0.01));
                largeP.x += time * (_RippleSpeed * 0.35 + _CurrentSpeed * 0.16);
                largeWaves = WaveLayer(largeP, time, 1.6, frozen);
                float2 smallP = float2(world.x + world.y * 0.18, world.y)
                    / (float2(0.95, 0.46) * max(_RippleScale, 0.01));
                smallP += float2(time * _RippleSpeed * 0.8 + 17.3, -time * _RippleSpeed * 0.06 + 23.7);
                smallWaves = WaveLayer(smallP, time * 1.13 + 3.7, 1.0, frozen);
            }

            float IceSheetGrain(float2 position)
            {
                float2 cell = floor(position);
                float2 local = frac(position);
                float bottomLeft = Hash2(cell).x;
                float bottomRight = Hash2(cell + float2(1, 0)).x;
                float topLeft = Hash2(cell + float2(0, 1)).x;
                float topRight = Hash2(cell + 1.0).x;
                float diagonal = max(0.0, local.x + local.y - 1.0);
                return bottomLeft + local.x * (bottomRight - bottomLeft) + local.y * (topLeft - bottomLeft)
                    + diagonal * (topRight - topLeft - bottomRight + bottomLeft);
            }

            float3 IceSheet(float3 water, float2 surface, float depth)
            {
                float2 grainSpace = float2(surface.x + surface.y * 0.4, surface.y * 2.2);
                float broad = IceSheetGrain(grainSpace * 0.72 + float2(4.2, 11.3));
                float detail = IceSheetGrain(grainSpace * 1.91 + float2(24.8, 5.1));
                float grain = broad * 0.62 + detail * 0.38;
                float frost = WaterPixelTone(smoothstep(0.25, 0.79, grain), 5.0);
                float fault = abs(grain - 0.53);
                float broken = smoothstep(0.40, 0.64, IceSheetGrain(grainSpace * 0.94 + 16.0));
                float fracture = (1.0 - smoothstep(0.003, 0.017, fault)) * broken;
                float chippedEdge = (1.0 - smoothstep(0.013, 0.048, abs(grain - 0.549))) * broken;

                // Opaque frost clouds sit inside an otherwise translucent blue sheet.
                float3 ice = water * float3(0.49, 0.52, 0.61);
                ice += lerp(float3(0.33, 0.43, 0.46), float3(0.12, 0.24, 0.31), depth);
                ice += frost * float3(0.105, 0.125, 0.131);
                ice -= fracture * float3(0.066, 0.087, 0.10);
                return ice + chippedEdge * float3(0.062, 0.093, 0.106);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 surface = WaterPixelSample(i.worldXY, i.vertex.xy);
                float waveDepth = saturate((_HorizonY - surface.y) / max(_DepthHeight, 0.01));
                float depth = saturate((_HorizonY - i.worldXY.y) / max(_DepthHeight, 0.01));
                float motionFade = smoothstep(0.0, 0.18, depth);
                float3 water = lerp(_FarColor.rgb, _NearColor.rgb, smoothstep(0.0, 1.0, depth));
                float3 baseWater = water;
                float iceCover = 0.0;
                float frozenWaveTime = 0.0;
                float3 iceLight = 0.0;
                float glowTime = _CommanderSeaIceGlow.x;
                if (_CommanderFrostSea.x > 0.0 && _CommanderFrostSea.y > 0.0)
                {
                    float progress = _CommanderFrostSea.x;
                    float thaw = _CommanderFrostSea.y;
                    // Share the sea's pixel grid for both ice edges, while fading over time continuously.
                    float distanceFromFleet = (surface.x - _CommanderFrostSea.z) * sign(_CommanderFrostSea.w);
                    float coast = sin(surface.y * 4.6) * 0.105 + sin(surface.y * 10.7 + 0.8) * 0.043;
                    float grit = IceSheetGrain(float2(7.35, surface.y * 13.0));
                    coast += (grit - 0.5) * 0.075;
                    float forward = distanceFromFleet - coast;
                    float travel = max(0.0, forward) / max(abs(_CommanderFrostSea.w), 0.01);
                    float forwardMask = smoothstep(-0.065, 0.09 + grit * 0.065, forward);
                    float bend = sin(surface.y * 4.2 - glowTime * 2.1) * 0.018
                        + sin(surface.y * 9.0 + glowTime * 2.7) * 0.008;
                    float front = progress * 1.20 - 0.025 - travel - bend - waveDepth * 0.045;
                    iceCover = WaterPixelTone(smoothstep(-0.035, 0.055, front) * forwardMask, 7.0) * thaw;
                    // The stationary sample looks up the time the front reached this part of the sea.
                    float arrival = saturate((travel + 0.025 + waveDepth * 0.045) / 1.20);
                    frozenWaveTime = _CommanderFrostWaveSnapshot.x + arrival * _CommanderFrostWaveSnapshot.y;
                    float edge = abs(front);
                    float core = WaterPixelTone(1.0 - smoothstep(0.003, 0.023, edge), 4.0);
                    float halo = WaterPixelTone(1.0 - smoothstep(0.009, 0.075, edge), 6.0);
                    float wake = smoothstep(0.018, 0.048, front) * (1.0 - smoothstep(0.055, 0.13, front));
                    float waveStrength = smoothstep(0.01, 0.10, progress) *
                        (1.0 - smoothstep(0.88, 1.0, progress)) * thaw * forwardMask;
                    iceLight = waveStrength * (core * float3(0.13, 0.52, 0.67)
                        + halo * float3(0.024, 0.16, 0.29) + wake * float3(0.013, 0.08, 0.12));
                }
                float perspective = lerp(0.55, 1.0, waveDepth);
                float visibility = lerp(0.18, 1.0, motionFade);
                if (iceCover < 0.999)
                {
                    float4 largeWaves, smallWaves;
                    SampleWaterWaves(surface, perspective, motionFade, _TravelOffset, _WorldSpaceCameraPos.x,
                        _Time.y, false, largeWaves, smallWaves);
                    float body = max(largeWaves.x, smallWaves.x * 0.4) * _SwellStrength * visibility;
                    float shadow = max(largeWaves.w, smallWaves.w * 0.35) * _SwellStrength * visibility;
                    water *= 1.0 - shadow * 0.09;
                    float currentLight = largeWaves.x * visibility * _BandStrength;
                    water = lerp(water, _RippleColor.rgb, body * 0.12 + currentLight);
                    float crest = max(largeWaves.y * 0.65, smallWaves.y) * visibility;
                    water = lerp(water, _RippleColor.rgb, crest * _RippleOpacity);
                    float foam = max(largeWaves.z * 0.65, smallWaves.z) * visibility;
                    water = lerp(water, _FoamColor.rgb, foam * _FoamOpacity);
                }

                float desaturation = saturate(max(_CommanderFocusSeaDesaturation, _CommanderSeaIceGlow.z));
                float luminance = dot(water, float3(0.2126, 0.7152, 0.0722));
                water = lerp(water, luminance * float3(0.91, 1.01, 1.09), desaturation);

                if (iceCover > 0.0)
                {
                    float4 largeIce, smallIce;
                    SampleWaterWaves(surface, perspective, motionFade, _CommanderFrostWaveSnapshot.z,
                        _CommanderFrostWaveSnapshot.w, frozenWaveTime, true, largeIce, smallIce);
                    float iceVisibility = lerp(0.29, 1.0, motionFade);
                    float face = max(largeIce.x, smallIce.x * 0.48) * iceVisibility;
                    float lip = max(largeIce.y, smallIce.y * 0.53) * iceVisibility;
                    float tips = max(largeIce.z, smallIce.z * 0.36) * iceVisibility;
                    float shadow = max(largeIce.w, smallIce.w * 0.44) * iceVisibility;
                    float3 ice = lerp(baseWater, IceSheet(baseWater, surface, depth), _CommanderSeaIceStrength);
                    ice *= 1.0 - shadow * 0.10;
                    ice += face * float3(0.015, 0.036, 0.048) + lip * float3(0.034, 0.062, 0.072);
                    water = lerp(water, ice, iceCover);
                    iceLight += iceCover * tips * float3(0.023, 0.053, 0.064);
                }

                float alpha = tex2D(_MainTex, i.uv).a * i.color.a;
                float3 color = water * i.color.rgb + iceLight * _CommanderSeaIceGlow.y * lerp(i.color.rgb, 1.0, 0.35);
                return fixed4(color, alpha);
            }
            ENDCG
        }
    }
}
