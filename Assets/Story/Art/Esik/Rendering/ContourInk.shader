Shader "Esik/Contour Ink"
{
    Properties
    {
        _InkColor ("Ink tint", Color) = (0.19, 0.15, 0.21, 1)
        _Width ("Silhouette width at 720 px", Range(0.7, 3.5)) = 2.0
        _Silhouette ("Silhouette strength", Range(0, 1)) = 0.95
        _Crease ("Fold and joint strength", Range(0, 1)) = 0.61
        _Shade ("Shadow band strength", Range(0, 0.50)) = 0.24
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Contour Ink"
            ZWrite Off
            ZTest Always
            Cull Off
            Blend DstColor Zero
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InkColor;
                float _Width;
                half _Silhouette, _Crease, _Shade;
            CBUFFER_END

            float EyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            float4 Neighbours(float2 uv, float2 texel, float radius)
            {
                float2 d = texel * radius;
                return float4(EyeDepth(uv + float2(d.x, 0)), EyeDepth(uv - float2(d.x, 0)),
                              EyeDepth(uv + float2(0, d.y)), EyeDepth(uv - float2(0, d.y)));
            }

            half Silhouette(float center, float4 depths, float threshold)
            {
                // Opposite samples cancel regular depth gradients on roads and sloping roofs.
                // The positive side of the discontinuity puts the ink on its owning surface.
                float curvature = max(depths.x + depths.y, depths.z + depths.w) - 2.0 * center;
                float edge = smoothstep(threshold, threshold * 2.7, curvature);
                // If the background is visible on BOTH sides, a full stroke would fill a
                // thin leaf, hair tip or wire. Keep its painted centre showing through.
                float beyondBoth = max(min(depths.x, depths.y), min(depths.z, depths.w)) - center;
                float narrow = smoothstep(threshold, threshold * 3.2, beyondBoth);
                float relief = lerp(.68, 1.0, smoothstep(.12, .62, curvature));
                return edge * relief * (1.0 - .55 * narrow);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = EyeDepth(uv);
                if (depth >= _ProjectionParams.z - .012) return 1;

                float2 resolution = GetScaledScreenParams().xy;
                float2 texel = rcp(resolution);
                float distanceFade = 1.0 - .78 * smoothstep(67.0, 105.0, depth);
                float radius = clamp(_Width * min(resolution.x, resolution.y) / 720.0 *
                                     lerp(.66, 1.0, distanceFade), .65, 4.0);
                // A fractional outer rim softens stair-steps at the reference resolution.
                float coverageRadius = max(.65, radius - .22);
                float inner = max(1.0, floor(coverageRadius));
                float4 nearDepths = Neighbours(uv, texel, inner);
                float4 farDepths = Neighbours(uv, texel, inner + 1.0);
                float worldPixel = (IsPerspectiveProjection() ? 2.0 * depth / abs(UNITY_MATRIX_P._m11) :
                                    unity_OrthoParams.y) * texel.y;
                float threshold = max(.042, 3.5 * worldPixel);
                half outer = lerp(Silhouette(depth, nearDepths, threshold),
                                  Silhouette(depth, farDepths, threshold), saturate(coverageRadius - inner));
                outer *= saturate(coverageRadius);

                half3 normal = SampleSceneNormals(uv);
                float2 foldStep = texel * inner;
                half3 right = SampleSceneNormals(uv + float2(foldStep.x, 0.0));
                half3 up = SampleSceneNormals(uv + float2(0.0, foldStep.y));
                half2 turn = 1.0h - half2(dot(normal, right), dot(normal, up));
                half2 sameSurface = 1.0 - smoothstep(threshold, threshold * 3.0, abs(nearDepths.xz - depth));
                half2 crease = smoothstep(.27h, .77h, turn) * sameSurface;
                half validNormal = step(.55h, dot(normal, normal));
                half ink = max(outer * _Silhouette, max(crease.x, crease.y) * _Crease * validNormal);

                half facing = dot(normal, _MainLightPosition.xyz);
                half shade = .65h * (1.0h - smoothstep(.13h, .24h, facing)) +
                             .35h * (1.0h - smoothstep(-.40h, -.28h, facing));
                half3 wash = 1.0h - half3(.90h, 1.0h, .80h) * (_Shade * shade * validNormal * distanceFade);
                return half4(wash * lerp(half3(1, 1, 1), _InkColor.rgb, ink * distanceFade), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
