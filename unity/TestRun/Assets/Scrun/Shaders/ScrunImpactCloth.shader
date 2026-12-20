// 임팩트 소품 천(12/03 상준 "몸에 입는 소품"): 스카프 꼬리·발목 리본·망토를 앞뒤 두 면으로. 빛 효과 없이 조명을 받는 천.
//  UV: x = 폭(0–1), y = 길이(0 매듭 쪽 … 1 끝)
//  _Mode 0 = 바탕 + 양옆 가장자리 줄(리본), 1 = 비스듬한 줄무늬(스카프), 2 = 밤하늘 + 별 + 궤도 링 자수(망토, 바깥 면만)
Shader "Scrun/ImpactCloth"
{
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Front ("Front", Color) = (0.24, 0.85, 1, 1)
        _Back ("Back", Color) = (0.18, 0.43, 0.89, 1)
        _Stripe ("Stripe", Color) = (1, 1, 1, 1)
        _Star ("Star", Color) = (0.95, 0.97, 1.0, 1)
        _Accent ("Accent", Color) = (0.24, 0.85, 1.0, 1)
        _Wrap ("Light Wrap", Range(0, 1)) = 0.45
        _Ambient ("Ambient", Range(0, 2)) = 1.0
        _Sheen ("Sheen", Range(0, 1)) = 0.3
        _Self ("Self Light", Range(0, 1)) = 0.12
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ImpactCloth"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Mode; half4 _Front; half4 _Back; half4 _Stripe; half4 _Star; half4 _Accent; half _Wrap; half _Ambient; half _Sheen; half _Self;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv; o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            half Stars(float2 uv, float2 cells, float size, float keep)
            {
                float2 g = uv * cells; float2 c = floor(g); float2 f = frac(g) - 0.5;
                float h = Hash(c); float h2 = Hash(c + 17.3);
                float2 off = (float2(h, h2) - 0.5) * 0.6;
                float d = length((f - off) * float2(1.0, cells.x / cells.y));
                float aa = max(fwidth(d), 1e-4);
                return (h < keep) ? smoothstep(size + aa, size - aa, d) : 0;
            }
            half Band(float d, float w) { float aa = max(fwidth(d), 1e-4); return smoothstep(w + aa, w - aa, abs(d)); }
            half4 frag(Varyings i, half face : VFACE) : SV_Target
            {
                bool front = face > 0;
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                Light L = GetMainLight();
                half ndl = saturate((dot(n, L.direction) + _Wrap) / (1.0 + _Wrap));
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                half sheen = pow(1.0 - saturate(abs(dot(n, v))), 3.0) * _Sheen;
                half3 light = L.color * ndl + SampleSH(n) * _Ambient + _Self;
                half3 base = front ? _Front.rgb : _Back.rgb;
                if (_Mode < 0.5)
                {
                    half edge = Band(abs(i.uv.x - 0.5) - 0.40, 0.06);
                    base = lerp(base, _Stripe.rgb, edge);
                }
                else if (_Mode < 1.5)
                {
                    half st = Band(frac(i.uv.y * 6.0 + i.uv.x * 0.8) - 0.5, 0.12);
                    base = lerp(base, _Stripe.rgb, st * 0.9);
                    half tip = smoothstep(0.93, 0.95, i.uv.y);
                    base = lerp(base, _Stripe.rgb, tip);
                }
                else if (front)
                {
                    base = lerp(base, base * 1.5, smoothstep(0.35, 1.0, i.uv.y));
                    half s = saturate(Stars(i.uv, float2(8, 10), 0.12, 0.55) + Stars(i.uv + 0.37, float2(15, 19), 0.07, 0.45) * 0.8);
                    float2 p = i.uv - float2(0.5, 0.42);
                    float a = radians(-16.0); float2 q = float2(p.x * cos(a) - p.y * sin(a), p.x * sin(a) + p.y * cos(a));
                    half ring = Band(length(q / float2(0.30, 0.10)) - 1.0, 0.09);
                    half core = Band(length(p) - 0.0, 0.075);
                    half hem = smoothstep(0.955, 0.965, i.uv.y);
                    half3 c0 = base * light + sheen * L.color * 0.4;
                    c0 = lerp(c0, _Star.rgb, s * (1 - core));
                    c0 = lerp(c0, _Accent.rgb * (light * 0.6 + 0.5), saturate(ring + hem));
                    c0 = lerp(c0, _Back.rgb * (light * 0.8 + 0.35), core);
                    c0 = MixFog(c0, i.fog);
                    return half4(c0, 1);
                }
                half3 c = base * light + sheen * L.color * 0.35;
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
