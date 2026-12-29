// Low Poly Water 1.0 (107563), WaterShaded and LowPolyWater adapted for URP.
// The CPU mesh stays at the simulated water level. Its vertex alpha anchors the banks.
Shader "Mythologicum/Low Poly Water"
{
    Properties
    {
        [MainColor] _BaseColor ("Deep water (overridden by Terrain Art)", Color) = (.13,.47,.61,.7)
        _ShallowColor ("Shallows", Color) = (.25,.77,.71,.40)
        _DepthRange ("Depth to full tint (m)", Range(.1,6)) = 2.4
        _WaveHeight ("Wave height (m)", Range(0,.15)) = .075
        _WaveLength ("Wavelength (m)", Range(2,20)) = 5.5
        _WaveFrequency ("Cycles per second", Range(0,1)) = .18
        _SpecColor ("Sun glints", Color) = (.83,.95,1,1)
        _Shininess ("Shininess", Range(4,256)) = 86
        [NoScaleOffset] _ShoreTex ("Shore foam", 2D) = "black" {}
        _FoamWidth ("Foam depth (m)", Range(.01,1)) = .23
        _FoamStrength ("Foam strength", Range(0,2)) = .6
        _BumpTiling ("Foam tiling", Vector) = (.12,.12,-.19,.19)
        _BumpDirection ("Foam movement (m/s)", Vector) = (.12,.08,-.08,.14)
        [HideInInspector] _ZWrite ("Depth write", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _ShallowColor, _SpecColor;
                float4 _BumpTiling, _BumpDirection;
                float _DepthRange, _WaveHeight, _WaveLength, _WaveFrequency;
                float _Shininess, _FoamWidth, _FoamStrength, _ZWrite;
            CBUFFER_END
            TEXTURE2D(_ShoreTex);
            SAMPLER(sampler_ShoreTex);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 foamUV : TEXCOORD1;
                half fog : TEXCOORD2;
                float displacement : TEXCOORD3;
            };

            Varyings Vert(float3 positionOS : POSITION, half4 color : COLOR)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS);
                // Two crossing waves share world coordinates, even across chunk seams.
                float2 phase = float2(dot(p.xz, float2(.8,.6)), dot(p.xz, float2(-.65,1.31)));
                phase = TWO_PI * (phase / _WaveLength + _Time.y * _WaveFrequency * float2(1,1.27));
                o.displacement = color.a * _WaveHeight * dot(sin(phase), float2(.62,.38));
                p.y += o.displacement;
                o.world = p;
                o.positionCS = TransformWorldToHClip(p);
                o.foamUV = (p.xzxz + _Time.y * _BumpDirection) * _BumpTiling;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Screen derivatives give each moving triangle one flat normal without splitting vertices.
                float3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                n = n.y < 0 ? -n : n;
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float raw = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float sceneDepth = IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
                float waterDepth = -TransformWorldToView(i.world).z;
                float depth = max(0, sceneDepth - waterDepth);
                // Floating leaves sit on the simulated plane. A crest must not paint foam over them.
                float viewZ = max(.001, dot(view, UNITY_MATRIX_V[2].xyz));
                float belowLevel = depth * view.y / viewZ - i.displacement;
                half4 tint = lerp(_ShallowColor, _BaseColor, saturate(depth / _DepthRange));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 direct = sun.color * sun.shadowAttenuation * sun.distanceAttenuation;
                half diffuse = saturate(dot(n, sun.direction));
                half specular = pow(saturate(dot(reflect(-sun.direction, n), view)), _Shininess);
                half3 lit = tint.rgb * (SampleSH(n) + direct * diffuse);
                half facing = 1 - saturate(dot(n, view));
                lit += facing * facing * SampleSH(half3(0, 1, 0)) * .65h;
                lit += _SpecColor.rgb * direct * specular * diffuse;

                // Low Poly Water's two scrolling samples break up the foam along depth intersections.
                half foam = SAMPLE_TEXTURE2D(_ShoreTex, sampler_ShoreTex, i.foamUV.xy).r
                          * SAMPLE_TEXTURE2D(_ShoreTex, sampler_ShoreTex, i.foamUV.zw).r;
                foam = smoothstep(.12h, .38h, foam) * saturate(1 - depth / _FoamWidth) * _FoamStrength;
                lit += foam * (.42h + .35h * direct);
                half opacity = saturate(tint.a + foam + specular * .18h) * saturate(depth * 20) * saturate(belowLevel * 80);
                return half4(MixFog(lit, i.fog), opacity);
            }
            ENDHLSL
        }
    }
}
