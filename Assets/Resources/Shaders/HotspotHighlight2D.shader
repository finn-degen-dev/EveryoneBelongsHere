Shader "EveryoneBelongsHere/HotspotHighlight2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Highlight ("Highlight", Range(0,1)) = 0
        _HighlightColor ("Highlight Color", Color) = (1, 0.92, 0.65, 1)
        _OutlineSize ("Outline Size (UV)", Range(0, 0.02)) = 0.004
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Highlight;
            fixed4 _HighlightColor;
            float _OutlineSize;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;

                if (_Highlight > 0.01)
                {
                    float aUp    = tex2D(_MainTex, i.uv + float2(0, _OutlineSize)).a;
                    float aDown  = tex2D(_MainTex, i.uv - float2(0, _OutlineSize)).a;
                    float aRight = tex2D(_MainTex, i.uv + float2(_OutlineSize, 0)).a;
                    float aLeft  = tex2D(_MainTex, i.uv - float2(_OutlineSize, 0)).a;
                    float neighborMax = max(max(aUp, aDown), max(aRight, aLeft));

                    // Warm outline around transparent edge + subtle inner glow
                    float outline = saturate(neighborMax - c.a) * _Highlight;
                    c.rgb = lerp(c.rgb, _HighlightColor.rgb, _Highlight * 0.25);
                    c.rgb = lerp(c.rgb, _HighlightColor.rgb, outline);
                    c.a = max(c.a, outline * _HighlightColor.a);
                }

                return c;
            }
            ENDCG
        }
    }
}
