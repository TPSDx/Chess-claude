Shader "ChessRogue/ArcaneLit"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.18, 0.1, 0.3, 1)
        _EmissionColor ("Emission", Color) = (0.1, 0.04, 0.2, 1)
        _FresnelColor ("Edge Glow", Color) = (0.18, 0.55, 0.85, 1)
        _RimPower ("Rim Power", Range(1,8)) = 3.2
        _Metallic ("Metallic", Range(0,1)) = 0.35
        _Glossiness ("Smoothness", Range(0,1)) = 0.72
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #include "UnityCG.cginc"

        fixed4 _Color;
        fixed4 _EmissionColor;
        fixed4 _FresnelColor;
        half _RimPower;
        half _Metallic;
        half _Glossiness;

        struct Input
        {
            float3 worldNormal;
            float3 viewDir;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 n = normalize(IN.worldNormal);
            half3 v = normalize(IN.viewDir);
            half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);
            o.Albedo = _Color.rgb;
            o.Emission = _EmissionColor.rgb + _FresnelColor.rgb * rim * 1.15h;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = _Color.a;
        }
        ENDCG
    }
    FallBack "Standard"
}
