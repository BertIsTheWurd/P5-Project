void ExampleScript_float(float3 Scales, out float4 NewColor)
{
    clamp(Scales.x, 0.0f, 1.0f);
    clamp(Scales.y, 0.0f, 1.0f);
    clamp(Scales.z, 0.0f, 1.0f);
    NewColor = float4(1, 1, 1, 1);
    NewColor.xyz *= Scales;
}