Shader "Fleet/Undertow Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _UndertowSurface ("Undertow Offset And Waterline", Vector) = (0,0,0,0)
        [PerRendererData] _UndertowPortalFlow ("Portal Time, Enabled And Canvas Size", Vector) = (0,0,1,1)
        [PerRendererData] _UndertowPortalMist ("Mist Travel, Aperture, Rim Opacity And Closing", Vector) = (1,1,1,0)
        [PerRendererData] _UndertowBreachMist ("Resurface Plume Travel", Range(0,1)) = 1
        [PerRendererData] _UndertowSpiritForm ("Spirit Formation", Range(0,1)) = 1
        [PerRendererData] _UndertowSpiritMotion ("Spirit Phase, Tug, Enabled And Variant", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UndertowSurface.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float2 world : TEXCOORD1; float2 local : TEXCOORD2; };
            sampler2D _MainTex;
            float4 _UndertowPortalFlow;
            float4 _UndertowPortalMist;
            float _UndertowBreachMist;
            float _UndertowSpiritForm;
            float4 _UndertowSpiritMotion;

            v2f vert(appdata input)
            {
                v2f output;
                output.vertex = UndertowClipPosition(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xy;
                output.uv = input.uv;
                output.local = input.vertex.xy;
                output.color = input.color;
                return output;
            }

            half PixelOpacity(half opacity)
            {
                return floor(saturate(opacity) * 4.0 + 0.5) * 0.25;
            }

            float PortalRadius(float2 position, float time)
            {
                float radius = length(position / float2(0.37, 0.064));
                radius += sin(position.x * 48.0 + time * 4.0) * 0.055;
                radius += sin(position.x * 27.0 - time * 2.9) * 0.045;
                return radius;
            }

            half PortalWisp(float2 position, float time, float baseX, float phase, float reach)
            {
                float height = saturate(position.y / reach);
                float curl = sin(position.y * 12.0 - time * 4.3 + phase);
                float center = baseX + curl * (0.021 + height * 0.122);
                float ripple = sin(position.y * 30.0 - time * 5.6 + phase);
                float width = lerp(0.079, 0.023, height) + 0.012 * ripple;
                float distance = abs(position.x - center);
                half shape = 1.0 - smoothstep(width * 0.30, width, distance);
                half envelope = smoothstep(-0.015, 0.10, position.y) * (1.0 - smoothstep(0.64, 1.0, height));
                return PixelOpacity(shape * envelope * (0.78 + 0.22 * ripple));
            }

            half PortalMote(float2 cell, float2 grid, float time, float baseX, float phase, float lift)
            {
                float rise = frac(time * 0.94 + phase);
                float drift = baseX + sin(rise * 5.1 + phase * 6.0) * rise * 0.13;
                float2 center = floor(float2(0.5 + drift, 0.20 + rise * 0.63 + lift) * grid);
                float distance = dot(abs(cell - center), float2(1.0, 1.0));
                half shape = 1.0 - step(1.0, distance);
                half envelope = smoothstep(0.08, 0.25, rise) * (1.0 - smoothstep(0.65, 0.94, rise));
                return shape * PixelOpacity(envelope);
            }

            half BreachPuff(float2 pixel, float progress, float side)
            {
                float t = saturate(progress - (side > 0.0 ? 0.10 : 0.0));
                float height = 0.05 + t * 0.80;
                float drift = side * (0.075 + 0.15 * t) + 0.053 * sin(t * 6.0);
                float2 spread = float2(lerp(0.068, 0.16, t), lerp(0.09, 0.22, t));
                float2 offset = (pixel - float2(drift, height)) / spread;
                half shape = 1.0 - smoothstep(0.22, 1.12, length(offset));
                half life = smoothstep(0.0, 0.14, t) * (1.0 - smoothstep(0.30, 0.88, progress));
                return PixelOpacity(shape) * life;
            }

            fixed4 DrawPortal(float2 local, fixed4 tint)
            {
                float2 uv = local / _UndertowPortalFlow.zw + 0.5;
                float2 origin = float2(0.5, 0.12);
                float2 grid = float2(46.0, 34.0);
                float2 cell = floor(uv * grid);
                float2 pixel = (cell + 0.5) / grid - origin;
                float time = _UndertowPortalFlow.x;

                float aperture = _UndertowPortalMist.y;
                float radius = PortalRadius(float2(pixel.x / aperture, pixel.y), time);
                half opening = PixelOpacity(1.0 - smoothstep(0.25, 1.04, radius));
                half rim = PixelOpacity(1.0 - smoothstep(0.035, 0.25, abs(radius - 0.83)));
                half shimmer = step(0.20, sin(pixel.x * 46.0 + time * 4.2));
                half glint = shimmer * rim * step(0.68, radius) * (1.0 - step(0.98, radius));

                // Keep the wash continuous so the pixel contour blends into the water.
                float2 surface = uv - origin;
                surface.x /= aperture;
                float waterRadius = PortalRadius(surface, time);
                half wash = 1.0 - smoothstep(0.72, 1.30, waterRadius);
                half surfaceAlpha = (opening * 0.35 + rim * 0.33 + glint * 0.09 + wash * 0.12) * _UndertowPortalMist.z;
                half3 surfaceColor = lerp(half3(0.055, 0.22, 0.23), half3(0.28, 0.74, 0.65), rim);
                surfaceColor = lerp(surfaceColor, half3(0.71, 1.0, 0.86), glint * 0.56);

                float travel = _UndertowPortalMist.x;
                float closing = _UndertowPortalMist.w;
                float lift = closing * 0.25;
                float2 mistPixel = float2(pixel.x, pixel.y - lift);
                float leadingEdge = lerp(-0.04, 0.94, travel);
                half arrival = 1.0 - smoothstep(leadingEdge - 0.15, leadingEdge + 0.025, mistPixel.y);
                half haze = arrival * smoothstep(0.0, 0.38, travel) * (1.0 - closing);
                haze *= 1.0 - smoothstep(0.68, 0.86, pixel.y);
                half mist = PortalWisp(mistPixel, time, -0.20, 1.2, 0.66)
                          + PortalWisp(mistPixel, time, -0.035, 3.6, 0.82)
                          + PortalWisp(mistPixel, time, 0.16, 5.1, 0.69);
                half motes = PortalMote(cell, grid, time, -0.30, 0.32, lift)
                           + PortalMote(cell, grid, time, 0.08, 0.71, lift)
                           + PortalMote(cell, grid, time, 0.26, 0.06, lift);
                half plume = BreachPuff(pixel, _UndertowBreachMist, -1.0) + BreachPuff(pixel, _UndertowBreachMist, 1.0);
                half mistAlpha = saturate((mist * 0.53 + motes * 0.47) * haze + plume * 0.66);
                half3 mistColor = lerp(half3(0.19, 0.58, 0.54), half3(0.67, 1.0, 0.83), saturate(mist * 0.62 + motes + plume));
                half alpha = mistAlpha + surfaceAlpha * (1.0 - mistAlpha);
                half3 color = lerp(surfaceColor, mistColor, mistAlpha / max(alpha, 0.001));
                return fixed4(color * tint.rgb, alpha * tint.a);
            }

            half FaceOval(float2 delta, float2 radius)
            {
                return 1.0 - step(1.0, length(delta / radius));
            }

            half StrainingEye(float2 eye, float inward, float strain)
            {
                eye.y -= 0.55 - abs(eye.x) * 0.36 + inward * eye.x * 0.14;
                half squint = FaceOval(eye, float2(3.05, 1.15));
                half open = FaceOval(eye + float2(inward * 0.42, 0.65), float2(1.8, 2.25));
                return strain >= 0.57 ? squint : max(open, squint);
            }

            fixed4 DrawSpirit(float2 uv, fixed4 tint)
            {
                float phase = _UndertowSpiritMotion.x;
                float effort = _UndertowSpiritMotion.y;
                float variant = _UndertowSpiritMotion.w;
                float broad = step(1.5, variant);
                float tall = step(0.5, variant) - broad;
                float breath = 0.5 + 0.5 * sin(phase * 1.35 - 0.8);
                float strain = saturate(0.10 + breath * 0.23 + effort * 0.88);
                float2 pixel = (floor(uv * 32.0) + 0.5) * 1.5;
                float2 body = pixel - float2(24.0 - tall * 2.0, 23.0 + tall * 2.2 - broad * 1.0);
                body.x -= body.y * (0.065 + tall * 0.22);
                float cheekPuff = 1.0 - smoothstep(1.0, 7.0, abs(body.y + 1.5));
                float width = lerp(16.9, 18.0, smoothstep(-7.0, 11.0, body.y)) + cheekPuff * strain * 1.6;
                float tallTaper = lerp(0.60, 0.92, smoothstep(-9.0, 12.0, body.y));
                width *= lerp(1.0 + broad * 0.11, tallTaper, tall);
                float bodyHeight = (body.y >= 0.0 ? 16.2 : 12.6) * (1.0 + tall * 0.11 - broad * 0.18);
                body /= float2(width, bodyHeight);
                float bodyEdge = length(body);

                float tailStart = 30.0 - tall * 7.0;
                float tailLength = 15.5 + tall * 7.0 - broad * 5.3;
                float tailExtension = saturate((pixel.x - tailStart) / tailLength);
                float tailCurl = 9.0 + tall * 9.5 - broad * 5.6 + sin(phase) * 1.3;
                float tailAxis = 15.5 - tall * 1.6 + tailExtension * (2.0 + tailExtension * tailCurl);
                float tailEdge = max(abs((pixel.x - tailStart) * 2.0 / tailLength - 1.0),
                    abs(pixel.y - tailAxis) / lerp(7.0 - tall * 1.5, 1.4 + tall * 0.65, tailExtension));
                float2 leftFlipper = pixel - float2(8.1 + tall * 4.3 + broad * 0.5, 18.9 + tall * 1.3 - broad * 3.2);
                leftFlipper.x -= leftFlipper.y * 0.49;
                float flipperEdge = length(leftFlipper / float2(4.9 + broad * 1.0, 6.15 - tall * 0.8));
                float hoodEdge = length((pixel - float2(29.5, 34.0)) / float2(9.0, 8.0));
                float hemEdge = min(length((pixel - float2(16.5, 13.0)) / float2(7.9, 5.5)),
                    length((pixel - float2(31.5, 13.2)) / float2(8.2, 5.7)));
                float coreEdge = min(bodyEdge, min(hoodEdge + (1.0 - tall) * 2.0, hemEdge + (1.0 - broad) * 2.0));
                float outerEdge = min(coreEdge, min(tailEdge, flipperEdge));

                float lightRadius = length((body - float2(-0.34, 0.27)) / float2(1.0, 1.06));
                half light = 1.0 - smoothstep(0.35, 1.48, lightRadius);
                light = floor(light * 5.0 + 0.5) / 5.0;
                half3 shade = lerp(half3(0.13, 0.49, 0.47), half3(0.49, 0.81, 0.69), light);
                shade = lerp(half3(0.21, 0.61, 0.54), shade, 1.0 - step(1.0, coreEdge));
                shade += half3(-0.025, 0.01, 0.13) * tall + half3(0.08, 0.04, -0.07) * broad;
                half rim = step(0.91, outerEdge) * lerp(0.37, 0.96, smoothstep(10.0, 30.0, pixel.y));
                float2 backLight = pixel - float2(32.5, 29.0);
                backLight.x -= backLight.y * (0.24 - backLight.y * 0.044);
                half current = FaceOval(backLight, float2(0.83, 7.5));
                float2 tailLight = float2(pixel.x - 39.25, pixel.y - tailAxis - 1.5);
                current = max(current, FaceOval(tailLight, float2(3.8, 0.85)));
                half edgeLight = max(rim, current * 0.36);
                shade = lerp(shade, half3(0.72, 0.98, 0.79), edgeLight);

                float2 nearFlipper = pixel - float2(31.0, 17.8 + strain * 1.2);
                nearFlipper.y -= nearFlipper.x * 0.20 + nearFlipper.x * nearFlipper.x * 0.037;
                half flipper = FaceOval(nearFlipper, float2(8.1, 4.25));
                half fold = flipper * (1.0 - FaceOval(nearFlipper - float2(0.0, 1.6), float2(8.3, 4.3)));
                shade = lerp(shade, half3(0.52, 0.83, 0.70), flipper * 0.42);
                shade = lerp(shade, half3(0.19, 0.50, 0.47), fold * 0.84);

                float2 faceOrigin = float2(18.0 - broad * 0.75 + tall * 2.4, 27.5 - strain * 1.25 + tall * 2.7 - broad * 1.4);
                float2 faceScale = float2(1.32 - tall * 0.14 + broad * 0.12, 1.32 + tall * 0.10 - broad * 0.07);
                float2 face = (pixel - faceOrigin) / faceScale;
                float2 leftEye = face - float2(-3.7 - broad * 0.45, -0.3);
                float2 rightEye = face - float2(3.4 + broad * 0.45, 0.6 + tall * 0.45);
                half eyes = max(StrainingEye(leftEye, 1.0, strain), StrainingEye(rightEye, -1.0, strain));
                float browLift = lerp(4.45, 3.45, strain);
                half brows = max(FaceOval(float2(leftEye.x, leftEye.y - browLift - leftEye.x * 0.25), float2(2.25, 1.05)),
                    FaceOval(float2(rightEye.x, rightEye.y - browLift + rightEye.x * 0.25), float2(2.15, 1.05)));
                float2 mouth = face - float2(-0.8, -5.7);
                mouth.y -= abs(mouth.x) * strain * 0.32;
                float2 mouthShape = float2(2.05, 2.25);
                if (strain >= 0.84)
                    mouthShape = float2(3.2, 2.25);
                else if (strain >= 0.57)
                    mouthShape = float2(2.85, 1.35);
                mouthShape *= float2(1.0 - tall * 0.15 + broad * 0.11, 1.0 + tall * 0.13 - broad * 0.20);
                half pout = FaceOval(mouth, mouthShape);
                half lowerLip = FaceOval(mouth + float2(0.0, 1.7), float2(2.55, 1.1)) * (1.0 - pout);
                shade = lerp(shade, half3(0.62, 0.83, 0.69), lowerLip * 0.58);
                half features = max(max(eyes, pout), brows * 0.78);
                shade = lerp(shade, half3(0.035, 0.18, 0.23), features);
                half breathHighlight = pout * FaceOval(mouth + float2(0.0, 0.78), float2(1.85, 0.9))
                    * step(0.84, strain);
                shade = lerp(shade, half3(0.49, 0.68, 0.59), breathHighlight * 0.65);
                fixed4 color = fixed4(shade * tint.rgb,
                    saturate(tint.a * (0.72 + light * 0.18 + edgeLight * 0.42 + features * 0.32)) * (1.0 - step(1.0, outerEdge)));

                float formation = _UndertowSpiritForm;
                if (formation < 1.0)
                {
                    float row = pixel.y / 48.0;
                    float edge = lerp(-0.11, 1.20, formation) + 0.035 * sin(pixel.x * 0.63);
                    color.a *= smoothstep(-0.13, 0.17, edge - row);
                }
                color.a *= lerp(0.52, 1.0, smoothstep(0.10, 0.38, uv.y));
                return color;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                if (_UndertowPortalFlow.y > 0.5)
                    return DrawPortal(input.local, input.color);

                ClipUndertowSurface(input.world);
                if (_UndertowSpiritMotion.z > 0.5)
                    return DrawSpirit(input.uv, input.color);

                return tex2D(_MainTex, input.uv) * input.color;
            }
            ENDCG
        }
    }
}
