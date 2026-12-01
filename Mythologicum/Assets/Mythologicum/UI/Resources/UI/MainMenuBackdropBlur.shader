Shader "Mythologicum/UI/Main Menu Backdrop Blur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Background", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BlurStep ("Blur step in UV", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            sampler2D _MainTex;
            float4 _Color;
            float4 _BlurStep;
            v2f vert(appdata input)
            {
                v2f output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }
            fixed4 frag(v2f input) : SV_Target
            {
                float2 step = _BlurStep.xy;
                fixed4 color = tex2D(_MainTex, input.uv) * .25;
                color += tex2D(_MainTex, input.uv + float2(step.x, 0)) * .125;
                color += tex2D(_MainTex, input.uv - float2(step.x, 0)) * .125;
                color += tex2D(_MainTex, input.uv + float2(0, step.y)) * .125;
                color += tex2D(_MainTex, input.uv - float2(0, step.y)) * .125;
                color += tex2D(_MainTex, input.uv + step) * .0625;
                color += tex2D(_MainTex, input.uv - step) * .0625;
                color += tex2D(_MainTex, input.uv + float2(step.x, -step.y)) * .0625;
                color += tex2D(_MainTex, input.uv + float2(-step.x, step.y)) * .0625;
                return color * input.color;
            }
            ENDCG
        }
    }
}
