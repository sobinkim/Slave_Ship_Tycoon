Shader "Fleet/Sea Creature Surface Body"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _UndertowSurface ("Undertow Offset And Waterline", Vector) = (0,0,0,0)
        [PerRendererData] _UndertowCurse ("Undertow Curse And Body Bounds", Vector) = (0,0,0,0)
        [PerRendererData] _LanternReflection ("Lantern Reflection", Vector) = (0,0,0,0)
        [HideInInspector] _PufferFoldedTex ("Folded Puffer Texture", 2D) = "white" {}
        [HideInInspector] _PufferHasFolded ("Has Folded Puffer Texture", Float) = 0
        [HideInInspector] _PufferWarning ("Puffer Warning Pulse", Range(0,1)) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _FruitCarrierGlow ("Fruit Carrier Glow", Float) = 0
        [PerRendererData] _PetrifyStone ("Petrification State", Vector) = (0,0,0,0)
        [PerRendererData] _PetrifyBounds ("Petrification Bounds", Vector) = (0,0,1,0)
        [PerRendererData] _CommanderFrostBody ("Commander Frost State", Vector) = (0,0,0,0)
        [PerRendererData] _CommanderFrostThaw ("Commander Remaining Ice", Vector) = (0,0,0,0)
        [PerRendererData] _CreatureInfection ("Creature Infection", Range(0,1)) = 0
        [PerRendererData] _InfectionSpread ("Infection Origin, Radius And Progress", Vector) = (0,0,1,0)
        [PerRendererData] _InfectionPulse ("Infection Damage Pulse", Range(0,1)) = 0
        [HideInInspector] _Emergence ("Surface Entry Progress", Range(0,1)) = 1
        _SwimPhase ("Stroke Phase", Float) = 0
        _SwimStrength ("Tail Bend", Range(0,0.05)) = 0.003
        _TailStart ("Tail Start In Sprite UV", Range(0,1)) = 0.38
        _TailBendMultiplier ("Tail Bend Multiplier", Range(0,2)) = 1
        [HideInInspector] _FinMotion ("Creature, Strength, Charge or Load, Attack Motion", Vector) = (0,0,0,0)
        _SinkProgress ("Sink Progress", Range(0,1)) = 0
        _SinkDistance ("Sink Distance", Float) = 0.4
        _Waterline ("World Water Height", Float) = -0.2
        _WaterTint ("Water Contact Tint", Color) = (0.15,0.56,0.6,0.65)
        _ContactDepth ("Contact Tint Depth", Float) = 0.07
        [HDR] _HitEmissionColor ("Hit Emission Color", Color) = (1,1,1,1)
        _HitEmissionIntensity ("Hit Emission Intensity", Range(0,8)) = 1.8
        _HitEmissionFlash ("Hit Emission Flash", Range(0,1)) = 0
        [HDR] _ChargeEmissionColor ("Charge Emission Color", Color) = (1,1,1,1)
        _ChargeEmissionIntensity ("Charge Emission Intensity", Range(0,2)) = 0.4
        _ChargeEmissionFlash ("Charge Emission Flash", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "WaterPixel.cginc"
            #include "Petrification.cginc"
            #include "CommanderFrost.cginc"
            #include "UndertowSurface.cginc"
            #include "FruitCarrierGlow.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; float2 world:TEXCOORD1; };
            sampler2D _MainTex, _PufferFoldedTex;
            float4 _LanternReflection;
            float _PufferHasFolded, _PufferWarning;
            float _Emergence;
            fixed4 _Color, _WaterTint;
            float4 _HitEmissionColor;
            float4 _ChargeEmissionColor;
            float _SwimPhase, _SwimStrength, _TailStart, _TailBendMultiplier;
            float4 _FinMotion;
            float _SinkProgress, _SinkDistance, _Waterline, _ContactDepth;
            float _CommanderFocusDry;
            float _CreatureInfection;
            float4 _InfectionSpread;
            float _InfectionPulse;
            float _HitEmissionIntensity, _HitEmissionFlash;
            float _ChargeEmissionIntensity, _ChargeEmissionFlash;

            v2f vert(appdata v)
            {
                v2f o;
                v.vertex.y -= _SinkProgress * _SinkDistance;
                o.world = mul(unity_ObjectToWorld,v.vertex).xy;
                o.vertex = UndertowClipPosition(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            float4 frag(v2f i):SV_Target
            {
                ClipUndertowSurface(i.world);
                float tail = smoothstep(_TailStart,0.95,i.uv.x);
                float2 uv = i.uv;
                float finSwing = _FinMotion.x == 6 ? 0.40 : 1.0;
                uv.y -= sin(_SwimPhase - i.uv.x * 8) * tail * _SwimStrength * _TailBendMultiplier * finSwing;
                if (_FinMotion.x == 10)
                {
                    float tips = 1 - smoothstep(0.12, 0.53, uv.y);
                    uv.x += sin(_SwimPhase - uv.y * 9 + uv.x * 5) * tips * 0.017;
                }
                else if (_FinMotion.x == 7)
                {
                    // Start the stroke in the belly and pass it through the tail while the head and cargo hold steady.
                    float belly = smoothstep(0.35,0.66,i.uv.x) * (1 - smoothstep(0.39,0.65,i.uv.y));
                    float tailTip = smoothstep(0.55,0.88,i.uv.x);
                    float flex = lerp(tailTip,1.0,belly * 0.70);
                    float sweep = sin(_FinMotion.z - (i.uv.x - 0.60) * 6.4);
                    uv.y -= sweep * flex * _FinMotion.y;
                    uv.x += sweep * sweep * tailTip * _FinMotion.y * 0.23;
                }
                else if (_FinMotion.y > 0)
                {
                    float tailTip = smoothstep(0.62,0.90,i.uv.x);
                    uv.y -= sin(_SwimPhase - i.uv.x * 7.0 - 0.7) * tailTip * _FinMotion.y * 0.042 * finSwing;
                    uv.x += sin(_SwimPhase - 2.2) * tailTip * _FinMotion.y * 0.013 * finSwing;
                    float dorsal = smoothstep(0.55,0.91,i.uv.y)
                        * smoothstep(0.39,0.52,i.uv.x) * (1 - smoothstep(0.64,0.74,i.uv.x));
                    float dorsalSwing = _FinMotion.x == 6 ? 0.004 : 0.023;
                    uv.x += sin(_SwimPhase * 0.72 - 1.6) * dorsal * _FinMotion.y * dorsalSwing;
                    float belly = 1 - smoothstep(0.18,0.37,i.uv.y);
                    float fin = (1 - smoothstep(0.08,0.22,abs(i.uv.x - 0.49))) * belly;
                    if (_FinMotion.x == 6)
                        fin = 1 - smoothstep(0.55, 1.0, length((i.uv - float2(0.43, 0.54)) / float2(0.11, 0.075)));
                    uv.x += sin(_SwimPhase - 1.35) * fin * _FinMotion.y * 0.029 * finSwing;
                    if (_FinMotion.x == 5 || _FinMotion.x == 9)
                    {
                        float coil = _FinMotion.z > 0
                            ? 1 - smoothstep(0,0.5,_FinMotion.w) : max(0,-_FinMotion.w);
                        // Keep the lance rigid and bend the silhouette from behind its brace.
                        float arch = smoothstep(0.56,0.68,i.uv.x) * (1 - smoothstep(0.70,0.94,i.uv.x));
                        uv.y += coil * (tailTip * 0.05 - arch * 0.12);
                        if (_FinMotion.z > 0)
                        {
                            float straighten = 1 - coil;
                            float kick = sin(_FinMotion.w * UNITY_PI);
                            uv.x -= (dorsal * 0.043 + fin * 0.028) * straighten;
                            uv.y += (dorsal * 0.036 - fin * 0.021) * straighten;
                            uv.y -= tailTip * kick * 0.093;
                        }
                    }
                    if (_FinMotion.x == 4)
                    {
                        float sail = smoothstep(0.47,0.86,i.uv.y)
                            * smoothstep(0.27,0.40,i.uv.x) * (1 - smoothstep(0.67,0.78,i.uv.x));
                        uv.x -= sail * (sin(_SwimPhase * 0.75 - i.uv.y * 4) * 0.022
                            + _FinMotion.z * 0.040) * _FinMotion.y;
                    }
                    if (_FinMotion.x == 2)
                    {
                        float muzzle = 1 - smoothstep(0.18,0.34,i.uv.x);
                        uv.y += (uv.y - 0.48) * muzzle * _FinMotion.w * 0.20;
                        float gills = (1 - smoothstep(0.06,0.12,abs(i.uv.x - 0.46)))
                            * (1 - smoothstep(0.10,0.24,abs(i.uv.y - 0.54)));
                        float inhale = (1 + sin(PetrificationMotionTime() * 5.1 + _SwimPhase * 0.1)) * 0.5;
                        uv.x -= gills * (inhale * 0.009 + _FinMotion.z * 0.017);
                        uv.y -= (uv.y - 0.48) * muzzle * _FinMotion.z * 0.13;
                    }
                    if (_FinMotion.x == 8)
                    {
                        float2 rotor = (uv - float2(0.23, 0.34)) / float2(0.14, 0.18);
                        float mask = 1 - smoothstep(0.65, 1, length(rotor));
                        float power = max(_FinMotion.z, _FinMotion.w);
                        float angle = sin(PetrificationMotionTime() * lerp(5, 35, power)) * 0.32 * mask * power;
                        float s = sin(angle), c = cos(angle);
                        uv += (float2(c * rotor.x - s * rotor.y, s * rotor.x + c * rotor.y) - rotor)
                            * float2(0.14, 0.18);
                    }
                }
                bool puffer = _FinMotion.x == 6;
                float pressure = saturate(_FinMotion.w);
                float2 foldedUV = uv;
                float foldedMix = 0;
                if (puffer)
                {
                    // Stretch both cloth drawings toward a shared contour anchored at the seam.
                    float seamHeight = lerp(0.475, 0.505, smoothstep(0.12, 0.78, uv.x));
                    float belowSeam = min(0, uv.y - seamHeight);
                    float bellyWidth = smoothstep(0.075, 0.12, uv.x) * (1 - smoothstep(0.77, 0.83, uv.x));
                    float foldX = saturate((uv.x - 0.10) / 0.68);
                    float roundX = (uv.x - 0.46) / 0.39;
                    float foldDepth = max(0.015, 0.145 * (1 - abs(foldX * 2 - 1)));
                    float roundDepth = max(0.08, 0.44 * sqrt(saturate(1 - roundX * roundX)));
                    float volume = smoothstep(0, 1, pressure);
                    float depth = lerp(foldDepth, roundDepth, volume) + _FinMotion.z * 0.012;
                    uv.y += belowSeam * (roundDepth / depth - 1) * bellyWidth;
                    foldedUV.y += belowSeam * (foldDepth / depth - 1) * bellyWidth;
                    // Keep the face, back and tail on one drawing while the cloth opens.
                    foldedMix = bellyWidth * (1 - smoothstep(seamHeight - 0.025, seamHeight + 0.012, i.uv.y))
                        * (1 - smoothstep(0.07, 0.48, pressure)) * _PufferHasFolded;
                }
                fixed4 spriteColor = tex2D(_MainTex,uv);
                if (foldedMix > 0)
                {
                    float4 folded = tex2D(_PufferFoldedTex, foldedUV);
                    float3 premultiplied = lerp(spriteColor.rgb * spriteColor.a, folded.rgb * folded.a, foldedMix);
                    spriteColor.a = lerp(spriteColor.a, folded.a, foldedMix);
                    spriteColor.rgb = premultiplied / max(0.001, spriteColor.a);
                    // Suppress faint duplicate outlines while leaving both end poses untouched.
                    float transition = 4 * foldedMix * (1 - foldedMix);
                    spriteColor.a = lerp(spriteColor.a, smoothstep(0.32, 0.68, spriteColor.a), transition);
                }
                float pufferBelly = 0;
                float sailSkull = 0;
                if (puffer)
                {
                    float upperBelly = smoothstep(0.28, 0.47, uv.y) * (1 - smoothstep(0.55, 0.59, uv.y));
                    float canvas = smoothstep(0.45, 0.72, spriteColor.g) * smoothstep(0.38, 0.60, spriteColor.b);
                    float3 paint = spriteColor.rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        paint = LinearToGammaSpace(paint);
                    #endif
                    float skin = smoothstep(0.02, 0.075, paint.b - paint.g)
                        * smoothstep(0.17, 0.37, paint.r);
                    // Match the cannonfish midtone while keeping the puffer's painted shading.
                    paint *= lerp(1.0, float3(0.94, 1.04, 1.10), skin);
                    // Match the fins to the body while retaining their painted shading.
                    float dorsalEdge = 0.75 - max(0, uv.x - 0.42) * 0.32;
                    float dorsalRegion = smoothstep(dorsalEdge, dorsalEdge + 0.012, uv.y);
                    float sideRegion = 1 - smoothstep(0.85, 1.08, length((uv - float2(0.44, 0.55)) / float2(0.14, 0.13)));
                    float tailRegion = smoothstep(0.75, 0.79, uv.x);
                    float finPaint = max(dorsalRegion, max(sideRegion, tailRegion))
                        * smoothstep(0.035, 0.10, paint.g - paint.r);
                    float finLight = saturate((paint.g - 0.20) / 0.37);
                    paint = lerp(paint, lerp(float3(0.30, 0.15, 0.25), float3(0.59, 0.32, 0.47), finLight), finPaint);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        paint = GammaToLinearSpace(paint);
                    #endif
                    spriteColor.rgb = paint;
                    pufferBelly = smoothstep(0.23, 0.46, spriteColor.r)
                        * (1 - smoothstep(0.46, 0.53, uv.y));
                    spriteColor.rgb *= lerp(1.0, 0.80, upperBelly * canvas);
                    float2 skull = (uv - float2(0.46, 0.26)) / float2(0.10, 0.10);
                    float crown = 1 - smoothstep(0.89, 1.05, length((skull - float2(0, 0.18)) / float2(0.90, 0.66)));
                    float jaw = (1 - smoothstep(0.32, 0.46, abs(skull.x)))
                        * smoothstep(-0.65, -0.51, skull.y) * (1 - smoothstep(-0.02, 0.13, skull.y));
                    float eyeSocket = 1 - smoothstep(0.18, 0.25, length(float2(abs(skull.x) - 0.33, skull.y - 0.08)));
                    float noseSocket = 1 - smoothstep(0.10, 0.17, abs(skull.x) + abs(skull.y + 0.23));
                    sailSkull = max(crown, jaw) * (1 - max(eyeSocket, noseSocket)) * canvas * smoothstep(0.28, 0.73, pressure);
                    float cheek = 1 - smoothstep(0.12, 1.0, length((i.uv - float2(0.29, 0.66)) * float2(6, 10)));
                    float flush = saturate(_FinMotion.w + _FinMotion.z * 0.45);
                    spriteColor.rgb = lerp(spriteColor.rgb, spriteColor.rgb * float3(1.15, 0.81, 0.90), cheek * flush);
                }
                float4 color = spriteColor * i.color;
                clip(color.a - 0.08);
                float2 waterWorld = WaterPixelSample(i.world, i.vertex.xy);
                float surface = _Waterline + sin(waterWorld.x * 17 + _Time.y * 3) * 0.006;
                float depth = waterWorld.y - surface;
                bool showWater = _CommanderFocusDry < 0.5 && _FinMotion.x != 11;
                bool visibleUnderwater = puffer || _FinMotion.x == 10;
                if (showWater && !visibleUnderwater) clip(depth + 0.015);
                float contact = 1.0 - WaterPixelTone(smoothstep(0, max(0.001, _ContactDepth), depth), 3.0);
                float submerged = 1.0 - WaterPixelTone(smoothstep(-0.19, 0.009, depth), 4.0);
                float tintAmount = visibleUnderwater ? contact * 0.20 + submerged * 0.62 : contact * _WaterTint.a;
                float3 tintColor = visibleUnderwater ? _WaterTint.rgb * lerp(1.0, 0.70, submerged) : _WaterTint.rgb;
                if (showWater) color.rgb = lerp(color.rgb, tintColor, tintAmount);
                if (puffer)
                {
                    color.rgb *= 1 - sailSkull * 0.22;
                    float surfaceEdge = step(abs(depth), 0.014);
                    if (showWater) color.rgb = lerp(color.rgb, float3(0.48, 0.78, 0.77), surfaceEdge * 0.38);
                    // Flash the whole sail after water tinting; white hit emission takes priority.
                    float warning = sqrt(saturate(_PufferWarning)) * pufferBelly * (1 - step(0.015, _HitEmissionFlash));
                    color.rgb = lerp(color.rgb, float3(1.5, 0.32, 0.018), warning);
                }
                if (_CreatureInfection > 0.001)
                {
                    float2 fromOrigin = i.world - _InfectionSpread.xy;
                    float2 pixel = (floor(fromOrigin / .018) + .5) * .018;
                    float distanceFromOrigin = length(pixel);
                    float ageStep = floor(_Time.y * 11.0) / 11.0;
                    float2 field = pixel * float2(8.0, 10.0);
                    field.x += frac(floor(field.y) * .5);
                    float2 clusterId = floor(field);
                    float variation = frac(sin(dot(clusterId, float2(27.7, 81.9))) * 15617.4);
                    float2 nucleus = frac(field) - float2(.42 + variation * .13, .43 + variation * .10);
                    float pulse = _InfectionPulse * _InfectionPulse;
                    float swell = sin(ageStep * 4.2 + variation * 6.28) * .035 + pulse * .075;
                    float clusterRadius = .24 + variation * .15 + swell;
                    float clusterDistance = length(nucleus * float2(.87, 1.0));
                    float front = lerp(.10, _InfectionSpread.z, _InfectionSpread.w)
                        - distanceFromOrigin + (variation - .5) * .11;
                    float spread = smoothstep(-.022, .044, front);
                    float luma = dot(color.rgb, float3(.25, .60, .15));
                    float ink = smoothstep(.032, .18, luma);
                    float mask = spread * ink * _CreatureInfection;
                    float outer = 1.0 - smoothstep(clusterRadius, clusterRadius + .055, clusterDistance);
                    float inside = 1.0 - smoothstep(clusterRadius - .095, clusterRadius - .05, clusterDistance);
                    float rim = outer - inside;
                    float gleam = 1.0 - smoothstep(.062, .122, length(nucleus + float2(.095, -.10)));
                    float3 sickTint = luma * float3(.56, 1.18, .53) + float3(.028, .044, .022);
                    float3 core = lerp(float3(.13, .34, .095), float3(.68, .89, .23), gleam * .58 + pulse * .39);
                    color.rgb = lerp(color.rgb, sickTint, mask * .56);
                    color.rgb = lerp(color.rgb, core, mask * inside * .79);
                    color.rgb += float3(.24, .43, .095) * rim * mask * (.72 + .53 * pulse);
                    color.rgb += float3(.24, .32, .12) * gleam * inside * mask;
                }
                color.rgb = ApplyPetrification(color.rgb, i.world);
                color.rgb = ApplyCommanderFrost(color.rgb, i.world);
                color.rgb = ApplyUndertowCurse(color.rgb, i.world);
                color.rgb = ApplyFruitCarrierGlow(color.rgb, _MainTex, uv, spriteColor.a);
                if (_LanternReflection.w > 0)
                {
                    float distanceToLight = length(waterWorld - _LanternReflection.xy);
                    float radius = _LanternReflection.z;
                    float falloff = 1.0 - smoothstep(radius * .20, radius * .94, distanceToLight);
                    float baseLuminance = dot(spriteColor.rgb, float3(.2126, .7152, .0722));
                    float litPaint = smoothstep(.025, .16, baseLuminance);
                    float waterMask = showWater ? lerp(.58, 1.0, smoothstep(-.08, .045, depth)) : 1.0;
                    float reflection = saturate(falloff * litPaint * waterMask * _LanternReflection.w);
                    float3 gold = lerp(float3(.80, .35, .05), float3(1.0, .79, .29), baseLuminance);
                    color.rgb = lerp(color.rgb, gold, reflection * .84);
                }
                // Charge anticipation lifts painted highlights without washing out the ink outline.
                float luminance = dot(spriteColor.rgb,float3(0.2126,0.7152,0.0722));
                float chargeMask = smoothstep(0.2,0.65,luminance);
                color.rgb += _ChargeEmissionColor.rgb * _ChargeEmissionIntensity
                    * saturate(_ChargeEmissionFlash) * chargeMask * (1.0 - _PetrifyStone.x);
                // Emit across the entire visible sprite, including its dark outline.
                // Sprite alpha and the clipped waterline still define the visible silhouette.
                color.rgb += _HitEmissionColor.rgb * _HitEmissionIntensity
                    * saturate(_HitEmissionFlash);
                if (showWater)
                {
                    color.a *= visibleUnderwater
                        ? lerp(0.70, 1.0, WaterPixelTone(smoothstep(-0.22, 0.012, depth), 4.0))
                        : WaterPixelTone(smoothstep(-0.015, 0.018, depth), 3.0);
                    color.a *= lerp(WaterPixelTone(smoothstep(-0.025, 0.012, depth), 3.0), 1.0, _Emergence);
                }
                return color;
            }
            ENDCG
        }
    }
}
