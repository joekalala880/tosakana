// Version 20 (staging): Kinshasa facades drawn by the shader, on the same plain walls (no new geometry, no new textures).
// It keeps the properties of Tosakana/Building, so a material can switch shader and still work; the extra ones are optional.
// Every wall is cut into bays (_Tile.x = 1/bay width) and floors (_Tile.y = 1/floor height), by world position.
// Each window: a recess with real depth (parallax), a painted frame, a sill, and a shadow from the sun under the lintel.
// Per window, at random: open glass (curtains, lit at night), closed louvred shutters, an AC unit with a rust streak.
// Styles (_Style): 0 cite house (plaster, small windows, shutters), 1 colonial Gombe (tall shuttered windows, deep reveals),
//                  2 modernist tower (concrete slabs and fins: brise-soleil, deep sun shadows), 3 glass tower (curtain wall).
// Grime: vertical rain streaks, darker under sills and AC units, red dust on the lower walls (by world height above _TosakanaGround).
Shader "Tosakana/Facade"
{
	Properties
	{
		[MainColor] _Color ("Wall Color", Color) = (1,1,1,1)
		[MainTexture] _MainTex ("(unused, kept for Tosakana/Building)", 2D) = "white" {}
		_Tile ("Bay and floor (x = 1/bay width, y = 1/floor height)", Vector) = (0.2857, 0.303, 0, 0)
		_WallTex ("Wall Texture (plaster, concrete)", 2D) = "grey" {}
		_WallScale ("Wall Texture Size (1/meters)", Float) = 0.25
		_RoofTex ("Roof Texture", 2D) = "grey" {}
		_RoofColor ("Roof Tint", Color) = (1,1,1,1)
		_RoofScale ("Roof Texture Size (1/meters)", Float) = 0.2
		_Style ("Style (0 house, 1 colonial, 2 modernist, 3 glass)", Float) = 0
		_FrameColor ("Frame and shutter paint", Color) = (0.93,0.92,0.88,1)
		_Grime ("Grime amount", Range(0,1)) = 0.6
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
			float _Style;
			float4 _FrameColor;
			float _Grime;
		CBUFFER_END
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode"="UniversalForward" }
			Cull Off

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

			TEXTURE2D(_WallTex); SAMPLER(sampler_WallTex);
			TEXTURE2D(_RoofTex); SAMPLER(sampler_RoofTex);
			float _TosakanaNight;    // DayNight: 0 day, 1 night
			float _TosakanaWet;      // Weather: 0 dry, 1 soaked
			float _TosakanaGround;   // the street level near the camera (m); 0 if not set

			struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float fogFactor : TEXCOORD2;
				float4 paint : TEXCOORD3;   // V20 step 4: a painted shop front (alpha 0.4) from the streamed world's mesher
			};

			Varyings vert(Attributes input)
			{
				Varyings o;
				VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
				o.positionCS = p.positionCS;
				o.positionWS = p.positionWS;
				o.normalWS = TransformObjectToWorldNormal(input.normalOS);
				o.fogFactor = ComputeFogFactor(p.positionCS.z);
				o.paint = input.color;
				return o;
			}

			float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
			float noise1(float2 p)
			{
				float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
				return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x), lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
			}
			// 1 inside the rectangle [lo, hi] (soft edge w in cell units)
			float box(float2 p, float2 lo, float2 hi, float w)
			{
				float2 a = smoothstep(lo - w, lo + w, p) * (1 - smoothstep(hi - w, hi + w, p));
				return a.x * a.y;
			}
			// How far a ledge of depth d sticking out of the wall throws its shadow down the wall (m), for the main light
			float shadowDrop(float3 L, float3 n, float d)
			{
				float facing = dot(L.xz, n.xz);                  // light coming onto this wall (horizontal part)
				return facing > 0.02 ? d * saturate(L.y) / facing : 0;   // light behind the wall: the wall is in shade anyway
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 n = normalize(i.normalWS);
				float wall = step(abs(n.y), 0.5);
				float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
				Light sun = GetMainLight();
				float3 L = sun.direction;

				// wall frame: u along the wall, v up
				float2 tdir = normalize(float2(-n.z, n.x) + 1e-5);
				float u = dot(i.positionWS.xz, tdir);
				float v = i.positionWS.y;
				float bay = 1.0 / max(_Tile.x, 0.05), flo = 1.0 / max(_Tile.y, 0.05);
				int style = (int)round(_Style);
				if (style == 3) bay *= 0.5;                       // glass towers: narrow curtain-wall panels
				float2 cellId = floor(float2(u / bay, v / flo));
				float2 c = frac(float2(u / bay, v / flo));         // 0..1 inside the bay and floor
				float wallId = hash21(round(float2(dot(i.positionWS.xz, n.xz), n.x * 7 + n.z * 13)));   // one value per wall face
				float r1 = hash21(cellId + wallId * 31.7), r2 = hash21(cellId.yx + wallId * 17.3 + 3.1), r3 = hash21(cellId * 1.7 + 9.2);
				float floorR = hash21(float2(cellId.y, wallId * 11.0));

				// window shape per style (cell units)
				float2 wlo, whi; float depth;
				if (style == 0)      { wlo = float2(0.3, 0.32); whi = float2(0.7, 0.78); depth = 0.08; }
				else if (style == 1) { wlo = float2(0.27, 0.18); whi = float2(0.73, 0.86); depth = 0.18; }
				else if (style == 2) { wlo = float2(0.15, 0.34); whi = float2(0.85, 0.86); depth = 0.22; }
				else                 { wlo = float2(0.04, 0.24); whi = float2(0.96, 0.96); depth = 0.05; }
				// some cite walls have no window in this bay
				float noWin = (style == 0 && r1 < 0.18) ? 1 : 0;

				// parallax: where the view ray hits the back of the recess (the glass), in cell units
				float3 tangent = float3(tdir.x, 0, tdir.y);
				float vx = dot(V, tangent), vy = V.y, vz = max(dot(V, n), 0.35);
				float2 shift = float2(vx, vy) / vz * depth / float2(bay, flo);
				float2 g = c - shift;                                       // the glass plane point seen through the opening
				float opening = box(c, wlo, whi, 0.004) * (1 - noWin);
				float glassSeen = opening * box(g, wlo, whi, 0.004);
				float reveal = opening * (1 - glassSeen);                     // the side of the recess

				// frame and sill
				float frameW = style == 3 ? 0.012 : 0.035;
				float frame = (box(c, wlo - frameW, whi + frameW, 0.003) - opening) * (1 - noWin);
				float sill = (style <= 1) ? box(c, float2(wlo.x - 0.05, wlo.y - 0.05), float2(whi.x + 0.05, wlo.y), 0.003) * (1 - noWin) : 0;

				// what fills the window
				float shutter = (style <= 1 && r2 < (style == 1 ? 0.55 : 0.35)) ? 1 : 0;
				float acShare = style == 2 ? 0.45 : (style == 1 ? 0.18 : 0.14);   // references: AC units on most Gombe tower windows
				float ac = (style != 3 && r3 < acShare && noWin < 0.5) ? 1 : 0;
				float acBox = ac * box(c, float2(whi.x - 0.02, wlo.y + 0.02), float2(min(whi.x + 0.26, 0.99), wlo.y + 0.24), 0.004);

				// sun shadows: under the lintel (the recess) and under the floor slab (modernist)
				float lit = 1;
				float inWin = (c.y - wlo.y) / (whi.y - wlo.y);
				float dropWin = shadowDrop(L, n, depth) / flo / (whi.y - wlo.y);
				lit *= lerp(1, 1 - saturate((1 - inWin) < dropWin ? 1 : 0) * 0.75, glassSeen + reveal);
				if (style == 2)
				{
					float slabTop = 1.0 - 0.06;                                // the slab edge at the top of each floor
					float drop = shadowDrop(L, n, 0.6) / flo;
					lit *= 1 - 0.6 * step(slabTop - c.y, drop) * step(c.y, slabTop);
				}
				float acShadow = ac * box(c, float2(whi.x - 0.02, wlo.y - 0.10), float2(min(whi.x + 0.26, 0.99), wlo.y + 0.02), 0.01);

				// grime: rain streaks run down from sills and the top, darker low down, red dust at street level
				float streak = noise1(float2(u * 3.1, v * 0.18)) * noise1(float2(u * 0.7 + 5, v * 0.05));
				float underSill = (style <= 1) ? box(c, float2(wlo.x - 0.02, wlo.y - 0.35), float2(whi.x + 0.02, wlo.y - 0.04), 0.06) : 0;
				float rust = ac * box(c, float2(whi.x + 0.04, 0.0), float2(whi.x + 0.12, wlo.y), 0.02) * (0.5 + 0.5 * noise1(float2(u * 9, v * 2)));
				float height = v - _TosakanaGround;
				float dust = saturate(1 - height / 1.2) * (0.6 + 0.4 * noise1(float2(u * 0.8, 2)));
				float grime = saturate(_Grime * (streak * 0.7 + underSill * 0.35 + rust * 0.8));

				// colors
				half3 plaster = SAMPLE_TEXTURE2D(_WallTex, sampler_WallTex, float2(u, v) * _WallScale).rgb;
				half grain = dot(plaster, half3(0.3, 0.59, 0.11));
				float fade = 0.88 + 0.12 * floorR;                         // repainted floors don't match
				half3 wallColor = _Color.rgb * lerp(1.0, grain / 0.55, 0.75) * fade;
				// V20 step 4: painted shop front band (any other vertex colour, or none, is plain wall); the paint is old and patchy
				float shop = step(abs(i.paint.a - 0.4), 0.06);
				wallColor = lerp(wallColor, i.paint.rgb * lerp(1.0, grain / 0.55, 0.5) * (0.85 + 0.3 * noise1(float2(u * 0.9, v * 1.7))), shop);
				if (style == 2)   // concrete fins between bays, and the balcony band along each floor (light painted concrete)
				{
					float fin = 1 - box(c, float2(0.05, -1), float2(0.95, 2), 0.004);
					float band = 1 - smoothstep(0.20, 0.215, c.y);
					wallColor = lerp(wallColor, wallColor * 1.12, max(fin, band));
					wallColor *= 1 - 0.35 * smoothstep(0.17, 0.2, c.y) * (1 - smoothstep(0.2, 0.26, c.y));   // shadow line under the band edge
				}
				wallColor *= 1 - 0.45 * grime;
				wallColor = lerp(wallColor, half3(0.55, 0.30, 0.18) * (0.7 + 0.3 * grain), dust * 0.7);   // Kinshasa red earth

				half3 frameColor = _FrameColor.rgb * (style == 3 ? 0.35 : 1) * (1 - 0.35 * grime);
				half3 shutterPaint = lerp(half3(0.20, 0.36, 0.28), half3(0.32, 0.42, 0.55), step(0.5, floorR));   // green or blue shutters
				shutterPaint = lerp(shutterPaint, half3(0.45, 0.33, 0.22), step(0.8, r2 * 1.3));                  // some brown wood
				float louvre = 0.75 + 0.25 * sin(c.y * flo * 35);
				half3 shutterColor = shutterPaint * louvre;

				float curtain = r1;
				half3 interior = lerp(half3(0.05, 0.06, 0.07), lerp(half3(0.35, 0.30, 0.25), half3(0.55, 0.18, 0.15), step(0.6, curtain)), step(0.35, curtain) * 0.6);
				half3 glassTint = style == 3 ? lerp(half3(0.18, 0.28, 0.36), half3(0.12, 0.2, 0.2), step(0.5, wallId)) : half3(0.12, 0.14, 0.15);
				half3 glassColor = lerp(interior, glassTint, style == 3 ? 0.8 : 0.45);
				half3 acColor = half3(0.78, 0.78, 0.75) * (0.85 + 0.15 * sin(c.x * bay * 60));

				half3 roofColor = SAMPLE_TEXTURE2D(_RoofTex, sampler_RoofTex, i.positionWS.xz * _RoofScale).rgb * _RoofColor.rgb;

				float isShut = glassSeen * shutter;
				float isGlass = glassSeen * (1 - shutter);
				half3 albedo = wallColor;
				albedo = lerp(albedo, wallColor * 0.88, reveal);
				albedo = lerp(albedo, frameColor, saturate(frame + sill));
				albedo = lerp(albedo, shutterColor, isShut);
				albedo = lerp(albedo, glassColor, isGlass);
				albedo *= 1 - 0.5 * acShadow;
				albedo = lerp(albedo, acColor, acBox);
				albedo *= lit;
				albedo = lerp(roofColor, albedo, wall);

				// wet walls get darker
				albedo *= 1 - 0.25 * _TosakanaWet * wall;

				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalWS = n;
				inputData.viewDirectionWS = V;
				inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
				inputData.fogCoord = i.fogFactor;
				inputData.bakedGI = SampleSH(n);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				inputData.shadowMask = half4(1, 1, 1, 1);

				SurfaceData s = (SurfaceData)0;
				s.albedo = albedo;
				s.metallic = 0;
				s.specular = half3(0, 0, 0);
				s.smoothness = wall * (isGlass * (style == 3 ? 0.95 : 0.85) + acBox * 0.3 + 0.06 + 0.3 * _TosakanaWet) + (1 - wall) * 0.05;
				s.normalTS = half3(0, 0, 1);
				s.occlusion = 1 - 0.25 * reveal;
				s.alpha = 1;
				// at night some rooms are lit (warm bulbs, cold tubes), and shops behind shutters glow a little
				float on = step(0.55, hash21(cellId * 0.37 + wallId * 5.0)) * _TosakanaNight * wall;
				half3 bulb = lerp(half3(1.0, 0.72, 0.4), half3(0.75, 0.85, 1.0), step(0.7, r3));
				s.emission = bulb * on * (isGlass * 0.9 + isShut * 0.12);
				// V20: glass reflects the sky (the game has no reflection probes in the streets, so without this every window
				// is a black hole): a simple sky / ground colour by the reflected ray, stronger at grazing angles; faded at night
				float3 R = reflect(-V, n);
				half3 skyR = R.y > 0 ? lerp(half3(0.58, 0.63, 0.68), half3(0.28, 0.40, 0.58), saturate(R.y * 1.6)) : lerp(half3(0.62, 0.55, 0.48), half3(0.42, 0.33, 0.26), saturate(-R.y * 3));
				float fres = 0.04 + 0.96 * pow(1 - saturate(dot(n, V)), 5);
				float reflK = ((style == 3 ? 0.38 : (style == 2 ? 0.24 : 0.18)) + 0.18 * fres) * (0.75 + 0.5 * r1);   // (each pane a bit different)
				s.emission += skyR * isGlass * reflK * (1 - 0.85 * _TosakanaNight) * lerp(1, lit, 0.5);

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
