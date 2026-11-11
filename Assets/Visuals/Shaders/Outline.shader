Shader "Fullscreen/Outline"
{
    Properties
    {
        _OutlineColor ("Color", Color) = (0, 0, 0, 1)
        [IntRange] _Thickness ("Thickness (pixels)", Range(1, 4)) = 1
        _DepthThreshold ("Depth Threshold (fraction of distance)", Range(0.001, 0.2)) = 0.02
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Outline"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _OutlineColor;
            float _Thickness;
            float _DepthThreshold;

            float LoadRawDepth(int2 pixel)
            {
                return LoadSceneDepth(uint2(clamp(pixel, int2(0, 0), int2(_ScreenSize.xy) - 1)));
            }

            float3 ViewPosition(int2 pixel, float rawDepth)
            {
                float2 uv = (pixel + 0.5) * _ScreenSize.zw;
            #if !UNITY_REVERSED_Z
                rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
            #endif
                return ComputeViewSpacePosition(uv, rawDepth, UNITY_MATRIX_I_P);
            }

            // Geometric normal rebuilt from depth. Per axis it takes the side whose depth slope best predicts the
            // center, so a neighbouring surface across an edge doesn't bend it.
            float3 ReconstructViewNormal(int2 pixel, float rawDepth, float3 positionVS)
            {
                const int2 stepX = int2(1, 0);
                const int2 stepY = int2(0, 1);

                float4 h = float4(LoadRawDepth(pixel - stepX), LoadRawDepth(pixel + stepX),
                                  LoadRawDepth(pixel - 2 * stepX), LoadRawDepth(pixel + 2 * stepX));
                float4 v = float4(LoadRawDepth(pixel - stepY), LoadRawDepth(pixel + stepY),
                                  LoadRawDepth(pixel - 2 * stepY), LoadRawDepth(pixel + 2 * stepY));

                // Device depth varies linearly across a plane in screen space, so this extrapolation is exact.
                float2 hError = abs(2.0 * h.xy - h.zw - rawDepth);
                float2 vError = abs(2.0 * v.xy - v.zw - rawDepth);

                float3 tangentX = hError.x < hError.y
                    ? positionVS - ViewPosition(pixel - stepX, h.x)
                    : ViewPosition(pixel + stepX, h.y) - positionVS;
                float3 tangentY = vError.x < vError.y
                    ? positionVS - ViewPosition(pixel - stepY, v.x)
                    : ViewPosition(pixel + stepY, v.y) - positionVS;

                float3 normal = SafeNormalize(cross(tangentY, tangentX));
                return dot(normal, positionVS) > 0.0 ? -normal : normal;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                int2 pixel = int2(input.positionCS.xy);
                float rawDepth = LoadSceneDepth(uint2(pixel));

            #if UNITY_REVERSED_Z
                bool isSky = rawDepth <= 0.0;
            #else
                bool isSky = rawDepth >= 1.0;
            #endif
                if (isSky)
                    return 0;

                float3 positionVS = ViewPosition(pixel, rawDepth);
                float3 normalVS = ReconstructViewNormal(pixel, rawDepth, positionVS);

                // Silhouette: the neighbour lies well behind this pixel's surface plane AND this pixel lies well in
                // front of the neighbour's plane. Measuring along normals rather than raw depth keeps grazing-angle
                // surfaces clean; requiring both sides rejects creases, where the two surfaces meet.
                float threshold = _DepthThreshold * length(positionVS);
                int radius = (int)_Thickness;
                float edge = 0.0;

                for (int y = -radius; y <= radius; y++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        int distanceSq = x * x + y * y;
                        if (distanceSq == 0 || distanceSq > radius * radius)
                            continue;

                        int2 neighbour = pixel + int2(x, y);
                        float neighbourDepth = LoadRawDepth(neighbour);
                        float3 neighbourVS = ViewPosition(neighbour, neighbourDepth);
                        if (dot(neighbourVS - positionVS, normalVS) < -threshold)
                        {
                            float3 neighbourNormalVS = ReconstructViewNormal(neighbour, neighbourDepth, neighbourVS);
                            if (dot(positionVS - neighbourVS, neighbourNormalVS) > threshold)
                                edge = 1.0;
                        }
                    }
                }

                return half4(_OutlineColor.rgb, _OutlineColor.a * edge);
            }
            ENDHLSL
        }
    }
}
