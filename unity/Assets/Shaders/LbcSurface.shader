// The one surface shader of the casino: baked room light, live lamps with shadows, polished floors that
// mirror the room, printed felts and glowing screens. Made for the models of tools/blender.
Shader "LBC/Surface"
{
    Properties
    {
        _BaseColor("Colour", Color) = (0.8, 0.8, 0.8, 1)
        _BaseMap("Picture", 2D) = "white" {}
        _UvScale("Picture scale", Float) = 1
        [NoScaleOffset] _NormalMap("Relief", 2D) = "bump" {}
        _HasNormal("Has relief", Float) = 0
        _NormalStrength("Relief strength", Float) = 1
        _Metallic("Metal", Range(0, 1)) = 0
        _Roughness("Rough", Range(0, 1)) = 0.5
        [NoScaleOffset] _RoughMap("Rough picture, 0.5 = as set", 2D) = "gray" {}
        _HasRough("Has rough picture", Float) = 0
        [HDR] _Emission("Glow", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _EmissionMap("Glow picture", 2D) = "white" {}
        _GlowScale("Glow strength", Float) = 1
        [NoScaleOffset] _Lightmap("Baked light", 2D) = "black" {}
        _HasLightmap("Has baked light", Float) = 0
        _Reflect("Floor mirror", Range(0, 1)) = 0
        _CanvasGlow("Screen glow", Float) = 0
        _Unlit("Unlit", Float) = 0
        _Highlight("Highlight", Color) = (1, 0.8, 0.3, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        _Src("Src", Float) = 1
        _Dst("Dst", Float) = 0
        _ZWrite("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _BaseMap_ST, _Emission, _Highlight;
            float _UvScale, _HasNormal, _NormalStrength, _Metallic, _Roughness, _GlowScale, _HasLightmap, _Reflect, _CanvasGlow, _Unlit, _HasRough;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        TEXTURE2D(_RoughMap); // read with the sampler of the picture
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_Lightmap); SAMPLER(sampler_Lightmap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Src] [_Dst], One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]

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
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "LbcRooms.hlsl"

            TEXTURE2D(_LbcMirror); SAMPLER(sampler_LbcMirror);
            float _LbcMirrorOn; float4 _LbcKey; // table lamp: place and reach, reach < 0 when off

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; float2 uv2 : TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V Vert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.uv2 = i.uv2;
                return o;
            }

            float3 Bump(float3 N, float3 ws, float2 uv)
            {
                float3 t = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv).xyz * 2 - 1; t.xy *= _NormalStrength;
                float3 dp1 = ddx(ws), dp2 = ddy(ws); float2 du1 = ddx(uv), du2 = ddy(uv);
                float3 a = cross(dp2, N), b = cross(N, dp1);
                float3 T = a * du1.x + b * du2.x, B = a * du1.y + b * du2.y;
                float k = rsqrt(max(max(dot(T, T), dot(B, B)), 1e-14));
                float3 r = normalize(T * k * t.x + B * k * t.y + N * t.z);
                return dot(r, N) > 0 ? r : N;
            }

            half4 Frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float2 uv = i.uv * _UvScale;
                float4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                float3 albedo = tex.rgb * _BaseColor.rgb; float alpha = tex.a * _BaseColor.a;
                float3 glow = _Emission.rgb * SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb * _GlowScale + albedo * _CanvasGlow;
                if (_Unlit > 0.5) return half4(albedo + glow, alpha);

                float3 N = normalize(IS_FRONT_VFACE(face, i.n, -i.n)), Ng = N;
                if (_HasNormal > 0.5) N = Bump(N, i.ws, uv);

                float rough = _Roughness;
                if (_HasRough > 0.5) rough = saturate(rough * 2 * SAMPLE_TEXTURE2D(_RoughMap, sampler_BaseMap, uv).r);

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.positionCS = i.cs; d.normalWS = N; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = 1;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws);
                float occ = 1;
                if (_HasLightmap > 0.5)
                {
                    float3 s = SAMPLE_TEXTURE2D(_Lightmap, sampler_Lightmap, i.uv2).rgb;
                    d.bakedGI = 8 * s * s; occ = saturate(dot(d.bakedGI, 0.33) * 2 + 0.08);
                }
                else d.bakedGI = LbcSoft(i.ws, N);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = _Metallic; s.smoothness = 1 - rough; s.occlusion = 1; s.alpha = alpha; s.emission = glow;
                // baked surfaces already hold the room's light; darker corners must not shine with the sky picture
                float mirror = _Reflect * _LbcMirrorOn;
                if (mirror > 0.001) s.smoothness = min(s.smoothness, 0.35);
                // The building has its light baked in and is lit live only by the table lamp. Away from that lamp the
                // search through all lamps of the casino can be skipped, which is most of the cost of a large room.
                float3 c;
                if (_HasLightmap > 0.5 && distance(i.ws, _LbcKey.xyz) > _LbcKey.w)
                {
                    BRDFData brdf; InitializeBRDFData(s, brdf); BRDFData none = (BRDFData)0; AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(d.normalizedScreenSpaceUV, s.occlusion);
                    c = GlobalIllumination(brdf, none, 0, d.bakedGI, ao.indirectAmbientOcclusion, d.positionWS, N, d.viewDirectionWS, d.normalizedScreenSpaceUV) + s.emission;
                }
                else c = UniversalFragmentPBR(d, s).rgb;
                { BRDFData own; InitializeBRDFData(s, own); c += LbcShine(i.ws, d.viewDirectionWS, N, own, lerp(0.35, 1, occ)); }
                c = clamp(c, 0, 64); /* a broken number would spread over the picture as a black spot */

                if (mirror > 0.001)
                {
                    float nv = saturate(dot(Ng, d.viewDirectionWS));
                    float2 suv = d.normalizedScreenSpaceUV + (N.xz - Ng.xz) * 0.05;
                    float3 room = SAMPLE_TEXTURE2D_LOD(_LbcMirror, sampler_LbcMirror, suv, rough * 6).rgb;
                    c += room * (_Reflect * (0.3 + 0.7 * pow(1 - nv, 3)));
                }
                c = lerp(c, _Highlight.rgb, _Highlight.a * (0.3 + 0.7 * pow(1 - saturate(dot(N, d.viewDirectionWS)), 2)));
                return half4(c, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = TransformObjectToWorld(i.pos.xyz), n = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - ws);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, n, l)));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.pos.xyz); return o; }
            half Frag(V i) : SV_Target { return i.cs.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.cs = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 Frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target { return half4(normalize(IS_FRONT_VFACE(face, i.n, -i.n)), 0); }
            ENDHLSL
        }
    }
}
