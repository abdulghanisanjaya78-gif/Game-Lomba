Shader "Custom/StylizedWaterURP"
{
    Properties
    {
        [Header(Water Colors)]
        _DeepColor ("Deep Water (Teal)", Color) = (0.10, 0.44, 0.52, 0.92)
        _ShallowColor ("Shallow / Highlights (Cyan)", Color) = (0.32, 0.82, 0.88, 0.85)
        _FoamColor ("Foam Tint", Color) = (0.95, 0.98, 1.0, 0.95)

        [Header(River Flow And Speed)]
        _FlowSpeed ("Flow Direction & Speed", Vector) = (0.015, -0.40, -0.02, -0.26)
        _WaveScale ("Wave Scale", Float) = 0.45
        _WaveHeight ("Surface Bobbing", Float) = 0.012
        _CausticStrength ("Caustic Ripple Intensity", Range(0, 1)) = 0.35
        _FoamAmount ("Foam Crest Amount", Range(0, 1)) = 0.45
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
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float2 uv           : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
                float3 worldPos     : TEXCOORD0;
                float fogFactor     : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float4 _FlowSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _CausticStrength;
                float _FoamAmount;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);

                // Gentle surface wave bobbing
                float wave = sin(worldPos.x * 2.2 + _Time.y * 1.8) * cos(worldPos.z * 1.9 + _Time.y * 1.4);
                worldPos.y += wave * _WaveHeight;

                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. World-Space Continuous River Flow (Seamless across all 89 tiles)
                float2 uv1 = input.worldPos.xz * _WaveScale + _Time.y * _FlowSpeed.xy;
                float2 uv2 = input.worldPos.xz * (_WaveScale * 1.35) + _Time.y * _FlowSpeed.zw;

                // Dual-layer sinusoidal river waves
                float w1 = sin(uv1.x * 5.0 + uv1.y * 3.5);
                float w2 = cos(uv2.x * 4.2 - uv2.y * 5.8);
                float w3 = sin((input.worldPos.x + input.worldPos.z) * 0.8 + _Time.y * 0.9);

                float combinedWave = (w1 + w2 + w3) / 3.0; // Normalized roughly -1 to 1
                float normWave = saturate(combinedWave * 0.5 + 0.5);

                // 2. Animated Caustics Bands
                float caustics = smoothstep(0.55, 0.78, normWave) * (1.0 - smoothstep(0.78, 0.95, normWave));

                // 3. Crisp Wave Crest Foam
                float foam = smoothstep(0.82, 0.96, normWave) * _FoamAmount;

                // 4. Base Water Color Gradient
                half4 col = lerp(_DeepColor, _ShallowColor, normWave * 0.65);

                // Add flowing caustics highlights
                col.rgb += _ShallowColor.rgb * (caustics * _CausticStrength);

                // Blend crest foam
                col.rgb = lerp(col.rgb, _FoamColor.rgb, foam);

                // 5. Directional Sunlight Lighting
                Light light = GetMainLight();
                float lightAtten = saturate(dot(float3(0, 1, 0), light.direction) * 0.35 + 0.65);
                col.rgb *= (light.color * lightAtten);

                // 6. Fog
                col.rgb = MixFog(col.rgb, input.fogFactor);

                return col;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
