Shader "Fleet/Sea Creature Water Contact"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _SurfaceKind ("0 Shadow, 1 Broken Ring, 2 Foam", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "WaterPixel.cginc"
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Color; float _SurfaceKind;
            v2f vert(appdata v) {v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color*_Color;return o;}
            fixed4 frag(v2f i):SV_Target
            {
                float2 p = WaterPixelSample(i.uv, i.vertex.xy) * 2.0 - 1.0;
                float r=length(p);
                float angle=atan2(p.y,p.x);
                float alpha;
                if(_SurfaceKind<0.5) alpha = WaterPixelTone(1.0 - smoothstep(0.28, 1.0, r), 3.0) * 0.7;
                else if(_SurfaceKind<1.5)
                {
                    float ring = step(0.64, r) * step(r, 0.91);
                    float gaps = step(-0.04, sin(angle * 5.0 + 0.8));
                    alpha=ring*gaps;
                }
                else
                {
                    float edge=0.75+0.1*sin(angle*3+1);
                    alpha = step(r, edge) * lerp(0.63, 1.0, step(0.0, sin(p.x * 7.0)));
                }
                return fixed4(i.color.rgb,i.color.a*alpha);
            }
            ENDCG
        }
    }
}
