//Sourced from Generated Code from Hue Adjust in ShaderGraph
float3 ShiftHue(float3 inRGB, float offsetDegrees)
{
    // RGB to HSV
    float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    float4 P = lerp(float4(inRGB.bg, K.wz), float4(inRGB.gb, K.xy), step(inRGB.b, inRGB.g));
    float4 Q = lerp(float4(P.xyw, inRGB.r), float4(inRGB.r, P.yzx), step(P.x, inRGB.r));
    float D = Q.x - min(Q.w, Q.y);
    float E = 1e-10;
    float V = (D == 0) ? Q.x : (Q.x + E);
    float3 hsv = float3(abs(Q.z + (Q.w - Q.y) / (6.0 * D + E)), D / (Q.x + E), V);

    float hue = hsv.x + offsetDegrees / 360;
    hsv.x = (hue < 0)
                ? hue + 1
                : (hue > 1)
                ? hue - 1
                : hue;

    // HSV to RGB
    float4 K2 = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    float3 P2 = abs(frac(hsv.xxx + K2.xyz) * 6.0 - K2.www);
    return hsv.z * lerp(K2.xxx, saturate(P2 - K2.xxx), hsv.y);
}

float3 ShiftHSV(float3 inRGB, float3 hsvOffset)
{
    // RGB to HSV
    float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    float4 P = lerp(float4(inRGB.bg, K.wz), float4(inRGB.gb, K.xy), step(inRGB.b, inRGB.g));
    float4 Q = lerp(float4(P.xyw, inRGB.r), float4(inRGB.r, P.yzx), step(P.x, inRGB.r));
    float D = Q.x - min(Q.w, Q.y);
    float E = 1e-10;
    float V = (D == 0) ? Q.x : (Q.x + E);
    float3 hsv = float3(abs(Q.z + (Q.w - Q.y) / (6.0 * D + E)), D / (Q.x + E), V);
    hsv+=hsvOffset;
    hsv.x = (hsv.x < 0)
                ? hsv.x + 1
                : (hsv.x > 1)
                ? hsv.x - 1
                : hsv.x;

    // HSV to RGB
    float4 K2 = float4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    float3 P2 = abs(frac(hsv.xxx + K2.xyz) * 6.0 - K2.www);
    return hsv.z * lerp(K2.xxx, saturate(P2 - K2.xxx), hsv.y);
}

void PositionHash_half(half3 inPos, out half ret)
{
    float3 p = inPos*20;// % 289;
    float x = (34 * p.x + 1) * p.x % 289 + p.y+p.z*(69*p.z+420)*(23*p.z+1);
    x = (34 * x + 1) * x % 289;
    x = frac(x / 41) * 2 - 1;
    ret = x;
}
void PositionHash_float(float3 inPos, out half ret)
{
    ret = frac(((int)(inPos.x*469)^((int)(inPos.y*387))^(int)(inPos.z*321))*.001f);//10*inPos.x;
}

void PositionHash2D_half(half2 inPos, out half ret)
{
    ret = frac(((int)(inPos.x*469)^(int)(inPos.y*321))*.001f);//10*inPos.x;
}
void PositionHash2D_float(float2 inPos, out float ret)
{
    ret = frac(((int)(inPos.x*469)^(int)(inPos.y*321))*.001f);//10*inPos.x;
}