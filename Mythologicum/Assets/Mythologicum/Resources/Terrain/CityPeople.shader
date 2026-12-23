Shader "Mythologicum/Instanced Visitor Walk Poses"
{
    Properties { _BaseMap("Original visitor palette",2D)="white" {} _BaseColor("Original tint",Color)=(1,1,1,1) _Walk("Walk phase and cycles per second",Vector)=(0,1,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            float4 _BaseMap_ST;half4 _BaseColor;float _CityClock;
            UNITY_INSTANCING_BUFFER_START(City)
                UNITY_DEFINE_INSTANCED_PROP(float4,_Walk)
            UNITY_INSTANCING_BUFFER_END(City)
            struct Attributes { float4 positionOS:POSITION;float2 uv:TEXCOORD0;float3 p1:TEXCOORD1;float3 p2:TEXCOORD2;float3 p3:TEXCOORD3;float3 p4:TEXCOORD4;float3 p5:TEXCOORD5;float3 p6:TEXCOORD6;float3 p7:TEXCOORD7;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0; };
            float3 Pose(Attributes v,uint frame)
            {
                switch(frame){case 0:return v.positionOS.xyz;case 1:return v.p1;case 2:return v.p2;case 3:return v.p3;case 4:return v.p4;case 5:return v.p5;case 6:return v.p6;default:return v.p7;}
            }
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);float4 walk=UNITY_ACCESS_INSTANCED_PROP(City,_Walk);
                float phase=frac(walk.x+_CityClock*walk.y)*8;uint frame=(uint)phase;
                Varyings o;o.positionCS=TransformObjectToHClip(lerp(Pose(v,frame),Pose(v,(frame+1)%8),frac(phase)));
                o.uv=v.uv*_BaseMap_ST.xy+_BaseMap_ST.zw;return o;
            }
            half4 Frag(Varyings v):SV_Target {return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,v.uv)*_BaseColor;}
            ENDHLSL
        }
    }
}
