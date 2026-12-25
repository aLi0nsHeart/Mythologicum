Shader "Mythologicum/Decorative City Activity"
{
    Properties { _Tint("Coat and walking phase",Vector)=(1,1,1,0) _CityClock("Visual time",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _CityClock;
            UNITY_INSTANCING_BUFFER_START(City)
                UNITY_DEFINE_INSTANCED_PROP(float4,_Tint)
            UNITY_INSTANCING_BUFFER_END(City)
            struct Attributes { float4 positionOS:POSITION;half4 color:COLOR;float2 gait:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION;float3 world:TEXCOORD1;half3 color:COLOR; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 tint=UNITY_ACCESS_INSTANCED_PROP(City,_Tint);
                input.positionOS.z+=sin(_CityClock*6+tint.w)*input.gait.x*input.gait.y*.14;
                Varyings output;output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS=TransformWorldToHClip(output.world);
                output.color=lerp(input.color.rgb,tint.rgb,input.color.a);return output;
            }
            half4 ShadowFrag(Varyings input):SV_Target { return 0; }
        ENDHLSL
        Pass
        {
            Name "CityActivity"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(Varyings input):SV_Target
            {
                half4 color = half4(input.color,1);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                color.rgb *= lerp(.68h, 1.0h, sun.shadowAttenuation);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Offset 1, 1
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
