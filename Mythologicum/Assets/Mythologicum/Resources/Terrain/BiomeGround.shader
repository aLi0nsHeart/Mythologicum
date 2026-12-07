Shader "Mythologicum/Blended Tile Biomes"
{
    Properties
    {
        [NoScaleOffset] _BiomeMap("Tile biome IDs", 2D) = "black" {}
        [NoScaleOffset] _Biome0("Grass", 2D) = "white" {}
        [NoScaleOffset] _Biome1("Dirt", 2D) = "white" {}
        [NoScaleOffset] _Biome2("Thicket", 2D) = "white" {}
        [NoScaleOffset] _Biome3("Stone", 2D) = "white" {}
        [NoScaleOffset] _Biome4("Sand", 2D) = "white" {}
        [NoScaleOffset] _Biome5("Swamp", 2D) = "white" {}
        [NoScaleOffset] _Biome6("Aquarium floor", 2D) = "white" {}
        _Tint0("Grass tint", Color) = (1,1,1,1)
        _Tint1("Dirt tint", Color) = (1,1,1,1)
        _Tint2("Thicket tint", Color) = (1,1,1,1)
        _Tint3("Stone tint", Color) = (1,1,1,1)
        _Tint4("Sand tint", Color) = (1,1,1,1)
        _Tint5("Swamp tint", Color) = (1,1,1,1)
        _Tint6("Aquarium floor tint", Color) = (1,1,1,1)
        _BorderBlend("Border blend", Range(.02,.8)) = .28
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+1" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BiomeMap); SAMPLER(sampler_BiomeMap);
            TEXTURE2D(_Biome0); SAMPLER(sampler_Biome0);
            TEXTURE2D(_Biome1); SAMPLER(sampler_Biome1);
            TEXTURE2D(_Biome2); SAMPLER(sampler_Biome2);
            TEXTURE2D(_Biome3); SAMPLER(sampler_Biome3);
            TEXTURE2D(_Biome4); SAMPLER(sampler_Biome4);
            TEXTURE2D(_Biome5); SAMPLER(sampler_Biome5);
            TEXTURE2D(_Biome6); SAMPLER(sampler_Biome6);
            CBUFFER_START(UnityPerMaterial)
            float4 _Grid, _MapSize, _Greyscale;
            float4 _UV0, _UV1, _UV2, _UV3, _UV4, _UV5, _UV6;
            half4 _Tint0, _Tint1, _Tint2, _Tint3, _Tint4, _Tint5, _Tint6;
            float _BorderBlend;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half fog : TEXCOORD2; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half Id(float2 cell)
            {
                float2 uv = (clamp(cell, 0, _MapSize.xy-1) + .5) / _MapSize.xy;
                return floor(SAMPLE_TEXTURE2D(_BiomeMap, sampler_BiomeMap, uv).r * 255 + .5);
            }
            half Weight(half id, half4 ids, half4 w) { return dot(1-step(.25, abs(ids-id)), w); }
            half3 Tone(half3 value, half amount) { return lerp(value,dot(value,half3(.2126,.7152,.0722)).xxx,amount); }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 cell = (i.world.xz-_Grid.xy)/_Grid.z - .5;
                float2 baseCell = floor(cell);
                float2 t = smoothstep(.5-_BorderBlend*.5, .5+_BorderBlend*.5, frac(cell));
                half4 ids = half4(Id(baseCell), Id(baseCell+float2(1,0)), Id(baseCell+float2(0,1)), Id(baseCell+1));
                half4 w = half4((1-t.x)*(1-t.y),t.x*(1-t.y),(1-t.x)*t.y,t.x*t.y);
                half3 albedo = SAMPLE_TEXTURE2D(_Biome0,sampler_Biome0,i.world.xz*_UV0.xy+_UV0.zw).rgb*_Tint0.rgb*Weight(0,ids,w)
                    + Tone(SAMPLE_TEXTURE2D(_Biome1,sampler_Biome1,i.world.xz*_UV1.xy+_UV1.zw).rgb,_Greyscale.x)*_Tint1.rgb*Weight(1,ids,w)
                    + SAMPLE_TEXTURE2D(_Biome2,sampler_Biome2,i.world.xz*_UV2.xy+_UV2.zw).rgb*_Tint2.rgb*Weight(2,ids,w)
                    + Tone(SAMPLE_TEXTURE2D(_Biome3,sampler_Biome3,i.world.xz*_UV3.xy+_UV3.zw).rgb,_Greyscale.y)*_Tint3.rgb*Weight(3,ids,w)
                    + Tone(SAMPLE_TEXTURE2D(_Biome4,sampler_Biome4,i.world.xz*_UV4.xy+_UV4.zw).rgb,_Greyscale.z)*_Tint4.rgb*Weight(4,ids,w)
                    + Tone(SAMPLE_TEXTURE2D(_Biome5,sampler_Biome5,i.world.xz*_UV5.xy+_UV5.zw).rgb,_Greyscale.w)*_Tint5.rgb*Weight(5,ids,w)
                    + SAMPLE_TEXTURE2D(_Biome6,sampler_Biome6,i.world.xz*_UV6.xy+_UV6.zw).rgb*_Tint6.rgb*Weight(6,ids,w);
                half3 normal = normalize(i.normal);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 lighting = SampleSH(normal) + light.color * saturate(dot(normal,light.direction)) * light.shadowAttenuation;
                return half4(MixFog(albedo*lighting,i.fog),1);
            }
            ENDHLSL
        }
    }
}
