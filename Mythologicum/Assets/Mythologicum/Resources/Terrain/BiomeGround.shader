Shader "Mythologicum/Blended Tile Biomes"
{
    Properties
    {
        [NoScaleOffset] _BiomeMap("Tile biome IDs", 2D) = "black" {}
        [NoScaleOffset] _BiomeWeights0("Rounded blend weights 0",2D)="white" {}
        [NoScaleOffset] _BiomeWeights1("Rounded blend weights 1",2D)="black" {}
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
        _BiomeWarp("Boundary variation in tiles",Range(0,.5))=.28
        _BiomeNoiseScale("Boundary noise size in metres",Float)=5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+1" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Grid, _MapSize, _Greyscale;
            float4 _UV0, _UV1, _UV2, _UV3, _UV4, _UV5, _UV6;
            half4 _Tint0, _Tint1, _Tint2, _Tint3, _Tint4, _Tint5, _Tint6;
            float _BiomeWarp,_BiomeNoiseScale;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 cliff : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; half fog : TEXCOORD2; half2 cliff : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.cliff = v.cliff;
                return o;
            }
            half3 GroundNormal(Varyings i)
            {
                // Use a common normal where the faceted ground meets the rock cap.
                half contact = max(smoothstep(.62, .96, -i.cliff.x), saturate(i.cliff.x) * smoothstep(.9, .99, i.cliff.y));
                return normalize(lerp(i.normal, half3(0,1,0), contact));
            }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BiomeMap); SAMPLER(sampler_BiomeMap);
            TEXTURE2D(_BiomeWeights0);SAMPLER(sampler_BiomeWeights0);
            TEXTURE2D(_BiomeWeights1);SAMPLER(sampler_BiomeWeights1);
            TEXTURE2D(_Biome0); SAMPLER(sampler_Biome0);
            TEXTURE2D(_Biome1); SAMPLER(sampler_Biome1);
            TEXTURE2D(_Biome2); SAMPLER(sampler_Biome2);
            TEXTURE2D(_Biome3); SAMPLER(sampler_Biome3);
            TEXTURE2D(_Biome4); SAMPLER(sampler_Biome4);
            TEXTURE2D(_Biome5); SAMPLER(sampler_Biome5);
            TEXTURE2D(_Biome6); SAMPLER(sampler_Biome6);
            half2 Tile(float2 cell)
            {
                float2 uv = (clamp(cell, 0, _MapSize.xy-1) + .5) / _MapSize.xy;
                half2 tile = SAMPLE_TEXTURE2D(_BiomeMap, sampler_BiomeMap, uv).rg;
                return half2(floor(tile.r * 255 + .5), tile.g);
            }
            float Hash(float2 p){p=frac(p*float2(.1031,.11369));p+=dot(p,p.yx+19.19);return frac(p.x*p.y);}
            float Noise(float2 p)
            {float2 b=floor(p),t=frac(p);t=t*t*(3-2*t);return lerp(lerp(Hash(b),Hash(b+float2(1,0)),t.x),lerp(Hash(b+float2(0,1)),Hash(b+1),t.x),t.y);}
            half3 Tone(half3 value, half amount) { return lerp(value,dot(value,half3(.2126,.7152,.0722)).xxx,amount); }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 cell=(i.world.xz-_Grid.xy)/_Grid.z;
                float2 noisePoint=(i.world.xz-_Grid.xy)/max(.5,_BiomeNoiseScale);
                float2 warp=(float2(Noise(noisePoint),Noise(noisePoint+float2(37.1,19.7)))*2-1)*_BiomeWarp;
                float2 uv=(cell+warp)/_MapSize.xy;
                half4 a=SAMPLE_TEXTURE2D(_BiomeWeights0,sampler_BiomeWeights0,uv);
                half3 b=SAMPLE_TEXTURE2D(_BiomeWeights1,sampler_BiomeWeights1,uv).rgb;
                // Aquarium walls/floors are structural boundaries: distortion and land
                // feathering must not paint grass over their excavated floor geometry.
                half2 tile = Tile(floor(cell));
                half owner=tile.r,aquarium=step(5.5,owner);a*=1-aquarium;b*=1-aquarium;b.z=aquarium;
                // Cliff rims use the same world-space paint and noise as the plateau.
                // UV1 marks the rim and carries the height along the rock profile.
                half base = tile.g * smoothstep(.015, .27, i.cliff.y);
                half rim = saturate(i.cliff.x);
                half rock = lerp(base, 1, rim) * (1 - smoothstep(.75, .99, i.cliff.y));
                a = lerp(a, half4(0,0,0,1), rock);
                b *= 1-rock;
                half empty=1-step(.0001,dot(a,half4(1,1,1,1))+dot(b,half3(1,1,1)));
                a+=(1-step(.25,abs(half4(0,1,2,3)-owner)))*empty;
                b.xy+=(1-step(.25,abs(half2(4,5)-owner)))*empty;
                half total=max(.0001,dot(a,half4(1,1,1,1))+dot(b,half3(1,1,1)));a/=total;b/=total;
                half3 albedo = SAMPLE_TEXTURE2D(_Biome0,sampler_Biome0,i.world.xz*_UV0.xy+_UV0.zw).rgb*_Tint0.rgb*a.x
                    + Tone(SAMPLE_TEXTURE2D(_Biome1,sampler_Biome1,i.world.xz*_UV1.xy+_UV1.zw).rgb,_Greyscale.x)*_Tint1.rgb*a.y
                    + SAMPLE_TEXTURE2D(_Biome2,sampler_Biome2,i.world.xz*_UV2.xy+_UV2.zw).rgb*_Tint2.rgb*a.z
                    + Tone(SAMPLE_TEXTURE2D(_Biome3,sampler_Biome3,i.world.xz*_UV3.xy+_UV3.zw).rgb,_Greyscale.y)*_Tint3.rgb*a.w
                    + Tone(SAMPLE_TEXTURE2D(_Biome4,sampler_Biome4,i.world.xz*_UV4.xy+_UV4.zw).rgb,_Greyscale.z)*_Tint4.rgb*b.x
                    + Tone(SAMPLE_TEXTURE2D(_Biome5,sampler_Biome5,i.world.xz*_UV5.xy+_UV5.zw).rgb,_Greyscale.w)*_Tint5.rgb*b.y
                    + SAMPLE_TEXTURE2D(_Biome6,sampler_Biome6,i.world.xz*_UV6.xy+_UV6.zw).rgb*_Tint6.rgb*b.z;
                half3 normal = GroundNormal(i);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 lighting = SampleSH(normal) + light.color * saturate(dot(normal,light.direction)) * light.shadowAttenuation;
                return half4(MixFog(albedo*lighting,i.fog),1);
            }
            ENDHLSL
        }
        // Screen effects need the painted surface and rock caps in front of the
        // lower, sloping collision mesh, with the same blended normals as the colour pass.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthNormals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 DepthNormals(Varyings i) : SV_Target
            {
                half3 normal = GroundNormal(i);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(normal);
                    return half4(PackFloat2To888(saturate(oct * .5 + .5)), 0);
                #else
                    return half4(normal, 0);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment DepthOnly
            float DepthOnly(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
