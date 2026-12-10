Shader "SB/Commander/QuickfireStreaks"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _ActivationFlash ("Activation Flash", Range(0,1)) = 0
        _Visibility ("Visibility", Range(0,1)) = 1
        [PerRendererData] _MusicTint ("Music Tint", Range(0,1)) = 0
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
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Flip;
            float _ActivationFlash;
            float _Visibility;
            float _MusicTint;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            v2f vert(appdata input)
            {
                v2f output;
                input.vertex.xy *= _Flip.xy;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 frag(v2f input) : SV_Target
            {
                float2 pixel = float2(_MainTex_TexelSize.x, 0);
                fixed4 core = tex2D(_MainTex, input.uv);
                float edge = max(tex2D(_MainTex, input.uv - pixel).a, tex2D(_MainTex, input.uv + pixel).a);
                float alpha = saturate(max(core.a * 1.55, edge * lerp(0.45, 0.8, _ActivationFlash)));
                float3 highlight = lerp(core.rgb, float3(0.83, 0.95, 1), lerp(0.25, 0.78, _ActivationFlash));
                float3 color = lerp(float3(0.19, 0.51, 1), highlight, saturate(core.a * 2.4));
                float3 music = lerp(float3(.94, .43, .085), float3(1.55, 1.28, .68), saturate(core.a * 2.4));
                color = lerp(color, music * (1.20 + _ActivationFlash * .55), _MusicTint);
                alpha = lerp(alpha, saturate(alpha * 1.28), _MusicTint);
                return half4(color * input.color.rgb, alpha * input.color.a * _Visibility);
            }
            ENDCG
        }
    }
}
