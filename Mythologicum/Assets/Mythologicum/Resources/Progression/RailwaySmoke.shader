Shader "Mythologicum/Railway smoke"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 positionOS:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Output { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Output Vert(Input input) { Output output; output.positionCS=TransformObjectToHClip(input.positionOS.xyz); output.uv=input.uv; output.color=input.color; return output; }
            half4 Frag(Output input):SV_Target {
                float2 p=input.uv*2-1;float radius=length(p);
                float cloud=1-smoothstep(.15,.95,radius);
                cloud*=.8+.2*sin(input.uv.x*17)*sin(input.uv.y*13);
                return half4(input.color.rgb,input.color.a*cloud);
            }
            ENDHLSL
        }
    }
}
