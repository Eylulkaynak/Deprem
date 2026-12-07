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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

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

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 size = GetScaledScreenParams().xy;
                float width = clamp(_Width * min(size.x, size.y) / 720.0, 2.0, 9.0);
                float2 offset = max(1.0, width * .54) / size;
                float center = EyeDepth(uv);
                float4 adjacent = float4(
                    EyeDepth(uv + float2(offset.x, 0)), EyeDepth(uv - float2(offset.x, 0)),
                    EyeDepth(uv + float2(0, offset.y)), EyeDepth(uv - float2(0, offset.y)));

                // Opposite slopes cancel on planar floors and walls. A depth jump or
                // a fold in the surface leaves a residual, without a normals prepass.
                float4 differences = adjacent - center;
                if (IsPerspectiveProjection())
                    differences *= center / max(adjacent, .001);
                float2 curvature = abs(differences.xz + differences.yw);
                float pixelHeight = IsPerspectiveProjection() ? 2.0 * center / abs(UNITY_MATRIX_P._m11) : unity_OrthoParams.y;
                float pixel = pixelHeight / size.y;
                float bend = max(curvature.x, curvature.y);
                half edge = smoothstep(max(.010, 1.6 * pixel), max(.023, 3.68 * pixel), bend);
                half fold = smoothstep(max(.004, .7 * pixel), max(.010, 1.6 * pixel), bend);
                return half4(_InkColor.rgb, max(edge, fold * _Crease) * _InkColor.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
