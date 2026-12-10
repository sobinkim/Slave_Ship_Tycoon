Shader "Fleet/Fire Arrow Rain Effects"
{
    Properties
    {
        _PixelSize ("Flame Pixel Size", Float) = 0.022
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float4 glow : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 glow : TEXCOORD0;
                float2 world : TEXCOORD1;
                half4 color : COLOR;
            };

            float _PixelSize;

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xy;
                output.glow = input.glow;
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 color = input.color;
                if (input.glow.z > 0)
                {
                    float pixelSize = max(0.001, _PixelSize);
                    float2 offset = (floor(input.world / pixelSize) + 0.5) * pixelSize - input.world;
                    float distanceFromCore = length((input.glow.xy + offset) * input.glow.zw);
                    float coverage = saturate((1 - distanceFromCore) * 1.65);
                    color.a *= floor(coverage * 4 + 0.5) / 4;
                }
                return color;
            }
            ENDCG
        }
    }
}
