Shader "Fleet/Atmospheric Background"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _ShadowColor ("Palette Shadow", Color) = (0.49,0.70,0.79,1)
        _LightColor ("Palette Light", Color) = (0.96,0.96,0.91,1)
        _ShadowLuma ("Source Shadow Brightness", Range(0,1)) = 0.65
        _LightLuma ("Source Light Brightness", Range(0,1)) = 0.91
        _HazeColor ("Horizon Haze Color", Color) = (0.83,0.91,0.89,1)
        _HorizonY ("Horizon World Y", Float) = 3.16
        _HazeHeight ("Haze Height (World Units)", Range(0.1,5)) = 1.2
        _HazeStrength ("Horizon Haze Strength", Range(0,1)) = 0.35
        [PerRendererData] _Starlight ("Constellation Sky Blend", Range(0,1)) = 0
        [PerRendererData] _StarlightDistantFade ("Constellation Horizon Fade", Range(0,1)) = 0
        [PerRendererData] _StarlightViewportOffsetX ("Constellation Horizontal Camera Offset", Float) = 0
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
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            struct atmosphere_v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 world : TEXCOORD1;
                float4 screen : TEXCOORD2;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            fixed4 _ShadowColor, _LightColor, _HazeColor;
            float _ShadowLuma, _LightLuma, _HorizonY, _HazeHeight, _HazeStrength;
            float _Starlight, _StarlightDistantFade, _StarlightViewportOffsetX;

            atmosphere_v2f vert(appdata_t v)
            {
                atmosphere_v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 flipped = UnityFlipSprite(v.vertex, _Flip);
                o.vertex = UnityObjectToClipPos(flipped);
                o.world = mul(unity_ObjectToWorld, flipped).xy;
                o.screen = ComputeScreenPos(o.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color * _RendererColor;
                return o;
            }

            float CloudCrest(float x, float center, float width, float baseHeight, float rise)
            {
                float along = (x - center) / width;
                float distanceFromCenter = abs(along * (along < 0.0 ? 1.22 : 0.82));
                // A broad crest, rounded shoulders and a short, steep edge.
                float shoulder = 1.0 - 0.40 * distanceFromCenter * distanceFromCenter;
                float edge = saturate((1.0 - distanceFromCenter) * 3.0);
                return (baseHeight + rise * shoulder * edge) * step(distanceFromCenter, 1.0);
            }

            float SkyHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float PixelStars(float2 pixel, float height)
            {
                const float2 cellSize = float2(15.0, 12.0);
                float2 cell = floor(pixel / cellSize);
                float pick = SkyHash(cell);
                float2 seed = float2(SkyHash(cell + 11.1), SkyHash(cell + 31.7));
                float2 center = 2.0 + floor(seed * (cellSize - 4.0));
                float2 delta = abs(pixel - cell * cellSize - center);

                float dotStar = 1.0 - step(0.5, max(delta.x, delta.y));
                float cross = (1.0 - step(1.5, delta.x + delta.y)) * step(0.94, pick);
                float twinkle = 0.79 + 0.21 * sin(_Time.y * (0.7 + seed.x) + seed.y * 20.0);
                return max(dotStar * lerp(0.30, 0.59, seed.x), cross * 0.24) *
                    twinkle * step(0.60, pick) * smoothstep(0.18, 0.41, height);
            }

            float FloatingCloud(float2 position, float2 center, float2 size)
            {
                float2 local = (position - center) / size;
                float crest = max(CloudCrest(local.x, -0.34, 0.65, 0.0, 0.75),
                    CloudCrest(local.x, 0.22, 0.69, 0.0, 1.0));
                crest = max(crest, CloudCrest(local.x, 0.72, 0.27, 0.0, 0.49));
                float underside = CloudCrest(local.x, 0.0, 1.0, 0.0, 0.24);
                return step(0.02, crest + underside) * step(-underside, local.y) * step(local.y, crest);
            }

            float3 StarlitSky(atmosphere_v2f i)
            {
                const float columns = 270.0;
                float screenX = i.screen.x / i.screen.w - _StarlightViewportOffsetX;
                float rawHeight = (i.world.y - _HorizonY + 0.8) / 3.9;
                // Make the sky's virtual pixels square at the camera's current zoom and aspect.
                float heightStep = max(fwidth(rawHeight) * _ScreenParams.x / columns, 0.001);
                float2 pixel = floor(float2(screenX * columns, rawHeight / heightStep));
                float x = (pixel.x + 0.5) / columns;
                float height = saturate((pixel.y + 0.5) * heightStep);
                // Sample the moving shapes on one fixed grid. Their edges advance in whole pixels.
                float backDrift = sin(_Time.y * 0.19) * 0.018;
                float nearDrift = sin(_Time.y * 0.29 + 0.7) * 0.030;
                float backX = x + backDrift;
                float frontX = x + nearDrift;

                // Low banks frame the horizon, leaving open sky between them.
                float backCloud = CloudCrest(backX, 0.010, 0.180, 0.028, 0.148);
                backCloud = max(backCloud, CloudCrest(backX, 0.115, 0.124, 0.018, 0.097));
                backCloud = max(backCloud, CloudCrest(backX, 0.861, 0.121, 0.022, 0.111));
                backCloud = max(backCloud, CloudCrest(backX, 1.014, 0.167, 0.029, 0.147));
                backCloud += sin(_Time.y * 0.15) * 0.008;

                float nearCloud = CloudCrest(frontX, 0.029, 0.175, 0.015, 0.084);
                nearCloud = max(nearCloud, CloudCrest(frontX, 0.935, 0.144, 0.018, 0.091));
                nearCloud += sin(_Time.y * 0.23 + 1.0) * 0.009;

                // Two small banks sit away from the upper-left constellation area.
                float middleCloud = FloatingCloud(float2(backX, height), float2(0.477, 0.37), float2(0.103, 0.062));
                float highCloud = FloatingCloud(float2(frontX, height), float2(0.727, 0.61), float2(0.089, 0.056));

                // Only the silhouettes and stars use the pixel grid.
                float3 sky = lerp(float3(0.053, 0.177, 0.309), float3(0.013, 0.026, 0.107),
                    pow(saturate(rawHeight), 0.83));
                sky += float3(0.46, 0.69, 0.92) * PixelStars(pixel, saturate(rawHeight));

                float backDepth = backCloud - height;
                float nearDepth = nearCloud - height;
                float3 backShade = lerp(float3(0.155, 0.290, 0.443), float3(0.230, 0.334, 0.510),
                    smoothstep(0.14, 0.42, height));
                float3 backLight = float3(0.325, 0.421, 0.566);
                float3 backColor = lerp(backShade, backLight,
                    (1.0 - step(0.032 + 0.010 * sin(backX * 49.0), backDepth)) * smoothstep(0.13, 0.46, height));
                sky = lerp(sky, backShade, middleCloud * 0.56);
                sky = lerp(sky, backShade, highCloud * 0.44);
                float3 nearShade = float3(0.161, 0.326, 0.454);
                float3 nearLight = float3(0.236, 0.399, 0.528);
                float3 nearColor = lerp(nearShade, nearLight,
                    (1.0 - step(0.024 + 0.009 * sin(frontX * 41.0), nearDepth)) * smoothstep(0.07, 0.34, height));
                sky = lerp(sky, backColor, step(0.0, backDepth));
                return lerp(sky, nearColor, step(0.0, nearDepth));
            }

            fixed4 frag(atmosphere_v2f i) : SV_Target
            {
                fixed4 source = SampleSpriteTexture(i.uv);
                float luminance = dot(source.rgb, float3(0.2126, 0.7152, 0.0722));
                float shade = saturate((luminance - _ShadowLuma) / max(_LightLuma - _ShadowLuma, 0.01));
                float3 color = lerp(_ShadowColor.rgb, _LightColor.rgb, shade);
                // World height keeps the mist continuous across scrolling and mirrored tiles.
                float haze = 1.0 - smoothstep(0.0, max(_HazeHeight, 0.01), i.world.y - _HorizonY);
                color = lerp(color, _HazeColor.rgb, haze * _HazeStrength);
                if (_Starlight > 0.0)
                    color = lerp(color, StarlitSky(i), _Starlight);
                float alpha = source.a * i.color.a * (1.0 - _StarlightDistantFade);
                return fixed4(color * i.color.rgb, alpha);
            }
            ENDCG
        }
    }
}
