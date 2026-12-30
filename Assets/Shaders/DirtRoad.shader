// Version 19c: Kinshasa's dirt streets (the 1,312 km tagged unpaved in OpenStreetMap, and tracks). Red earth laid by world position,
// two worn wheel tracks, rougher edges, and potholes. When it rains (_TosakanaWet, set by Weather) the earth darkens and shines,
// and water fills the potholes and the wheel tracks. The potholes come from the same formula as RoadFeatures.cs, so a car feels the
// holes you see. They are made up (no map shows Kinshasa's potholes); the streets themselves are the real ones.
Shader "Tosakana/DirtRoad"
{
	Properties
	{
		[MainColor] _Color ("Tint", Color) = (1,1,1,1)
		[MainTexture] _MainTex ("Albedo (photo)", 2D) = "white" {}
		[Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
		_BumpScale ("Normal Strength", Float) = 1
		_Scale ("Texture Size (1/meters)", Float) = 0.33
		_Smoothness ("Smoothness (dry)", Range(0, 1)) = 0.06
		_Potholes ("Potholes (share of 2.5 m cells)", Range(0, 0.5)) = 0.16
	}
	SubShader
	{
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
		LOD 300

		HLSLINCLUDE   // the material settings, the same in every pass (the SRP batcher needs that)
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _Color; float4 _MainTex_ST; float _BumpScale; float _Scale; float _Smoothness; float _Potholes;
		CBUFFER_END
		ENDHLSL
		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile_fog
			#pragma multi_compile _ _FORWARD_PLUS
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			float3 _TosakanaOrigin;
			float _TosakanaWet;
			TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
			TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

			struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
			struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float fogFactor : TEXCOORD2; half4 color : COLOR; };

			// the same as RoadFeatures.Hash (C#): integer hash of a cell, 0..1
			float Hash(int2 c, int k)
			{
				uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663) ^ (uint)(k * 83492791);
				h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
				return (h & 0xFFFFFFu) / 16777216.0;
			}
			// depth of the pothole at a point (0 = none, 1 = the deepest middle), as RoadFeatures.Pothole
			float Pothole(float2 p)
			{
				int2 c = (int2)floor(p / 2.5);
				if (Hash(c, 0) >= _Potholes) return 0;
				float r = 0.35 + 0.5 * Hash(c, 3);
				float2 m = (float2(c) + 0.5) * 2.5 + (float2(Hash(c, 1), Hash(c, 2)) - 0.5) * (2.5 - 2.0 * r);
				float d = length((p - m) * float2(1.0, 1.35)) / r;   // a little longer than wide
				return saturate(1.0 - d * d);
			}

			Varyings vert(Attributes input)
			{
				Varyings o;
				VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
				o.positionCS = p.positionCS; o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(input.normalOS);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.color = input.color;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 wp = i.positionWS + _TosakanaOrigin;
				float2 uv = wp.xz * _Scale;
				half3 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
				half3 far = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * 0.083).rgb;
				half3 albedo = (tex * 0.7 + far * 0.3) * _Color.rgb;
				// across the street: 0 = left edge, 1 = right edge (WorldMesher puts it in the vertex color)
				float a = i.color.r;
				float tracks = exp(-pow((abs(a - 0.5) - 0.2) / 0.07, 2));   // two wheel tracks, 20 % either side of the middle
				float edge = smoothstep(0.38, 0.5, abs(a - 0.5));            // grass and loose earth at the sides
				albedo *= lerp(1.0, 0.82, tracks);                           // packed earth: darker
				albedo = lerp(albedo, albedo * half3(0.85, 0.95, 0.75), edge * 0.6);
				float hole = Pothole(wp.xz) * (1.0 - edge);
				albedo *= lerp(1.0, 0.62, smoothstep(0.0, 0.5, hole));       // the shadowed hollow
				half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale * (1.0 + hole * 2.0));
				float3 n = normalize(float3(t.x, t.z, t.y));
				// rain: wet earth is darker and shines; water stands in the holes and the tracks (mud)
				float wet = saturate(_TosakanaWet);
				float water = wet * saturate(smoothstep(0.15, 0.45, hole) + tracks * smoothstep(0.5, 1.0, wet) * 0.8);
				albedo *= lerp(1.0, 0.6, wet);
				albedo = lerp(albedo, half3(0.20, 0.13, 0.09), water * 0.85);   // muddy red-brown water
				n = normalize(lerp(n, float3(0, 1, 0), water));                  // flat water
				float gloss = lerp(lerp(_Smoothness, 0.55, wet), 0.93, water);

				InputData d = (InputData)0;
				d.positionWS = i.positionWS; d.positionCS = i.positionCS; d.normalWS = n;
				d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
				d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
				d.fogCoord = i.fogFactor; d.bakedGI = SampleSH(n);
				d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				d.shadowMask = half4(1, 1, 1, 1);
				SurfaceData s = (SurfaceData)0;
				s.albedo = albedo; s.smoothness = gloss; s.normalTS = half3(0, 0, 1); s.occlusion = 1; s.alpha = 1;
				s.specular = 0; s.metallic = 0;
				half4 c = UniversalFragmentPBR(d, s);
				c.rgb = MixFog(c.rgb, i.fogFactor);
				return half4(c.rgb, 1);
			}
			ENDHLSL
		}
		// (own passes, not UsePass from Lit: see SharedPasses.hlsl)
		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode"="ShadowCaster" }
			ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex ShadowVert
			#pragma fragment ShadowFrag
			#pragma multi_compile_instancing
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#define TOSAKANA_SHADOW
			#include "SharedPasses.hlsl"
			ENDHLSL
		}
		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode"="DepthOnly" }
			ZWrite On ColorMask R Cull [_Cull]
			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex DepthVert
			#pragma fragment DepthFrag
			#pragma multi_compile_instancing
			#include "SharedPasses.hlsl"
			ENDHLSL
		}
		Pass
		{
			Name "DepthNormals"
			Tags { "LightMode"="DepthNormals" }
			ZWrite On Cull [_Cull]
			HLSLPROGRAM
			#pragma target 3.0
			#pragma vertex NormalsVert
			#pragma fragment NormalsFrag
			#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
			#pragma multi_compile_instancing
			#include "SharedPasses.hlsl"
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
