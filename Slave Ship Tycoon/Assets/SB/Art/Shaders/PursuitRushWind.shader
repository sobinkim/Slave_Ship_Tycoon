Shader "Fleet/Pursuit Rush Wind"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float edge = 1 - abs(i.uv.y * 2 - 1);
                float crossFade = smoothstep(0, .6, edge);
                float tipFade = smoothstep(0, .12, i.uv.x) * (1 - smoothstep(.7, 1, i.uv.x));
                return fixed4(i.color.rgb, i.color.a * crossFade * tipFade);
            }
            ENDCG
        }
    }
}
