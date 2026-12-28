#ifndef LBC_ROOMS
#define LBC_ROOMS
// The shine and the soft light of the rooms: one cube picture for each room, taken by Stage.RefreshProbes.
#define LBC_ROOMS_MAX 16
TEXTURECUBE_ARRAY(_LbcRooms); SAMPLER(sampler_LbcRooms);
float4 _LbcRoomMin[LBC_ROOMS_MAX], _LbcRoomMax[LBC_ROOMS_MAX], _LbcRoomEye[LBC_ROOMS_MAX];
float _LbcRoomCount, _LbcRoomMips; float4 _LbcAmbient; // x: share of the general light, y: share of the room's own light

// boxed: the direction is bent so that the picture fits the walls of the room
float3 LbcRooms(float3 ws, float3 dir, float mip, bool boxed)
{
    float3 sum = 0; float total = 0; int n = min((int)_LbcRoomCount, LBC_ROOMS_MAX);
    for (int k = 0; k < n && total < 0.999; k++)
    {
        float3 a = ws - _LbcRoomMin[k].xyz, b = _LbcRoomMax[k].xyz - ws; float3 e = min(a, b);
        float w = min(saturate(min(e.x, min(e.y, e.z)) / 0.5), 1 - total); if (w <= 0) continue;
        float3 v = dir;
        if (boxed) { float3 t = (dir > 0 ? b : a) / max(abs(dir), 1e-4); v = ws + dir * min(t.x, min(t.y, t.z)) - _LbcRoomEye[k].xyz; }
        sum += w * SAMPLE_TEXTURECUBE_ARRAY_LOD(_LbcRooms, sampler_LbcRooms, v, k, mip).rgb; total += w;
    }
    return sum;
}

float3 LbcShine(float3 ws, float3 V, float3 N, BRDFData brdf, float amount)
{
    if (_LbcRoomCount < 0.5) return 0;
    float r = brdf.perceptualRoughness; float f = 1 - saturate(dot(N, V)); f *= f; f *= f;
    return LbcRooms(ws, reflect(-V, N), r * (1.7 - 0.7 * r) * _LbcRoomMips, true) * EnvironmentBRDFSpecular(brdf, f) * amount;
}

float3 LbcSoft(float3 ws, float3 N)
{
    float3 sky = SampleSH(N); if (_LbcRoomCount < 0.5) return sky;
    return sky * _LbcAmbient.x + LbcRooms(ws, N, _LbcRoomMips, false) * _LbcAmbient.y;
}
#endif
