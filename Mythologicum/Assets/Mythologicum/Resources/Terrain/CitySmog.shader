Shader "Mythologicum/City Smog"
{
    Properties
    {
        _Park ("Park centre and half size", Vector) = (0,0,50,50)
        _HazeRange ("Start, end and highest roof", Vector) = (14.5,165,32,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Park;
                float4 _HazeRange;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = world - GetCameraPositionWS();
                float elevation = normalize(ray).y;
                float2 beyond = max(abs(world.xz - _Park.xy) - _Park.zw, 0.0);
                float outside = max(beyond.x, beyond.y);
                float distanceFade = smoothstep(_HazeRange.x, _HazeRange.y, length(beyond));
                // Looking along a boulevard also softens distant facades on that same street.
                float alongStreet = smoothstep(45, 220, length(ray.xz)) * .38;
                float entry = smoothstep(_HazeRange.x, min(_HazeRange.y, _HazeRange.x + 24.0), outside);
                float haze = lerp(distanceFade, 1.0, alongStreet) * entry;
                // Sky pixels meet the last roofs at the same haze colour. Above
                // the skyline, reveal the original moving weather sky gradually.
                float skyline = max(.01, (_HazeRange.z - GetCameraPositionWS().y) / _ProjectionParams.z);
                haze *= 1.0 - smoothstep(skyline, skyline + .13, elevation);
                half3 weather = unity_FogColor.rgb;
                half grey = dot(weather, half3(.30, .59, .11));
                half3 low = grey * half3(.70h, .68h, .64h);
                half3 high = lerp(grey.xxx, weather, .60h);
                half3 smog = lerp(low, high, smoothstep(-.19, .095, elevation));
                return half4(smog, haze);
            }
            ENDHLSL
        }
    }
}
