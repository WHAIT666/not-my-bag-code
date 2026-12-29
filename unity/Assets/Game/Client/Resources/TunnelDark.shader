// Black that grows with the distance to the eye, over the whole picture, for the tunnel. The same sheet closes the picture for a moment
// when people change places. The fog of Unity counts the depth in front of
// the camera instead, so somebody far away could be seen at the edge of the picture. It needs the depth texture of the pipeline asset.
Shader "Hidden/NotMyBag/TunnelDark"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Overlay" }
        Pass
        {
            Blend Zero SrcColor
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _TunnelMetres;   // clear until x, black from y
            float4 _TunnelParts;    // how much of a tunnel there is, and how open the picture is

            // A Unity quad, stretched over the picture.
            float4 Vertex(float3 position : POSITION) : SV_POSITION
            {
                return float4(position.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
            }

            half4 Fragment(float4 pixel : SV_POSITION) : SV_Target
            {
                float2 uv = pixel.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float metres = distance(ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP), _WorldSpaceCameraPos);
                half far = saturate((_TunnelMetres.y - metres) / (_TunnelMetres.y - _TunnelMetres.x));
                return lerp(1.0, far, _TunnelParts.x) * _TunnelParts.y;
            }
            ENDHLSL
        }
    }
}
