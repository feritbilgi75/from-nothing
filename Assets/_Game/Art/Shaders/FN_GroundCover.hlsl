// From Nothing - ground-cover field shared by the terrain shader and the C# grass placement (GroundCoverField.cs has
// a bit-for-bit port of these functions): where meadow grass grows thickly vs. where soil shows through, so the
// terrain shows bare earth exactly where the instanced grass thins out.
#ifndef FN_GROUNDCOVER_INCLUDED
#define FN_GROUNDCOVER_INCLUDED

float FN_GCHash(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float FN_GCNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = FN_GCHash(i), b = FN_GCHash(i + float2(1, 0)), c = FN_GCHash(i + float2(0, 1)), d = FN_GCHash(i + float2(1, 1));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

// 0 = bare soil patch, 1 = thick sward. Two octaves: 23 m patches with 7 m ragged edges.
float FN_GrassCover(float2 xz)
{
    float n = FN_GCNoise(xz / 23.0 + float2(17.3, 5.1)) * 0.7 + FN_GCNoise(xz / 7.0 + float2(3.7, 41.9)) * 0.3;
    return smoothstep(0.28, 0.5, n);
}

#endif
