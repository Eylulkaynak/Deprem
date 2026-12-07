Shader "Yan Yana/Cartoon Outline"
{
    Properties
    {
        _InkColor ("Ink", Color) = (0, 0, 0, 1)
        _Width ("Contour width at 720 px", Range(2, 7)) = 4.8
        _Crease ("Interior line opacity", Range(0, 1)) = 0.90
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Cartoon Outline"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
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
                half _Crease;
            CBUFFER_END

            float EyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                return IsPerspectiveProjection() ? LinearEyeDepth(raw, _ZBufferParams) : LinearDepthToEyeDepth(raw);
            }

            float4 AdjacentDepths(float2 uv, float2 x, float2 y)
            {
                return float4(EyeDepth(uv + x), EyeDepth(uv - x), EyeDepth(uv + y), EyeDepth(uv - y));
            }

            float2 DepthBreak(float4 neighbours, float center)
            {
                // Reciprocal depth is linear across a projected plane. Opposite samples
                // cancel its slope, so a floor or a slanted tabletop keeps its fill.
                float4 delta = neighbours - center;
                delta = IsPerspectiveProjection() ? delta / max(neighbours, .001) : delta / max(center, .001);
                return delta.xz + delta.yw;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 size = GetScaledScreenParams().xy;
                float2 texel = rcp(size);
                float width = clamp(_Width * min(size.x, size.y) / 720.0, 2.0, 9.0);
                float2 inner = texel * max(1.0, width * .34);
                float2 outer = texel * max(1.0, width * .68);
                float depth = EyeDepth(uv);

                float4 nearDepths = AdjacentDepths(uv, float2(inner.x, 0), float2(0, inner.y));
                float2 inside = DepthBreak(nearDepths, depth);
                float2 outside = -DepthBreak(AdjacentDepths(uv, float2(outer.x, 0), float2(0, outer.y)), depth);
                float pixel = (IsPerspectiveProjection() ? 2.0 * depth / abs(UNITY_MATRIX_P._m11) : unity_OrthoParams.y) * texel.y;
                float tolerance = max(.010, 1.6 * pixel) / max(depth, .001);
                float edge = max(max(inside.x, inside.y), max(outside.x, outside.y));
                half silhouette = smoothstep(tolerance, 2.3 * tolerance, edge);

                // A narrower, one-sided stroke separates substantial corners and folds.
                // Keep it on the same surface; silhouettes already cover depth discontinuities.
                half3 normal = SampleSceneNormals(uv);
                half3 right = SampleSceneNormals(uv + float2(inner.x, 0));
                half3 up = SampleSceneNormals(uv + float2(0, inner.y));
                half2 turns = 1.0h - half2(dot(normal, right), dot(normal, up));
                float2 sameDepth = 1.0 - smoothstep(max(.025, 3.0 * pixel), max(.055, 7.0 * pixel), abs(nearDepths.xz - depth));
                half2 corners = smoothstep(.23h, .64h, turns) * sameDepth;
                half crease = max(corners.x, corners.y) * step(.5h, dot(normal, normal)) * _Crease;
                return half4(_InkColor.rgb, max(silhouette, crease) * _InkColor.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
