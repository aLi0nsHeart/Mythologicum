Shader "Mythologicum/UI/Backdrop Gaussian Blur"
{
    Properties { _MainTex ("Background", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _Direction;
            float _CenterWeight;
            int _PairCount;
            float4 _GaussianSamples[24];
            half4 SampleClamped(float2 uv)
            {
                // Prevent a repeating source photograph from bleeding into the opposite edge.
                return tex2D(_MainTex, saturate(uv));
            }
            half4 frag(v2f_img input) : SV_Target
            {
                half4 color = SampleClamped(input.uv) * _CenterWeight;
                [loop] for (int i = 0; i < _PairCount; i++)
                {
                    float2 offset = _Direction * _GaussianSamples[i].x;
                    color += (SampleClamped(input.uv + offset) + SampleClamped(input.uv - offset)) * _GaussianSamples[i].y;
                }
                return color;
            }
            ENDCG
        }
    }
}
