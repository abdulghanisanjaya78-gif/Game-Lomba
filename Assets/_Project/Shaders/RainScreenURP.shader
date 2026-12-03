Shader "Custom/RainScreenURP"
{
    Properties
    {
        _RainIntensity ("Rain Intensity", Range(0, 1)) = 0.0
        _RainTime ("Unscaled Time", Float) = 0.0
        _Aspect ("Camera Aspect", Float) = 1.777
        _FlashBoost ("Lightning Flash Boost", Range(0, 1)) = 0.0
        _RainColor ("Rain Tint", Color) = (0.76, 0.90, 1.0, 1.0)
        _MistColor ("Storm Mist Color", Color) = (0.28, 0.42, 0.58, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+150"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RainScreenOverlay"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _RainIntensity;
                float _RainTime;
                float _Aspect;
                float _FlashBoost;
                half4 _RainColor;
                half4 _MistColor;
            CBUFFER_END

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            // Procedural wind-slanted rain streak layer
            float RainLayer(float2 uv, float cols, float rows, float speed, float seed, float width, float tailLen)
            {
                float t = _RainTime * speed;
                // Slant streaks cleanly with tropical wind
                float2 st = uv;
                st.x *= _Aspect;
                st.x += st.y * 0.16;

                float2 grid = float2(st.x * cols, st.y * rows + t);
                float2 id = floor(grid);
                float2 f = frac(grid);

                float rnd = hash12(id + seed);
                float rnd2 = hash12(id * 1.73 + seed + 19.1);
                if (rnd < 0.56) return 0.0;

                float xCenter = 0.18 + 0.64 * rnd2;
                float dx = abs(f.x - xCenter);

                // Narrow crisp needle line
                float lineMask = smoothstep(width, width * 0.15, dx);

                // Short droplet-streak profile inside each cell
                float yStart = 0.15 + 0.25 * rnd2;
                float head = smoothstep(yStart, yStart + 0.08, f.y);
                float tail = smoothstep(min(0.95, yStart + tailLen), yStart + 0.08, f.y);
                return lineMask * head * tail * (0.40 + 0.60 * rnd);
            }

            // Procedural camera lens water droplets + running trails
            float LensDroplets(float2 uv, float scale, float speed, float seed)
            {
                float t = _RainTime * speed;
                float2 p = float2(uv.x * _Aspect, uv.y) * scale;
                p.y += t * 0.14;

                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;

                float2 n = hash22(cell + seed);
                if (n.x < 0.58) return 0.0;

                float cycle = frac(t * 0.25 + n.y * 4.0);
                float lifeAlpha = smoothstep(0.0, 0.15, cycle) * smoothstep(1.0, 0.65, cycle);

                float wobbleX = sin(_RainTime * 3.5 + n.x * 12.0) * 0.04;
                float dropY = lerp(0.28, -0.28, cycle);
                float2 dPos = float2((n.x - 0.5) * 0.45 + wobbleX, dropY);

                float dist = length(f - dPos);
                float drop = smoothstep(0.14, 0.03, dist);

                // Subtle wet trickle trail behind droplet
                float trailX = abs(f.x - dPos.x);
                float trailMask = step(dPos.y, f.y) * smoothstep(0.35, 0.0, f.y - dPos.y);
                float trail = smoothstep(0.035, 0.005, trailX) * trailMask * 0.35;

                return (drop + trail) * lifeAlpha;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_RainIntensity <= 0.001) return half4(0, 0, 0, 0);

                float2 uv = IN.uv;

                // 3 parallax rain streak layers (far fine, mid crisp, near bold)
                float rFar  = RainLayer(uv, 46.0, 6.2, 5.4, 11.3, 0.038, 0.42) * 0.30;
                float rMid  = RainLayer(uv, 28.0, 4.4, 7.2, 37.9, 0.048, 0.48) * 0.46;
                float rNear = RainLayer(uv, 16.0, 2.9, 9.2, 73.1, 0.058, 0.54) * 0.62;
                float streaks = saturate(rFar + rMid + rNear);

                // Camera lens droplets (stronger near screen edges so center stays readable)
                float2 centered = uv - 0.5;
                float edgeMask = smoothstep(0.15, 0.68, length(centered));
                float dropsA = LensDroplets(uv, 7.5, 0.9, 5.2);
                float dropsB = LensDroplets(uv + float2(0.17, 0.31), 11.0, 1.25, 19.8) * 0.65;
                float lensDrops = saturate(dropsA + dropsB) * (0.35 + 0.65 * edgeMask);

                // Cool storm mist vignette at screen perimeter
                float vignette = smoothstep(0.28, 0.92, length(centered * float2(1.0, 0.95)));
                float mistAlpha = vignette * 0.24 * _RainIntensity;

                half3 col = lerp(_MistColor.rgb, _RainColor.rgb, saturate(streaks * 1.4 + lensDrops * 0.9));
                // Specular bright highlight on droplets + lightning flash boost
                col += half3(0.22, 0.28, 0.35) * (lensDrops * 0.6 + _FlashBoost * 0.75);

                float rainAlpha = saturate(streaks * 0.42 + lensDrops * 0.28) * _RainIntensity;
                float totalAlpha = saturate(rainAlpha + mistAlpha + _FlashBoost * 0.18);

                return half4(col, totalAlpha);
            }
            ENDHLSL
        }
    }
}
