Shader "Mythologicum/UI/Live Scene Gaussian Blur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float2 _Direction;
            float _CenterWeight, _Darkening;
            int _PairCount;
            float4 _GaussianSamples[24];
            half4 SampleClamped(float2 uv)
            { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv)); }
            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SampleClamped(input.texcoord) * _CenterWeight;
                [loop] for (int i = 0; i < _PairCount; i++)
                {
                    float2 offset = _Direction * _GaussianSamples[i].x;
                    color += (SampleClamped(input.texcoord + offset) + SampleClamped(input.texcoord - offset)) * _GaussianSamples[i].y;
                }
                return half4(color.rgb * (1 - _Darkening), color.a);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Composite
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float _Darkening;
            half4 Composite(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(input.texcoord));
                return half4(color.rgb * (1 - _Darkening), color.a);
            }
            ENDHLSL
        }
    }
}
