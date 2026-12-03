Shader "Custom/StylizedWaterURP"
{
    Properties
    {
        [Header(Stylized Tropical River Colors)]
        _DeepColor ("Deep Water (Crystal Teal-Blue)", Color) = (0.04, 0.34, 0.56, 1.0)
        _ShallowColor ("Shallow Edge (Vibrant Aqua)", Color) = (0.14, 0.74, 0.94, 1.0)
        _FoamColor ("Shore & Crest Foam (White)", Color) = (0.95, 0.99, 1.0, 1.0)
        _CausticColor ("Caustic & Sun Sparkle", Color) = (0.72, 0.96, 1.0, 1.0)

        [Header(Shoreline Foam and Depth)]
        _ShoreFoamDistance ("Depth Foam Distance", Range(0.01, 0.25)) = 0.05
        _ShoreOutlineWidth ("Shore Outline Pixels", Range(1.0, 12.0)) = 4.2
        _DepthDistance ("Depth Color Distance", Range(0.02, 0.30)) = 0.085
        _RefractionStrength ("Underwater Refraction", Range(0.0, 0.04)) = 0.008
        _FoamAmount ("Open Water Foam Wisps", Range(0.0, 1.0)) = 0.16

        [Header(Flow and Caustics)]
        _FlowSpeed ("Flow Direction & Speed", Vector) = (0.12, -0.58, 0.0, 0.0)
        _WaveScale ("Caustic Scale", Float) = 1.05
        _WaveHeight ("Surface Bobbing", Float) = 0.004
        _CausticStrength ("Caustic Web Intensity", Range(0, 1)) = 0.28
        _SunGlintIntensity ("Sun Glint Intensity", Range(0, 3)) = 0.75
        _SunGlintPower ("Sun Glint Shininess", Range(8, 256)) = 110.0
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

            // Opaque-blend over _CameraOpaqueTexture eliminates tile-overlap seams completely
            Blend Off
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float4 screenPos    : TEXCOORD1;
                float fogFactor     : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                half4 _CausticColor;
                float _ShoreFoamDistance;
                float _ShoreOutlineWidth;
                float _DepthDistance;
                float _RefractionStrength;
                float _FoamAmount;
                float4 _FlowSpeed;
                float _WaveScale;
                float _WaveHeight;
                float _CausticStrength;
                float _SunGlintIntensity;
                float _SunGlintPower;
            CBUFFER_END

            float2 hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453123);
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), f.x),
                    f.y
                );
            }

            // Domain-warped organic Voronoi caustics (delicate wavy water ribbons, not rigid polygons)
            float voronoiCaustics(float2 uv, float time)
            {
                // Organic sinusoidal wave distortion before cell lookup
                float2 warped = uv + float2(
                    sin(uv.y * 2.2 + time * 1.3) * 0.24,
                    cos(uv.x * 2.2 + time * 1.1) * 0.24
                );

                float2 i = floor(warped);
                float2 f = frac(warped);
                float minDist1 = 8.0;
                float minDist2 = 8.0;

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 neighbor = float2(x, y);
                        float2 rnd = hash22(i + neighbor);
                        float2 pt = 0.5 + 0.42 * sin(time * 1.5 + 6.2831 * rnd);
                        float2 diff = neighbor + pt - f;
                        float d = length(diff);
                        if (d < minDist1)
                        {
                            minDist2 = minDist1;
                            minDist1 = d;
                        }
                        else if (d < minDist2)
                        {
                            minDist2 = d;
                        }
                    }
                }
                float edge = minDist2 - minDist1;
                return 1.0 - smoothstep(0.0, 0.14, edge);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);

                // Gentle continuous wave bobbing
                float wave = sin(worldPos.x * 1.5 + _Time.y * 1.8) * cos(worldPos.z * 1.2 + _Time.y * 1.4);
                worldPos.y += wave * _WaveHeight;

                output.positionCS = TransformWorldToHClip(worldPos);
                output.worldPos = worldPos;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 1. Screen UV & Depth Sampling
                float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 0.0001);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEyeZ = LinearEyeDepth(input.positionCS.z, _ZBufferParams);

                float isDepthValid = step(0.0001, rawDepth);
                float depthDiff = isDepthValid ? max(0.0, sceneEyeZ - surfaceEyeZ) : 0.07;

                // 2. Symmetric Screen-Space Shoreline Detection
                float2 texel = _ScreenSize.zw * _ShoreOutlineWidth;
                float dL = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2(-texel.x, 0.0))), _ZBufferParams);
                float dR = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2( texel.x, 0.0))), _ZBufferParams);
                float dU = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2(0.0,  texel.y))), _ZBufferParams);
                float dD = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2(0.0, -texel.y))), _ZBufferParams);
                float dLD = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2(-texel.x, -texel.y) * 0.7)), _ZBufferParams);
                float dRU = LinearEyeDepth(SampleSceneDepth(saturate(screenUV + float2( texel.x,  texel.y) * 0.7)), _ZBufferParams);

                float minNeighborZ = min(min(min(dL, dR), min(dU, dD)), min(dLD, dRU));
                float edgeMask = isDepthValid ? saturate((surfaceEyeZ - minNeighborZ) * 4.0) : 0.0;
                float depthMask = isDepthValid ? saturate(1.0 - (depthDiff / max(_ShoreFoamDistance, 0.001))) : 0.0;
                float shoreProximity = saturate(max(edgeMask, depthMask));

                // 3. Flowing Water Coordinates & Caustics
                float2 flowOffset = _Time.y * _FlowSpeed.xy;
                float2 waterUV = input.worldPos.xz * _WaveScale + flowOffset;
                float flowNoise = valueNoise(waterUV * 1.5);
                float rippleNoise = valueNoise(waterUV * 3.6 - flowOffset * 0.5);

                // Organic warped Voronoi caustics drifting downstream
                float causticWeb = voronoiCaustics(waterUV * 1.05, _Time.y);

                // 4. Underwater Refraction via _CameraOpaqueTexture
                float2 distort = float2(flowNoise - 0.5, rippleNoise - 0.5) * _RefractionStrength;
                half3 sceneColor = SampleSceneColor(saturate(screenUV + distort));

                // 5. Shallow-to-Deep Color Gradient (Bright Aqua Edge -> Rich Crystal Teal-Blue Center)
                float depthRatio = saturate(depthDiff / max(_DepthDistance, 0.005));
                float shallowFactor = saturate((1.0 - depthRatio) * 0.55 + edgeMask * 0.55);
                half3 baseWater = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallowFactor);

                // Subtle refracted riverbed blend in shallow areas
                baseWater = lerp(baseWater, sceneColor * 0.35 + baseWater * 0.75, shallowFactor * 0.25);

                // Gentle flowing current streaks
                baseWater = lerp(baseWater, _ShallowColor.rgb, smoothstep(0.55, 0.85, flowNoise) * 0.25);

                // Delicate shimmering caustic ribbons
                baseWater += _CausticColor.rgb * (causticWeb * _CausticStrength);

                // 6. Stylized Animated Shoreline Foam (broken up softly with wave noise)
                float foamWave = (rippleNoise - 0.5) * 0.48;
                float shoreFoam = smoothstep(0.42, 0.72, shoreProximity + foamWave) * 0.90;

                // Subtle open-water foam flecks along caustic intersections
                float wispFoam = smoothstep(0.80, 0.94, flowNoise * 0.55 + causticWeb * 0.45) * _FoamAmount;
                float totalFoam = saturate(shoreFoam + wispFoam);

                // 7. Directional Sunlight & Specular Sparkle
                Light light = GetMainLight();
                float3 viewDirWS = normalize(GetCameraPositionWS() - input.worldPos);
                float3 waveNormal = normalize(float3(
                    (flowNoise - 0.5) * 0.20,
                    1.0,
                    (rippleNoise - 0.5) * 0.20
                ));

                // Cool-preserving illumination (prevents warm directional sun from turning blue water green)
                half3 coolSunTint = lerp(half3(1.0, 1.0, 1.0), light.color, 0.45);
                float lightAtten = saturate(dot(waveNormal, light.direction) * 0.20 + 0.80);
                baseWater *= (coolSunTint * lightAtten);

                float3 halfDir = normalize(light.direction + viewDirWS);
                float NdotH = saturate(dot(waveNormal, halfDir));
                float specular = pow(NdotH, _SunGlintPower) * _SunGlintIntensity;
                baseWater += light.color * specular;

                // Blend crisp white-aqua foam
                half3 litFoam = _FoamColor.rgb * saturate(coolSunTint * 0.92 + 0.12);
                half3 finalRGB = lerp(baseWater, litFoam, totalFoam);

                // 8. Fog
                finalRGB = MixFog(finalRGB, input.fogFactor);

                return half4(finalRGB, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
