Shader "ChessRogue/ArcaneLit"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.18, 0.1, 0.3, 1)
        _EmissionColor ("Emission", Color) = (0.1, 0.04, 0.2, 1)
        _FresnelColor ("Edge Glow", Color) = (0.18, 0.55, 0.85, 1)
        _Metallic ("Metallic", Range(0,1)) = 0.35
        _Glossiness ("Smoothness", Range(0,1)) = 0.72
        _RimPower ("Rim Power", Range(1,8)) = 3.2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 250

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;
        fixed4 _EmissionColor;
        fixed4 _FresnelColor;
        half _Metallic;
        half _Glossiness;
        half _RimPower;

        struct Input
        {
            float3 worldNormal;
            float3 viewDir;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half rim = pow(1.0h - saturate(dot(normalize(IN.worldNormal), normalize(IN.viewDir))), _RimPower);
            o.Albedo = _Color.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = _EmissionColor.rgb + (_FresnelColor.rgb * rim * 0.75h);
            o.Alpha = _Color.a;
        }
        ENDCG
    }

    FallBack "Standard"
}