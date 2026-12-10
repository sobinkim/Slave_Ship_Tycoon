Shader "Fleet/Commander Frost Border"
{
    Properties
    {
        [PerRendererData] _FrostBorder ("Opacity, Time, Aspect", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "CommanderFrost.cginc"

            float4 _FrostBorder;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Fragment { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };

            Fragment vert(Input input)
            {
                Fragment output;
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                return output;
            }

            float Cloud(float2 p)
            {
                float2 cell = floor(p);
                float2 t = smoothstep(0.0, 1.0, frac(p));
                return lerp(lerp(FrostHash(cell), FrostHash(cell + float2(1, 0)), t.x),
                    lerp(FrostHash(cell + float2(0, 1)), FrostHash(cell + 1.0), t.x), t.y);
            }

            fixed4 frag(Fragment input) : SV_Target
            {
                float2 p = input.uv;
                p.x *= _FrostBorder.z;
                float2 edges = min(p, float2(_FrostBorder.z, 1.0) - p);
                float edge = min(edges.x, edges.y);
                float corner = 1.0 - smoothstep(0.018, 0.25, length(edges));
                if (edge > 0.13) return 0;

                float time = _FrostBorder.y;
                float2 pixel = floor(p * 285.0) / 285.0;
                float cloud = Cloud(p * float2(17, 21) + float2(-0.32, 0.18) * time);
                float swirl = Cloud(p * 36.0 + float2(0.46, -0.23) * time);
                float fogReach = 0.032 + cloud * 0.025 + corner * 0.061;
                float mist = (1.0 - smoothstep(0.0, fogReach, edge)) *
                    (0.17 + swirl * 0.19 + corner * 0.22);

                float crystal = Cloud(pixel * float2(61, 68));
                float needle = abs(frac(pixel.x * 82.0 + pixel.y * 56.0 + crystal * 0.75) - 0.5);
                float iceReach = 0.009 + 0.029 * corner + crystal * (0.006 + 0.022 * corner);
                float ice = (1.0 - smoothstep(0.001, iceReach, edge)) *
                    (0.2 + 0.6 * (1.0 - smoothstep(0.04, 0.19, needle))) *
                    (0.24 + 0.76 * corner);
                float frost = saturate(mist + ice * 0.64);
                float3 tint = lerp(float3(0.48, 0.71, 0.85), float3(0.76, 0.90, 0.97), ice);
                return fixed4(tint, frost * _FrostBorder.x);
            }
            ENDCG
        }
    }
}
