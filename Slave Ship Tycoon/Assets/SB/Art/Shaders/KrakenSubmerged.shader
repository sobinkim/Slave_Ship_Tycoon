Shader "SB/KrakenSubmerged"
{
    Properties
    {
        [PerRendererData] _MainTex("Body",2D)="white"{}
        _SeaColor("Sea color",Color)=(.12,.48,.53,1)
        _Opacity("Submerged visibility",Float)=.34
        _Age("Water drift",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent"}
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "WaterPixel.cginc"
            sampler2D _MainTex;float4 _SeaColor;float _Opacity,_Age;
            struct input{float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct output{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            output vert(input v){output o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
            fixed4 frag(output i):SV_Target
            {
                float2 gridUv = WaterPixelSample(i.uv, i.vertex.xy);
                float2 uv = i.uv;
                uv.x += sin(gridUv.y * 19.0 + _Age * 0.65) * 0.0018;
                fixed4 c=tex2D(_MainTex,uv)*i.color;
                c.rgb=lerp(c.rgb,_SeaColor.rgb*.72,.72);
                c.a*=_Opacity;
                return c;
            }
            ENDCG
        }
    }
}
