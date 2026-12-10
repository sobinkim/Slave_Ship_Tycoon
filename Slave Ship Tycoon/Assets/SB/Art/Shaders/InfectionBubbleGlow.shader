Shader "Fleet/Infection Bubble Glow"
{
    Properties
    {
        [MainTexture] _MainTex ("Bubble Sheet", 2D) = "white" {}
        _Emission ("Emission", Range(0, 2)) = 0.85
        _Halo ("Halo", Range(0, 1)) = 0.31
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half _Emission;
            half _Halo;

            struct VertexInput
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct FragmentInput
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            FragmentInput vert(VertexInput input)
            {
                FragmentInput output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(FragmentInput input) : SV_Target
            {
                half4 bubble = tex2D(_MainTex, input.uv);
                float2 dx = float2(_MainTex_TexelSize.x, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y);
                half neighbors = tex2D(_MainTex, input.uv + dx).a
                    + tex2D(_MainTex, input.uv - dx).a
                    + tex2D(_MainTex, input.uv + dy).a
                    + tex2D(_MainTex, input.uv - dy).a;

                half alpha = bubble.a * input.color.a;
                half rim = smoothstep(.4h, .85h, bubble.a);
                half halo = saturate(neighbors * .25h - bubble.a) * input.color.a * _Halo;
                half3 body = bubble.rgb * input.color.rgb * alpha;
                half3 light = lerp(input.color.rgb, half3(.88h, 1.0h, .48h), .35h);
                return half4(body + light * (rim * alpha * _Emission + halo), alpha);
            }
            ENDCG
        }
    }
}
