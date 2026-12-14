Shader "Hackathon/VFX/HealthBar"
{
    Properties
    {
        _Fill ("Fill", Range(0, 1)) = 1
        _FillColor ("Fill Color", Color) = (0.298, 0.851, 0.392, 1)
        _BackgroundColor ("Background Color", Color) = (0.118, 0.118, 0.118, 0.85)
        _BorderColor ("Border Color", Color) = (0.749, 0.749, 0.749, 0.6)
        _Aspect ("Aspect (width / height)", Float) = 7.894737
        _BorderWidth ("Border Width", Range(0, 0.5)) = 0.08
        _CornerRadius ("Corner Radius", Range(0, 0.5)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "HealthBar"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Per-instance values come from a MaterialPropertyBlock, so they stay outside a CBUFFER.
            float _Fill;
            float4 _FillColor;
            float4 _BackgroundColor;
            float4 _BorderColor;
            float _Aspect;
            float _BorderWidth;
            float _CornerRadius;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // Signed distance to a rounded box in UV space, measured in height units.
            float RoundedBoxDistance(float2 uv)
            {
                float2 halfSize = float2(_Aspect * 0.5, 0.5);
                float2 offset = (uv - 0.5) * float2(_Aspect, 1.0);
                float2 corner = abs(offset) - (halfSize - _CornerRadius);
                return length(max(corner, 0.0)) - _CornerRadius;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float distance = RoundedBoxDistance(input.uv);
                float antialias = max(fwidth(distance), 1e-5);
                float shape = 1.0 - smoothstep(-antialias, antialias, distance);
                if (shape <= 0.0)
                {
                    discard;
                }

                // Fill grows from the left edge; the dark background shows the missing part.
                float fillMask = 1.0 - smoothstep(_Fill - antialias, _Fill + antialias, input.uv.x);
                float4 color = lerp(_BackgroundColor, _FillColor, fillMask);

                // The border covers the outer ring of the rounded rectangle.
                float interior = 1.0 - smoothstep(-_BorderWidth - antialias, -_BorderWidth + antialias, distance);
                color = lerp(_BorderColor, color, interior);
                color.a *= shape;
                return color;
            }
            ENDHLSL
        }
    }
}
