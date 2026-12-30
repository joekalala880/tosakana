// Version 16 (URP): building walls with windows, a real plaster texture on the walls and a real roof texture on top.
// Everything is mapped by world position, so tall and short buildings all get the right number of floors
// and the same texture size without making a new material for each one.
Shader "Tosakana/Building"
{
	Properties
	{
		[MainColor] _Color ("Wall Color", Color) = (1,1,1,1)
		[MainTexture] _MainTex ("Windows (alpha = window)", 2D) = "white" {}
		_Tile ("Window Size (x = 1/width, y = 1/height)", Vector) = (0.2857, 0.303, 0, 0)
		_WallTex ("Wall Texture (plaster, concrete)", 2D) = "grey" {}
		_WallScale ("Wall Texture Size (1/meters)", Float) = 0.25
		_RoofTex ("Roof Texture", 2D) = "grey" {}
		_RoofColor ("Roof Tint", Color) = (1,1,1,1)
		_RoofScale ("Roof Texture Size (1/meters)", Float) = 0.2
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
			float4 _Tile;
			float _WallScale;
			float4 _RoofColor;
			float _RoofScale;
		CBUFFER_END
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off   // Version 17: some map outlines are drawn the other way round: show both sides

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
			TEXTURE2D(_WallTex); SAMPLER(sampler_WallTex);
			TEXTURE2D(_RoofTex); SAMPLER(sampler_RoofTex);
			float _TosakanaNight;   // set by DayNight for all buildings at once (0 = day, 1 = night)

			struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float fogFactor : TEXCOORD2;
			};

			Varyings vert(Attributes input)
			{
				Varyings o;
				VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(input.normalOS);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 n = normalize(i.normalWS);
				float3 an = abs(n);
				float2 uv = an.x > an.z ? i.positionWS.zy : i.positionWS.xy;
				half4 w = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * _Tile.xy);
				float wall = step(an.y, 0.5);
				float win = w.a * wall;

				// The photo texture gives the wall its grain (dirt, cracks); the material color gives the paint
				half3 plaster = SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, uv * _WallScale).rgb;
				half grain = dot(plaster, half3(0.3, 0.59, 0.11));
				half3 wallColor = _Color.rgb * lerp(1.0, grain / 0.55, 0.75);
				half3 roofColor = SAMPLE_TEXTURE2D(_RoofTex, sampler_RoofTex, i.positionWS.xz * _RoofScale).rgb * _RoofColor.rgb;
				half3 albedo = lerp(lerp(roofColor, wallColor, wall), w.rgb * 0.8, win);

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
				s.metallic = 0;
				s.specular = half3(0, 0, 0);
				s.smoothness = win * 0.8 + (1 - wall) * 0.05 + 0.08;
				s.normalTS = half3(0, 0, 1);
				s.occlusion = 1;
				s.alpha = 1;
				s.emission = lerp(w.rgb, half3(1.0, 0.8, 0.45), 0.75) * win * _TosakanaNight;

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
