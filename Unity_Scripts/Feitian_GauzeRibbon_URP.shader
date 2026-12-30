Shader "U3DFeitian/URP_GauzeRibbon"
{
    Properties
    {
        _BaseMap ("Silk Texture (sRGB)", 2D) = "white" {}
        _ColorA ("Primary Celadon Tint", Color) = (0.38, 0.72, 0.68, 0.78)
        _ColorB ("Secondary Amber Gold Tint", Color) = (0.95, 0.62, 0.32, 0.78)
        _FresnelColor ("Celestial Rim Glow", Color) = (1.0, 0.88, 0.65, 1.0)
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 2.4
        _FresnelIntensity ("Fresnel Intensity", Range(0.0, 2.0)) = 0.75
        _FlowSpeed ("Shimmer Flow Speed", Range(-3.0, 3.0)) = 0.45
        _AlphaScale ("Overall Opacity", Range(0.1, 1.0)) = 0.75
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ForwardTransparent"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _ColorA;
                half4 _ColorB;
                half4 _FresnelColor;
                half _FresnelPower;
                half _FresnelIntensity;
                half _FlowSpeed;
                half _AlphaScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half3 N = normalize(IN.normalWS) * (facing > 0 ? 1.0h : -1.0h);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - saturate(dot(N, V)), _FresnelPower);

                // Smooth celadon-to-amber silk gradient along ribbon length (V) + subtle shimmer
                half2 flowUV = IN.uv + half2(0.0h, _Time.y * _FlowSpeed * 0.2h);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, flowUV);
                half3 silkTint = lerp(_ColorA.rgb, _ColorB.rgb, saturate(IN.uv.y));

                Light mainLight = GetMainLight();
                half wrap = saturate((dot(N, normalize(mainLight.direction)) + 0.65h) / 1.65h);
                half3 col = tex.rgb * silkTint * (0.45h + 0.55h * wrap * mainLight.color)
                          + _FresnelColor.rgb * fresnel * _FresnelIntensity;

                // Soft feathered fade at ribbon tail (V -> 1.0)
                half tailFade = smoothstep(1.0h, 0.82h, IN.uv.y);
                half alpha = saturate(tex.a * _AlphaScale * tailFade * (0.65h + 0.35h * fresnel));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
