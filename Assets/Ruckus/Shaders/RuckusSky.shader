// RUCKUS - alacakaranlik gokyuzu (gradyan + gunes parlamasi + yildizlar)
Shader "Ruckus/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.06,0.05,0.18,1)
        _MidColor ("Mid", Color) = (0.32,0.13,0.42,1)
        _HorizonColor ("Horizon", Color) = (1.0,0.45,0.38,1)
        _GroundColor ("Ground", Color) = (0.08,0.06,0.12,1)
        _SunDir ("Sun Direction", Vector) = (-0.5,0.12,0.85,0)
        _SunColor ("Sun Color", Color) = (1.0,0.7,0.45,1)
        _SunSize ("Sun Size", Range(0.9,0.9999)) = 0.9985
        _StarDensity ("Stars", Range(0,1)) = 0.6
        _Exposure ("Exposure", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor, _MidColor, _HorizonColor, _GroundColor, _SunDir, _SunColor;
                float _SunSize, _StarDensity, _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 col;
                if (h >= 0)
                {
                    float t1 = saturate(h / 0.18);
                    float t2 = saturate((h - 0.12) / 0.6);
                    col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0, 1, t1));
                    col = lerp(col, _ZenithColor.rgb, smoothstep(0, 1, t2));
                }
                else
                {
                    col = lerp(_HorizonColor.rgb * 0.55, _GroundColor.rgb, saturate(-h * 6));
                }
                float3 sd = normalize(_SunDir.xyz);
                float sdot = dot(d, sd);
                float sun = smoothstep(_SunSize - 0.0015, _SunSize, sdot);
                float glow = pow(saturate(sdot), 12) * 0.55 + pow(saturate(sdot), 3) * 0.18;
                col += _SunColor.rgb * (sun * 4.0 + glow) * saturate(h * 8 + 0.6);
                // stars
                float3 sp = floor(d * 380.0);
                float s = hash(sp);
                float star = step(1.0 - 0.0035 * _StarDensity, s) * saturate((h - 0.15) * 3);
                col += star * (0.6 + 0.4 * hash(sp + 7.0)) * float3(0.9, 0.9, 1.0);
                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
}
