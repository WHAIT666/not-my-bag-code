// Thin smoke that rises in waves: the smell of what somebody carries, the steam of a soup and the draught of a window. Each ribbon turns
// to the camera. Everything moves here, so a cloud costs one mesh that never changes. See Match/Wisps.cs.
Shader "Hidden/NotMyBag/Wisps"
{
    Properties
    {
        _Colour ("Colour", Color) = (1, 1, 1, 0.5)
        _Size ("Height, width, spread, sway", Vector) = (1, 0.05, 0.16, 0.07)
        _Speed ("Speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Colour;
            float4 _Size;
            float _Speed;
            CBUFFER_END

            float _RoomDark;   // from Outside.cs: 1 in a tunnel, where nothing may shine by itself

            struct Point { float4 clip : SV_POSITION; float4 at : TEXCOORD0; };

            // x: which ribbon, from 0 to 1. y: how far up.
            float3 Middle(float which, float up)
            {
                float turn = which * 6.2832, time = _Time.y * _Speed;
                float3 at = float3(cos(turn), 0, sin(turn)) * _Size.z * (1 - 0.45 * up);
                float wave = up * 10.5 - time * 2.2 + which * 11.0, slow = up * 4.3 - time * 1.3 + which * 23.0;
                at += float3(sin(wave) + 0.6 * sin(slow), 0, cos(wave * 0.9) + 0.6 * cos(slow)) * _Size.w * up;
                at.y = up * _Size.x * (0.85 + 0.3 * frac(which * 7.3));
                return mul(UNITY_MATRIX_M, float4(at, 1)).xyz;
            }

            Point Vertex(float3 position : POSITION)
            {
                float3 here = Middle(position.x, position.y);
                float3 along = Middle(position.x, position.y + 0.02) - here;
                float3 side = normalize(cross(along, here - _WorldSpaceCameraPos));
                Point p;
                p.clip = TransformWorldToHClip(here + side * position.z * _Size.y * (0.35 + 0.9 * position.y));
                // A ribbon that comes straight to the eye has no side to show, and would tie itself in a knot.
                float shown = length(cross(normalize(along), normalize(here - _WorldSpaceCameraPos)));
                p.at = float4(position.z, position.y, position.x, smoothstep(0.25, 0.6, shown));
                return p;
            }

            half4 Fragment(Point p) : SV_Target
            {
                half edge = 1 - p.at.x * p.at.x;
                half ends = smoothstep(0, 0.22, p.at.y) * smoothstep(1, 0.5, p.at.y);
                half puffs = 0.72 + 0.28 * sin(p.at.y * 13 - _Time.y * _Speed * 3 + p.at.z * 40);
                return half4(_Colour.rgb * (1 - 0.94 * _RoomDark), _Colour.a * edge * ends * puffs * p.at.w);
            }
            ENDHLSL
        }
    }
}
