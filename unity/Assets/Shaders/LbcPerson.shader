// Living people: one picture set for a whole person (colour with cut-out, relief with roughness, dye mask).
// Dyes: red = top, green = trousers or skirt, blue = hair, alpha = skin. Models come from tools/blender/cast.py.
Shader "LBC/Person"
{
    Properties
    {
        _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _BaseMap("Picture", 2D) = "white" {}
        [NoScaleOffset] _NormalMap("Relief, blue = roughness", 2D) = "bump" {}
        [NoScaleOffset] _MaskMap("Dye mask", 2D) = "black" {}
        _TintTop("Top", Color) = (0.5, 0.25, 0.3, 1)
        _TintLow("Trousers", Color) = (0.2, 0.22, 0.28, 1)
        _TintHair("Hair", Color) = (0.24, 0.17, 0.13, 1)
        _TintSkin("Skin", Color) = (1, 1, 1, 1)
        _NormalStrength("Relief strength", Float) = 1
        _Highlight("Highlight", Color) = (1, 0.8, 0.3, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _BaseMap_ST, _TintTop, _TintLow, _TintHair, _TintSkin, _Highlight;
            float _NormalStrength;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap); TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        void Cut(float2 uv) { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - 0.4); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 4.5
            // the room lights; OpenGL (Linux) has them only when asked
            #pragma require cubearray
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            // no screen space contact shade on people: on skin it broke up into dark blotches at the neck (user, 2026-12-25)
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LbcRooms.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; };
            V Vert(A i) { V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; return o; }

            float3 Bump(float3 N, float3 ws, float2 uv, float2 xy)
            {
                float3 t = float3(xy * _NormalStrength, sqrt(saturate(1 - dot(xy, xy))));
                float3 dp1 = ddx(ws), dp2 = ddy(ws); float2 du1 = ddx(uv), du2 = ddy(uv);
                float3 a = cross(dp2, N), b = cross(N, dp1);
                float3 T = a * du1.x + b * du2.x, B = a * du1.y + b * du2.y;
                float k = rsqrt(max(max(dot(T, T), dot(B, B)), 1e-14));
                float3 r = normalize(T * k * t.x + B * k * t.y + N * t.z);
                return dot(r, N) > 0 ? r : N;
            }

            half4 Frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                // the edge of hair stays one pixel wide; four samples a pixel turn it into a soft one
                float alpha = saturate((tex.a - 0.4) / max(fwidth(tex.a), 0.001) + 0.5); clip(alpha - 0.02);
                float4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv); float3 r = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv).xyz;
                float3 albedo = tex.rgb; float3 dye = 1;
                dye = lerp(dye, 4 * _TintTop.rgb, m.r); dye = lerp(dye, 4 * _TintLow.rgb, m.g); dye = lerp(dye, 4 * _TintHair.rgb, m.b); dye = lerp(dye, _TintSkin.rgb, m.a);
                albedo = min(albedo * dye, 0.9) * _BaseColor.rgb;

                float3 N = normalize(IS_FRONT_VFACE(face, i.n, -i.n)); N = Bump(N, i.ws, i.uv, r.xy * 2 - 1);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = N; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = 1; d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.bakedGI = LbcSoft(i.ws, N);
                // light that went into the skin comes out again a little reddish, also where no lamp reaches
                d.bakedGI += m.a * float3(0.20, 0.06, 0.03) * SampleSH(-N * 0.3 + d.viewDirectionWS * 0.3);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.smoothness = 1 - r.z; s.occlusion = 1; s.alpha = 1;
                float3 c = UniversalFragmentPBR(d, s).rgb; { BRDFData own; InitializeBRDFData(s, own); c = clamp(c + LbcShine(i.ws, d.viewDirectionWS, N, own, 1), 0, 64); }
                // a table lamp hangs 70 cm over a standing head: above .55 the light grows ever slower and ends below white, the colour stays (user, 2026-12-25)
                float top = max(c.r, max(c.g, c.b)); if (top > 0.55) c *= (0.55 + 0.4 * (1 - exp((0.55 - top) / 0.4))) / top;
                c = lerp(c, _Highlight.rgb, _Highlight.a * (0.3 + 0.7 * pow(1 - saturate(dot(N, d.viewDirectionWS)), 2)));
                return half4(c, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A i)
            {
                float3 ws = TransformObjectToWorld(i.pos.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                V o; o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l))); o.uv = i.uv; return o;
            }
            half4 Frag(V i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half Frag(V i) : SV_Target { Cut(i.uv); return i.cs.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; };
            V Vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; return o; }
            half4 Frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target { Cut(i.uv); return half4(normalize(IS_FRONT_VFACE(face, i.n, -i.n)), 0); }
            ENDHLSL
        }
    }
}
