Shader "SB/WaterSplashPreview"
{
    Properties
    {
        _MainTex("4 x 2 splash sheet", 2D) = "white" {}
        _SecondRowOffset("Second row baseline correction (texture UV)", Float) = 0.048828125
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Shaders/WaterPixel.cginc"
            sampler2D _MainTex;
            float _SecondRowOffset;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            v2f vert(appdata v) { v2f o; o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float2 uv = WaterPixelSample(i.uv, i.vertex.xy);
                // Clamp the offset to the current animation frame before aligning its baseline.
                float2 frame = floor(i.uv * float2(4.0, 2.0)) / float2(4.0, 2.0);
                uv = clamp(uv, frame + 0.0001, frame + float2(0.2499, 0.4999));
                if (i.uv.y < 0.5)
                {
                    uv.y += _SecondRowOffset;
                    if (uv.y >= 0.5) return 0;
                }
                fixed4 source = tex2D(_MainTex, uv);
                float brightness = dot(source.rgb, float3(0.21, 0.72, 0.07));
                #ifndef UNITY_COLORSPACE_GAMMA
                    brightness = LinearToGammaSpaceExact(brightness);
                #endif
                float3 water = lerp(float3(0.14, 0.42, 0.46), float3(0.38, 0.68, 0.70), step(0.43, brightness));
                water = lerp(water, float3(0.72, 0.88, 0.86), step(0.75, brightness));
                #ifndef UNITY_COLORSPACE_GAMMA
                    water = GammaToLinearSpace(water);
                #endif
                return fixed4(water * i.color.rgb, step(0.32, source.a) * i.color.a);
            }
            ENDCG
        }
    }
}
