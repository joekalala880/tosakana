// Version 18 (URP): one material for many colors: the color of each vertex is the surface color.
// Used for the Gombe crowd and traffic, whose parts are fused into one mesh per person or car (CrowdBaker),
// so a whole person draws once instead of about 34 times, and looks exactly as before.
Shader "Tosakana/VertexColorLit"
{
	Properties
	{
		[MainColor] _Color ("Tint", Color) = (1,1,1,1)
		[MainTexture] _MainTex ("Albedo (photo)", 2D) = "white" {}
		[Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
		_BumpScale ("Normal Strength", Float) = 1
		_Scale ("Texture Size (1/meters)", Float) = 0.25
		_Smoothness ("Smoothness", Range(0, 1)) = 0.1
		_People ("A person: the soft light of the detailed people (0 or 1)", Float) = 0
		[Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
	}
	SubShader
	{
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
		LOD 300

		HLSLINCLUDE   // the material settings, the same in every pass (the SRP batcher needs that)
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		CBUFFER_START(UnityPerMaterial)
			float4 _Color;
			float4 _MainTex_ST;
			float _BumpScale;
			float _Scale;
			float _Smoothness;
			float _People;
		CBUFFER_END
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull [_Cull]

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

			TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
			TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

			// set by MetaHumanCast.SoftLight, the same values PersonLit takes
			float4 _PeopleSHAr, _PeopleSHAg, _PeopleSHAb, _PeopleSHBr, _PeopleSHBg, _PeopleSHBb, _PeopleSHC;
			half3 PeopleLight(float3 n)
			{
				float4 a = float4(n, 1), b = n.xyzz * n.yzzx;
				return max(0, float3(dot(_PeopleSHAr, a), dot(_PeopleSHAg, a), dot(_PeopleSHAb, a)) + float3(dot(_PeopleSHBr, b), dot(_PeopleSHBg, b), dot(_PeopleSHBb, b)) + _PeopleSHC.rgb * (n.x * n.x - n.y * n.y));
			}

			struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float fogFactor : TEXCOORD2;
				half4 color : COLOR;
			};

			Varyings vert(Attributes input)
			{
				Varyings o;
				VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(input.normalOS);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.color = input.color;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 n = normalize(i.normalWS);
				half3 albedo = i.color.rgb * _Color.rgb;
				float3 normalWS = n;

				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalWS = normalWS;
				inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
				inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
				inputData.fogCoord = i.fogFactor;
				inputData.bakedGI = _People * _PeopleSHC.w > 0.5 ? PeopleLight(normalWS) : SampleSH(normalWS);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData s = (SurfaceData)0;
				s.albedo = albedo;
				s.smoothness = _Smoothness;
				s.normalTS = half3(0, 0, 1);
				s.occlusion = 1;
				s.alpha = 1;

				half4 color = UniversalFragmentPBR(inputData, s);
				color.rgb = MixFog(color.rgb, i.fogFactor);
				return half4(color.rgb, 1);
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
