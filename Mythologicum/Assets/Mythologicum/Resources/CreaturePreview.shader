Shader "Hidden/Mythologicum/Creature Preview"
{
    Properties
    {
        _Albedo ("Albedo", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _EmissionMap ("Emission", 2D) = "black" {}
        _EmissionColor ("Emission tint", Color) = (0,0,0,0)
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Albedo);
            SAMPLER(sampler_Albedo);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _StudioView;
                float4 _Scale;
                float4 _Tint;
                float4 _EmissionColor;
                float4 _Albedo_ST;
                float _AlphaClip;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 local = mul(_StudioView, float4(TransformObjectToWorld(position), 1)).xyz;
                float3 clip = local * _Scale.xyz;
                #if UNITY_UV_STARTS_AT_TOP
                    clip.y = -clip.y;
                #endif
                #if UNITY_REVERSED_Z
                    clip.z = 0.5 + clip.z;
                #else
                    clip.z = lerp(UNITY_NEAR_CLIP_VALUE, 1, 0.5 - clip.z);
                #endif
                o.position = float4(clip, 1);
                o.normal = mul((float3x3)_StudioView, TransformObjectToWorldNormal(normal));
                o.uv = TRANSFORM_TEX(uv, _Albedo);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_Albedo, sampler_Albedo, i.uv) * _Tint;
                clip(albedo.a - _AlphaClip);
                if (_Scale.w > 0) return 1;
                // Fixed studio lighting keeps the portrait independent of park weather.
                half3 n = normalize(i.normal);
                half key = saturate(dot(n, half3(-.55, .66, .51)));
                half rim = pow(1 - saturate(n.z), 3) * saturate(.47 + n.y * .3 + n.x * .58);
                half specular = pow(saturate(dot(n, half3(-.31, .38, .87))), 25);
                half3 fill = lerp(half3(.24,.18,.18), half3(.53,.65,.78), n.y * .5 + .5);
                half3 colour = albedo.rgb * (fill + key * half3(1.12,1,.78));
                colour += half3(1,.70,.32) * rim * .86 + specular * .12;
                colour += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
