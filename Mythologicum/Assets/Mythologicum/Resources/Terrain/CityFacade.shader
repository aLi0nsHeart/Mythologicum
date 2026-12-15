Shader "Mythologicum/City Facade"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Facade atlas",2D)="white" {}
        _BaseColor("Tint",Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Pass
        {
            Tags {"LightMode"="UniversalForward"}
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
            struct Varyings {float4 positionCS:SV_POSITION;float3 normal:TEXCOORD0;float2 uv:TEXCOORD1;half fog:TEXCOORD2;};
            Varyings Vert(Attributes v)
            {Varyings o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.normal=TransformObjectToWorldNormal(v.normalOS);o.uv=v.uv;o.fog=ComputeFogFactor(o.positionCS.z);return o;}
            half4 Frag(Varyings i):SV_Target
            {
                half4 color=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;clip(color.a-.4h);
                half3 normal=normalize(i.normal);Light light=GetMainLight();
                half3 lighting=SampleSH(normal)+light.color*saturate(dot(normal,light.direction));
                return half4(MixFog(color.rgb*lighting,i.fog),1);
            }
            ENDHLSL
        }
    }
}
