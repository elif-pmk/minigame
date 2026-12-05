// Görev işaretçisi (ObjectiveMarker) için ışıksız, duvarların ÜSTÜNDE çizilen (ZTest Always) basit URP gölgelendiricisi.
// Resources içinde durur ki build'e girsin: Resources.Load<Shader>("ObjectiveMarkerOverlay").
Shader "Game/ObjectiveMarkerOverlay"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.82, 0.38, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Overlay"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Always
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half shade = 0.72h + 0.28h * saturate(dot(normalize(input.normalWS), normalize(float3(0.3, 1.0, 0.2))));
                return half4(_Color.rgb * shade, _Color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
