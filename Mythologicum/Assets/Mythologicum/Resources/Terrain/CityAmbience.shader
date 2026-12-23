Shader "Mythologicum/Decorative City Activity"
{
    Properties { _Tint("Coat and walking phase",Vector)=(1,1,1,0) _CityClock("Visual time",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "CityActivity"
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _CityClock;
            UNITY_INSTANCING_BUFFER_START(City)
                UNITY_DEFINE_INSTANCED_PROP(float4,_Tint)
            UNITY_INSTANCING_BUFFER_END(City)
            struct Attributes { float4 positionOS:POSITION;half4 color:COLOR;float2 gait:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION;half3 color:COLOR; };
            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float4 tint=UNITY_ACCESS_INSTANCED_PROP(City,_Tint);
                input.positionOS.z+=sin(_CityClock*6+tint.w)*input.gait.x*input.gait.y*.14;
                Varyings output;output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
                output.color=lerp(input.color.rgb,tint.rgb,input.color.a);return output;
            }
            half4 Frag(Varyings input):SV_Target { return half4(input.color,1); }
            ENDHLSL
        }
    }
}
