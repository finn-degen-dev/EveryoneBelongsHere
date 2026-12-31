Shader "EveryoneBelongsHere/StaticFilmGrain"
{
    Properties
    {
        _GrainTex ("Grain Texture", 2D) = "gray" {}
        _Intensity ("Intensity", Range(0, 1)) = 0.474
        _Response ("Response", Range(0, 1)) = 0.8
        _GrainScale ("Grain Scale", Range(0.25, 4)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        LOD 100
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "StaticFilmGrain"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D(_GrainTex);
            SAMPLER(sampler_GrainTex);
            float4 _GrainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
                float _Response;
                float _GrainScale;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);

                // Static screen-locked UVs (no per-frame random offset)
                float2 grainTileSize = max(float2(1.0, 1.0), _GrainTex_TexelSize.zw * max(0.05, _GrainScale));
                float2 grainUV = input.texcoord * (_ScreenParams.xy / grainTileSize);

                // URP FilmGrain textures (e.g. Medium01) are Alpha8, so read the .a channel
                half grain = (SAMPLE_TEXTURE2D(_GrainTex, sampler_GrainTex, grainUV).a - 0.5h) * 2.0h;
                half lum = 1.0h - sqrt(saturate(dot(col.rgb, half3(0.2126h, 0.7152h, 0.0722h))));
                lum = lerp(1.0h, lum, (half)_Response);

                // Match URP FilmGrain intensity scaling (settings.intensity.value * 4.0)
                col.rgb = max(half3(0.0h, 0.0h, 0.0h), col.rgb + col.rgb * grain * ((half)(_Intensity * 4.0) * lum));
                return col;
            }
            ENDHLSL
        }
    }
}
