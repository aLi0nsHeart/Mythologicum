Shader "Mythologicum/Park Illustration"
{
    Properties
    {
        [Header(Flat Kit Cel Shading)]
        [HDR] _BaseColor ("Sunlit tint", Color) = (1.08,1.04,0.98,1)
        _ColorDim ("Shaded tint", Color) = (0.78,0.84,0.94,1)
        _SelfShadingSize ("Shadow coverage", Range(0,1)) = 0.53
        _ShadowEdgeSize ("Edge softness", Range(0.001,0.5)) = 0.045
        _Flatness ("Flatness", Range(0,1)) = 0.96
        [Header(Flat Kit Outline)]
        _EdgeColor ("Ink", Color) = (0.105,0.066,0.075,0.68)
        [IntRange] _Thickness ("Width in pixels", Range(1,4)) = 1
        _InkStart ("Minimum depth step", Float) = 0.32
        _InkEnd ("Full ink depth step", Float) = 1.15
        _FadeStart ("Start fading", Float) = 27
        _FadeEnd ("End fading", Float) = 87
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

        #define _CELPRIMARYMODE_SINGLE
        TEXTURE2D(_DetailMap);
        SAMPLER(sampler_DetailMap);
        #include "StylizedInput.hlsl"
        #include "Lighting_DR.hlsl"

        float4 _EdgeColor;
        float _Thickness, _InkStart, _InkEnd, _FadeStart, _FadeEnd;
        // Flat Kit measures depth relative to a 300-unit far plane. The park
        // extends that plane for larger cities, so keep the thresholds in metres.
        #define OUTLINE_USE_DEPTH
        #define _DepthThresholdMin (_InkStart * 300.0 * _ProjectionParams.w)
        #define _DepthThresholdMax (max(_InkEnd, _InkStart + 0.001) * 300.0 * _ProjectionParams.w)
        #include "OutlineCore.hlsl"

        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings Vert(uint id : SV_VertexID)
        {
            Varyings result;
            result.positionCS = GetFullScreenTriangleVertexPosition(id);
            result.uv = GetFullScreenTriangleTexCoord(id);
            return result;
        }

        float4 Illustrate(Varyings input) : SV_Target
        {
            float2 uv = input.uv;
            float4 scene = SampleCameraColor(uv);
            float distance = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            float weight = 1.0 - smoothstep(_FadeStart, max(_FadeStart + 0.01, _FadeEnd), distance);
            if (weight <= 0.0) return scene;

            float4 result;
            Outline_float(uv, result);
            // Weather lighting and cast shadows are already in the scene colour.
            InputData surface = (InputData)0;
            surface.normalWS = SampleSceneNormals(uv);
            Light sun = GetMainLight();
            sun.color = 1;
            sun.distanceAttenuation = 1;
            result.rgb *= LightingPhysicallyBased_DSTRM(sun, surface);
            return lerp(scene, result, weight);
        }
        ENDHLSL

        Pass
        {
            Name "Cartoon Shader"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Illustrate
            ENDHLSL
        }
    }
}
