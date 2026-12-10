Shader "Fleet/Ship Waterline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _UndertowSurface ("Undertow Offset And Waterline", Vector) = (0,0,0,0)
        [PerRendererData] _UndertowCurse ("Undertow Curse And Body Bounds", Vector) = (0,0,0,0)
        _Color ("Tint", Color) = (1,1,1,1)
        [PerRendererData] _FruitCarrierGlow ("Fruit Carrier Glow", Float) = 0
        [PerRendererData] _PetrifyStone ("Petrification State", Vector) = (0,0,0,0)
        [PerRendererData] _PetrifyBounds ("Petrification Bounds", Vector) = (0,0,1,0)
        [PerRendererData] _CommanderFrostBody ("Commander Frost State", Vector) = (0,0,0,0)
        [PerRendererData] _CommanderFrostThaw ("Commander Remaining Ice", Vector) = (0,0,0,0)
        [PerRendererData] _FrostArmorBounds ("Ice Armor Bounds", Vector) = (0,0,0,0)
        [PerRendererData] _FrostArmorState ("Ice Armor Impact And Formation", Vector) = (0,0,0,0)
        _SinkProgress ("Sink Progress", Range(0,1)) = 0
        _SinkDistance ("Sink Distance (Visual Local Units)", Float) = 0.9
        _Waterline ("Waterline (Visual Local Y)", Float) = -0.27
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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Petrification.cginc"
            #include "CommanderFrost.cginc"
            #include "UndertowSurface.cginc"
            #include "FruitCarrierGlow.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float localY : TEXCOORD1; float2 world : TEXCOORD2; };
            sampler2D _MainTex;
            fixed4 _Color;
            float _SinkProgress, _SinkDistance, _Waterline;
            v2f vert(appdata v)
            {
                v2f o;
                v.vertex.y -= _SinkProgress * _SinkDistance;
                o.localY = v.vertex.y;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.vertex = UndertowClipPosition(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                ClipUndertowSurface(i.world);
                if (_SinkProgress > 0.0001) clip(i.localY - _Waterline);
                fixed4 result = tex2D(_MainTex, i.uv) * i.color;
                result.rgb = ApplyPetrification(result.rgb, i.world);
                result.rgb = ApplyCommanderFrost(result.rgb, i.world);
                result.rgb = ApplyUndertowCurse(result.rgb, i.world);
                result.rgb = ApplyFrostArmor(result.rgb, i.world);
                result.rgb = ApplyFruitCarrierGlow(result.rgb, _MainTex, i.uv, result.a);
                return result;
            }
            ENDCG
        }
    }
}
