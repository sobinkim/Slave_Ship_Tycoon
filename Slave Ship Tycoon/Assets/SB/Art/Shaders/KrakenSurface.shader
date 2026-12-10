Shader "SB/KrakenSurface"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _Color("Tint", Color) = (1,1,1,1)
        _WaterY("Water height", Float) = 0
        _SubmergeFade("Submerged fade depth", Float) = .24
        _WaterTint("Sea tint", Color) = (.12,.48,.53,1)
        [HDR] _HitEmissionColor("Hit Emission Color", Color) = (1,1,1,1)
        _HitEmissionIntensity("Hit Emission Intensity", Range(0,8)) = 1.8
        _HitEmissionFlash("Hit Emission Flash", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off Lighting Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "WaterPixel.cginc"
            sampler2D _MainTex;
            float4 _Color, _WaterTint;
            float4 _HitEmissionColor;
            float _HitEmissionIntensity, _HitEmissionFlash;
            float _WaterY, _SubmergeFade;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; float worldY:TEXCOORD1; float4 color:COLOR; };
            v2f vert(appdata v)
            {
                v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv;
                o.worldY=mul(unity_ObjectToWorld,v.vertex).y; o.color=v.color*_Color; return o;
            }
            half4 frag(v2f i):SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv) * i.color;
                float depth = WaterPixelSample(float2(0.0, i.worldY), i.vertex.xy).y - _WaterY;
                c.rgb=lerp(c.rgb,_WaterTint.rgb,WaterPixelTone(-depth * 7.0, 4.0) * 0.76);
                c.rgb += _HitEmissionColor.rgb * _HitEmissionIntensity * saturate(_HitEmissionFlash);
                c.a *= WaterPixelTone(smoothstep(-_SubmergeFade, 0.0, depth), 4.0);
                return c;
            }
            ENDCG
        }
    }
}
