Shader "Mythologicum/Weather Sky"
{
    Properties
    {
        _Sunny ("Sunny sky", Cube) = "grey" {}
        _Rainy ("Rainy sky", Cube) = "grey" {}
        _Dry ("Dry sky", Cube) = "grey" {}
        _Foggy ("Foggy sky", Cube) = "grey" {}
        _WeatherWeights ("Weather weights", Vector) = (1,0,0,0)
        _Tint ("Sky tint", Color) = (.5,.5,.5,1)
        _Exposure ("Exposure", Range(0,8)) = 1
        _Rotation ("Rotation", Range(0,360)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            samplerCUBE _Sunny, _Rainy, _Dry, _Foggy;
            float4 _WeatherWeights, _Tint;
            float _Exposure, _Rotation;
            struct Vertex { float4 position : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Fragment { float4 position : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Fragment vert(Vertex input)
            {
                Fragment output; UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float angle = radians(_Rotation), sine, cosine; sincos(angle, sine, cosine);
                output.direction = float3(cosine * input.position.x + sine * input.position.z, input.position.y,
                    -sine * input.position.x + cosine * input.position.z);
                output.position = UnityObjectToClipPos(input.position); return output;
            }
            half4 frag(Fragment input) : SV_Target
            {
                half3 sky = 0;
                if (_WeatherWeights.x > .0001) sky += texCUBE(_Sunny, input.direction).rgb * _WeatherWeights.x;
                if (_WeatherWeights.y > .0001) sky += texCUBE(_Rainy, input.direction).rgb * _WeatherWeights.y;
                if (_WeatherWeights.z > .0001) sky += texCUBE(_Dry, input.direction).rgb * _WeatherWeights.z;
                if (_WeatherWeights.w > .0001) sky += texCUBE(_Foggy, input.direction).rgb * _WeatherWeights.w;
                return half4(sky * _Tint.rgb * (2 * _Exposure), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
