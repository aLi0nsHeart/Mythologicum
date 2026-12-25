Shader "Mythologicum/City Smog"
{
    Properties
    {
        _Park ("Park centre and half size", Vector) = (0,0,50,50)
        _HazeRange ("Start and end", Vector) = (14.5,165,0,0)
        _Sunny ("Sunny sky", Cube) = "grey" {}
        _Rainy ("Rainy sky", Cube) = "grey" {}
        _Dry ("Dry sky", Cube) = "grey" {}
        _Foggy ("Foggy sky", Cube) = "grey" {}
        _WeatherWeights ("Weather weights", Vector) = (0,0,0,0)
        _Tint ("Sky tint", Color) = (.5,.5,.5,1)
        _Exposure ("Exposure", Float) = 1
        _Rotation ("Rotation", Float) = 0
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
            TEXTURECUBE(_Sunny); SAMPLER(sampler_Sunny);
            TEXTURECUBE(_Rainy); SAMPLER(sampler_Rainy);
            TEXTURECUBE(_Dry); SAMPLER(sampler_Dry);
            TEXTURECUBE(_Foggy); SAMPLER(sampler_Foggy);

            CBUFFER_START(UnityPerMaterial)
                float4 _Park;
                float4 _HazeRange;
                float4 _WeatherWeights, _Tint;
                float _Exposure, _Rotation;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
                // The distant facade shader can share the sky's clear depth in a
                // depth prepass. Resolve both to the same weather sky at the far plane.
                #if UNITY_REVERSED_Z
                    bool farPlane = depth <= 0;
                #else
                    bool farPlane = depth >= 1;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = world - GetCameraPositionWS();
                float elevation = normalize(ray).y;
                float2 beyond = max(abs(world.xz - _Park.xy) - _Park.zw, 0.0);
                float outside = max(beyond.x, beyond.y);
                float distanceFade = smoothstep(_HazeRange.x, _HazeRange.y, length(beyond));
                // Looking along a boulevard also softens distant facades on that same street.
                float alongStreet = smoothstep(70, 250, length(ray.xz)) * .10;
                float entry = smoothstep(_HazeRange.x, min(_HazeRange.y, _HazeRange.x + 24.0), outside);
                // Delay dense haze until the outer rows, retaining full coverage at the cut-off.
                float haze = lerp(distanceFade * distanceFade, 1.0, alongStreet) * entry;
                half3 weather = unity_FogColor.rgb;
                half grey = dot(weather, half3(.30, .59, .11));
                half3 low = grey * half3(.70h, .68h, .64h);
                half3 high = lerp(grey.xxx, weather, .60h);
                half3 smog = lerp(low, high, smoothstep(-.19, .095, elevation));
                float skyBlend = farPlane ? 1 : smoothstep(-.24, -.015, elevation);
                if (farPlane && !any(_WeatherWeights > .0001)) return 0;
                if (skyBlend > 0 && haze > 0 && any(_WeatherWeights > .0001))
                {
                    float s, c;
                    sincos(radians(_Rotation), s, c);
                    float3 dir = float3(c*ray.x+s*ray.z, ray.y, -s*ray.x+c*ray.z);
                    half3 sky = 0;
                    if (_WeatherWeights.x > .0001) sky += SAMPLE_TEXTURECUBE_LOD(_Sunny,sampler_Sunny,dir,0).rgb * _WeatherWeights.x;
                    if (_WeatherWeights.y > .0001) sky += SAMPLE_TEXTURECUBE_LOD(_Rainy,sampler_Rainy,dir,0).rgb * _WeatherWeights.y;
                    if (_WeatherWeights.z > .0001) sky += SAMPLE_TEXTURECUBE_LOD(_Dry,sampler_Dry,dir,0).rgb * _WeatherWeights.z;
                    if (_WeatherWeights.w > .0001) sky += SAMPLE_TEXTURECUBE_LOD(_Foggy,sampler_Foggy,dir,0).rgb * _WeatherWeights.w;
                    smog = lerp(smog, sky * _Tint.rgb * (2 * _Exposure), skyBlend);
                }
                return half4(smog, haze);
            }
            ENDHLSL
        }
    }
}
