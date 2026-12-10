Shader "Fleet/Water Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Toggle] _RippleArc ("Broken Ripple Arc", Float) = 0
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            #include "WaterPixel.cginc"

            float _RippleArc;

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = WaterPixelSample(i.texcoord, i.vertex.xy);
                fixed4 water = SampleSpriteTexture(uv);
                water.a = WaterPixelTone(water.a, 4.0);
                if (_RippleArc > 0.5)
                {
                    float stretch = frac(uv.x * 7.0);
                    float gap = step(0.17, stretch);
                    float edge = step(0.2, uv.y) * step(uv.y, 0.76);
                    water.a *= gap * edge * lerp(0.68, 1.0, step(0.46, uv.y));
                }
                water *= i.color;
                water.rgb *= water.a;
                return water;
            }
            ENDCG
        }
    }
}
