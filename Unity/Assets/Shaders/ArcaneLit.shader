Shader "ChessRogue/ArcaneLit"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.18, 0.1, 0.3, 1)
        _EmissionColor ("Emission", Color) = (0.1, 0.04, 0.2, 1)
        _FresnelColor ("Edge Glow", Color) = (0.18, 0.55, 0.85, 1)
        _RimPower ("Rim Power", Range(1,8)) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Opaque"
            "Queue"="Geometry"
        }
        Pass
        {
            Name "ArcaneForward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EmissionColor;
                half4 _FresnelColor;
                half _RimPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionHCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionHCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0h - saturate(dot(normal, viewDir)), _RimPower);
                half3 ambient = _Color.rgb * 0.62h;
                half3 glow = _EmissionColor.rgb + _FresnelColor.rgb * rim * 1.15h;
                half3 color = MixFog(ambient + glow, input.fogFactor);
                return half4(color, _Color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}