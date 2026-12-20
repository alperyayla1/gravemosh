// RUCKUS - stilize toon shader (URP 17, Forward+)
// Vertex color RGB = albedo (sRGB), A = emission mask. Outline (inverted hull), dither fade, hit flash, triplanar grunge.
Shader "Ruckus/Toon"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _UseVertexColor ("Use Vertex Color", Float) = 1
        _ShadeColor ("Shade Color", Color) = (0.42,0.40,0.62,1)
        _ShadeThreshold ("Shade Threshold", Range(0,1)) = 0.48
        _ShadeSoftness ("Shade Softness", Range(0.001,0.5)) = 0.05
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.55
        _RimColor ("Rim Color", Color) = (1,0.9,1,1)
        _RimPower ("Rim Power", Range(0.5,8)) = 3.5
        _RimStrength ("Rim Strength", Range(0,2)) = 0.3
        _SpecStrength ("Spec Strength", Range(0,1)) = 0.15
        _EmissionStrength ("Emission Strength", Float) = 3.5
        _GrungeMap ("Grunge", 2D) = "white" {}
        _GrungeScale ("Grunge Scale", Float) = 0.18
        _GrungeStrength ("Grunge Strength", Range(0,1)) = 0
        _OutlineColor ("Outline Color", Color) = (0.05,0.03,0.09,1)
        _OutlineWidth ("Outline Width", Float) = 0.012
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
        _FlashAmount ("Flash Amount", Range(0,1)) = 0
        _Fade ("Fade", Range(0,1)) = 1
        _TeamRim ("Team Rim", Color) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float _UseVertexColor;
            float4 _ShadeColor;
            float _ShadeThreshold;
            float _ShadeSoftness;
            float _AmbientStrength;
            float4 _RimColor;
            float _RimPower;
            float _RimStrength;
            float _SpecStrength;
            float _EmissionStrength;
            float _GrungeScale;
            float _GrungeStrength;
            float4 _OutlineColor;
            float _OutlineWidth;
            float4 _FlashColor;
            float _FlashAmount;
            float _Fade;
            float4 _TeamRim;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_GrungeMap); SAMPLER(sampler_GrungeMap);

        static const float kBayer[16] = { 0.0625, 0.5625, 0.1875, 0.6875, 0.8125, 0.3125, 0.9375, 0.4375,
                                          0.25, 0.75, 0.125, 0.625, 1.0, 0.5, 0.875, 0.375 };

        void DitherClip(float4 positionCS, float fade)
        {
            if (fade >= 0.999) return;
            uint2 p = (uint2)fmod(abs(positionCS.xy), 4.0);
            float th = kBayer[p.y * 4 + p.x];
            clip(fade - th);
        }

        float3 VColToLinear(float3 c)
        {
            return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : COLOR;
                float2 uv : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pi.positionCS;
                o.positionWS = pi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            float ToonStep(float x, float th, float soft)
            {
                return smoothstep(th - soft, th + soft, x);
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DitherClip(i.positionCS, _Fade);

                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

                float3 vcol = _UseVertexColor > 0.5 ? VColToLinear(i.color.rgb) : float3(1,1,1);
                float emissionMask = _UseVertexColor > 0.5 ? i.color.a : 0;
                float3 albedo = vcol * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;

                if (_GrungeStrength > 0.001)
                {
                    float3 bw = pow(abs(N), 4); bw /= (bw.x + bw.y + bw.z);
                    float3 p = i.positionWS * _GrungeScale;
                    float g = SAMPLE_TEXTURE2D(_GrungeMap, sampler_GrungeMap, p.yz).r * bw.x
                            + SAMPLE_TEXTURE2D(_GrungeMap, sampler_GrungeMap, p.xz).r * bw.y
                            + SAMPLE_TEXTURE2D(_GrungeMap, sampler_GrungeMap, p.xy).r * bw.z;
                    albedo *= lerp(1.0, saturate(g * 1.6 + 0.15), _GrungeStrength * (1 - emissionMask));
                }

                // main light
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light ml = GetMainLight(shadowCoord);
                float ndl = dot(N, ml.direction);
                float lightAmt = ToonStep(ndl * 0.5 + 0.5, _ShadeThreshold, _ShadeSoftness);
                float shadow = ml.shadowAttenuation;
                shadow = ToonStep(shadow, 0.5, 0.15);
                lightAmt *= shadow;

                float3 ambient = SampleSH(N) * _AmbientStrength;
                float3 lit = lerp(_ShadeColor.rgb * ml.color * 0.55, ml.color, lightAmt);
                float3 col = albedo * (lit + ambient);

                // toon spec
                float3 H = normalize(ml.direction + V);
                float spec = step(0.92, saturate(dot(N, H))) * lightAmt * _SpecStrength;
                col += ml.color * spec;

                // additional lights (point/spot neon)
                #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS)
                uint pixelLightCount = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS);
                    float andl = saturate(dot(N, al.direction) * 0.5 + 0.5);
                    float aatt = al.distanceAttenuation * al.shadowAttenuation;
                    float band = ToonStep(andl, 0.55, 0.12);
                    col += albedo * al.color * aatt * (0.25 + band * 0.9);
                LIGHT_LOOP_END
                #endif

                // rim
                float rim = pow(saturate(1.0 - dot(N, V)), _RimPower);
                col += _RimColor.rgb * rim * _RimStrength * (0.35 + lightAmt * 0.65);
                col += _TeamRim.rgb * rim * _TeamRim.a * 1.6;

                // emission
                col += albedo * emissionMask * _EmissionStrength;

                col = lerp(col, _FlashColor.rgb * 1.5, _FlashAmount);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                if (_OutlineWidth <= 0.0001)
                {
                    o.positionCS = float4(0, 0, -10, 1);
                    return o;
                }
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = normalize(TransformObjectToWorldNormal(v.normalOS));
                float dist = distance(posWS, GetCameraPositionWS());
                float w = _OutlineWidth * clamp(dist / 6.0, 1.0, 3.5);
                posWS += nWS * w;
                o.positionCS = TransformWorldToHClip(posWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DitherClip(i.positionCS, _Fade);
                float3 c = lerp(_OutlineColor.rgb, _TeamRim.rgb, saturate(_TeamRim.a) * 0.85);
                c = lerp(c, _FlashColor.rgb, _FlashAmount * 0.6);
                c = MixFog(c, i.fogFactor);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DitherClip(i.positionCS, _Fade);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DitherClip(i.positionCS, _Fade);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DitherClip(i.positionCS, _Fade);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
