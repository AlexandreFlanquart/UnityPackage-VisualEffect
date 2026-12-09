#ifndef MUP_OCCLUSION_REVEAL_INCLUDED
#define MUP_OCCLUSION_REVEAL_INCLUDED

// Globals set by OcclusionRevealTarget: feet (xy) and body circle (xy center, z radius).
float4 _OcclusionFeet;
float4 _OcclusionCenter;

static const float OcclusionMinEdge = 1e-4;

// xy = world position of the vertex, z = how far the target is behind this sprite's base (0..1).
float3 OcclusionVertexData(float3 positionOS, half depthBlend)
{
    float3 positionWS = TransformObjectToWorld(positionOS);
    float baseY = TransformObjectToWorld(float3(0, 0, 0)).y;
    float behind = smoothstep(0, max(depthBlend, OcclusionMinEdge), _OcclusionFeet.y - baseY);
    return float3(positionWS.xy, behind);
}

half OcclusionAlpha(float3 occlusion, half minAlpha, half softness)
{
    float radius = _OcclusionCenter.z;
    float edge = max(softness, OcclusionMinEdge);
    half hole = 1 - smoothstep(radius - edge, radius, distance(occlusion.xy, _OcclusionCenter.xy));
    return lerp(1, minAlpha, occlusion.z * hole);
}

#endif
