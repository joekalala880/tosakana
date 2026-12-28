// V20 step 4: the plaster shell and roof sheets of the detailed houses (HouseKit), each house with its own commune colour
// read per instance (_Tint), so a thousand houses of every colour still draw in one instanced call. _Replace 0: the
// texture times the tint (plaster); 1: the tint alone (painted roof sheets). Shadows are drawn by the plain URP Lit
// materials (HouseKit), so this shader only has the camera passes.
Shader "Tosakana/HouseTint"
{
	Properties
	{
		[MainTexture] _BaseMap ("Texture", 2D) = "white" {}
		[MainColor] _BaseColor ("Color", Color) = (1,1,1,1)
		_Replace ("Tint replaces the colour", Range(0,1)) = 0
		_Smoothness ("Smoothness", Range(0,1)) = 0.18
	}
	SubShader
	{
		Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
		LOD 300

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Back

			HLSLPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
			#pragma multi_compile_fragment _ _SHADOWS_SOFT
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
			#pragma multi_compile_fog
			#pragma multi_compile _ _FORWARD_PLUS

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _BaseMap_ST;
				float4 _BaseColor;
				float _Replace;
				float _Smoothness;
			CBUFFER_END
			TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
			float _TosakanaWet;

			UNITY_INSTANCING_BUFFER_START(Houses)
				UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
			UNITY_INSTANCING_BUFFER_END(Houses)

			struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float2 uv : TEXCOORD2;
				float fogFactor : TEXCOORD3;
				nointerpolation float4 tint : TEXCOORD4;
			};

			Varyings vert(Attributes input)
			{
				UNITY_SETUP_INSTANCE_ID(input);
				Varyings o;
				VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(input.normalOS);
				o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.tint = UNITY_ACCESS_INSTANCED_PROP(Houses, _Tint);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 n = normalize(i.normalWS);
				half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
				half3 tint = i.tint.a > 0 ? i.tint.rgb : half3(1, 1, 1);   // (no tint given: as the plain material)
				half3 albedo = lerp(baseCol * tint, i.tint.a > 0 ? tint : baseCol, _Replace);
				albedo *= 1 - 0.2 * _TosakanaWet;

				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalWS = n;
				inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
				inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
				inputData.fogCoord = i.fogFactor;
				inputData.bakedGI = SampleSH(n);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData s = (SurfaceData)0;
				s.albedo = albedo;
				s.smoothness = _Smoothness + 0.3 * _TosakanaWet;
				s.normalTS = half3(0, 0, 1);
				s.occlusion = 1;
				s.alpha = 1;
				half4 color = UniversalFragmentPBR(inputData, s);
				color.rgb = MixFog(color.rgb, i.fogFactor);
				return half4(color.rgb, 1);
			}
			ENDHLSL
		}

		UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
		UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
