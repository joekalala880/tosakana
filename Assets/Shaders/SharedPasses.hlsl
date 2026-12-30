// The shadow, depth and depth-and-normals passes of Tosakana's own solid shaders (29 Dec 2026).
// They were borrowed from URP/Lit with UsePass. Lit's passes have Lit's own list of material settings, not ours, and when the passes of
// one shader disagree about that list Unity's SRP batcher leaves the whole shader out: every wall, road, car and person was sent alone.
// Same result as Lit's passes for a solid surface without a normal map. The shader's HLSLINCLUDE has Core.hlsl and UnityPerMaterial.
#ifndef TOSAKANA_SHARED_PASSES
#define TOSAKANA_SHARED_PASSES

struct PlainIn { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct PlainOut { float4 positionCS : SV_POSITION; };
struct NormalOut { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };

#if defined(TOSAKANA_SHADOW)
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"   // (Shadows.hlsl needs its LerpWhiteTo)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection;
float3 _LightPosition;
PlainOut ShadowVert(PlainIn i)
{
	PlainOut o; UNITY_SETUP_INSTANCE_ID(i);
	float3 p = TransformObjectToWorld(i.positionOS.xyz), n = TransformObjectToWorldNormal(i.normalOS);
	#if _CASTING_PUNCTUAL_LIGHT_SHADOW
		float3 l = normalize(_LightPosition - p);
	#else
		float3 l = _LightDirection;
	#endif
	o.positionCS = TransformWorldToHClip(ApplyShadowBias(p, n, l));
	#if UNITY_REVERSED_Z
		o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
	#else
		o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
	#endif
	return o;
}
half4 ShadowFrag(PlainOut i) : SV_Target { return 0; }
#endif

PlainOut DepthVert(PlainIn i) { PlainOut o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
half DepthFrag(PlainOut i) : SV_Target { return i.positionCS.z; }

NormalOut NormalsVert(PlainIn i)
{
	NormalOut o; UNITY_SETUP_INSTANCE_ID(i);
	o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = half3(TransformObjectToWorldNormal(i.normalOS));
	return o;
}
half4 NormalsFrag(NormalOut i) : SV_Target
{
	#if defined(_GBUFFER_NORMALS_OCT)
		float2 q = saturate(PackNormalOctQuadEncode(normalize(i.normalWS)) * 0.5 + 0.5);
		return half4(PackFloat2To888(q), 0);
	#else
		return half4(NormalizeNormalPerPixel(i.normalWS), 0);
	#endif
}
#endif
