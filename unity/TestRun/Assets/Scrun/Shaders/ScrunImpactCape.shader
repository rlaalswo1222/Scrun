// 임팩트 시안 "별 망토"(12/03): 어깨에서 내려오는 짧은 망토. 바깥(뒤에서 보이는 면)은 밤하늘 남색 + 작은 별 + 로고의 궤도 링 자수,
// 안쪽(몸 쪽 면)은 브랜드 파랑. 별·자수는 UV로 그림(텍스처 없음). 빛 번짐 없이 조명을 받는 천.
//  UV: x = 폭(0 왼쪽 … 1 오른쪽, 뒤에서 볼 때), y = 길이(0 어깨 … 1 아래 끝)
Shader "Scrun/ImpactCape"
{
    Properties
    {
        _Outer ("Outer", Color) = (0.10, 0.13, 0.31, 1)
        _Inner ("Inner", Color) = (0.18, 0.43, 0.89, 1)
        _Star ("Star", Color) = (0.95, 0.97, 1.0, 1)
        _Accent ("Accent", Color) = (0.24, 0.85, 1.0, 1)
        _StarGlow ("Star Self Light", Range(0, 2)) = 0.9
        _Wrap ("Light Wrap", Range(0, 1)) = 0.45
        _Ambient ("Ambient", Range(0, 2)) = 1.0
        _Sheen ("Sheen", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ImpactCape"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Outer; half4 _Inner; half4 _Star; half4 _Accent; half _StarGlow; half _Wrap; half _Ambient; half _Sheen;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // 별 한 층: 칸마다 하나, 위치·크기·보임을 무작위로
            half Stars(float2 uv, float2 cells, float size, float keep, out half tint)
            {
                float2 g = uv * cells; float2 c = floor(g); float2 f = frac(g) - 0.5;
                float h = Hash(c); float h2 = Hash(c + 17.3); float h3 = Hash(c + 41.9);
                tint = step(0.78, h3);
                float2 off = (float2(h, h2) - 0.5) * 0.6;
                float r = size * (0.55 + 0.45 * h2);
                float d = length((f - off) / cells * cells.x) ;   // 칸 비율 보정(가로 기준)
                float aa = max(fwidth(d), 1e-4);
                return (h < keep) ? smoothstep(r + aa, r - aa, d) : 0;
            }
            half4 frag(Varyings i, half face : VFACE) : SV_Target
            {
                bool outer = face > 0;
                float3 n = normalize(i.normalWS) * (outer ? 1.0 : -1.0);
                Light L = GetMainLight();
                half ndl = saturate((dot(n, L.direction) + _Wrap) / (1.0 + _Wrap));
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                half sheen = pow(1.0 - saturate(abs(dot(n, v))), 3.0) * _Sheen;
                half3 light = L.color * ndl + SampleSH(n) * _Ambient;
                half3 c;
                if (outer)
                {
                    half3 base = _Outer.rgb;
                    // 아래로 갈수록 조금 밝은 남색(밤하늘 지평선 느낌)
                    base = lerp(base, base * 1.6, smoothstep(0.35, 1.0, i.uv.y));
                    c = base * light + sheen * L.color * 0.4;
                    half t1, t2;
                    half s1 = Stars(i.uv, float2(9, 11), 0.10, 0.55, t1);
                    half s2 = Stars(i.uv + 0.37, float2(17, 21), 0.06, 0.45, t2);
                    half3 starC = lerp(_Star.rgb, _Accent.rgb, max(t1 * s1, t2 * s2));
                    half s = saturate(s1 + s2 * 0.8);
                    // 궤도 링 자수: 기울인 타원 + 링 위 작은 행성
                    float2 p = i.uv - float2(0.5, 0.40);
                    float a = radians(-16.0); float2 q = float2(p.x * cos(a) - p.y * sin(a), p.x * sin(a) + p.y * cos(a));
                    float e = length(q / float2(0.30, 0.10)) - 1.0;
                    float ew = 0.09; float eaa = max(fwidth(e), 1e-4);
                    half ring = smoothstep(ew + eaa, ew - eaa, abs(e));
                    float2 pl = float2(0.30 * cos(radians(35.0)), 0.10 * sin(radians(35.0)));
                    float2 plq = float2(pl.x * cos(-a) - pl.y * sin(-a), pl.x * sin(-a) + pl.y * cos(-a));
                    float pd = length(p - plq); float paa = max(fwidth(pd), 1e-4);
                    half planet = smoothstep(0.042 + paa, 0.042 - paa, pd);
                    // 가운데 큰 행성(로고의 C 자리)
                    float cd = length(p / float2(1.0, 1.0)); float caa = max(fwidth(cd), 1e-4);
                    half core = smoothstep(0.075 + caa, 0.075 - caa, cd);
                    // 아래 단 테두리
                    half hem = smoothstep(0.955, 0.965, i.uv.y);
                    half3 stitch = _Accent.rgb * (light * 0.6 + _StarGlow * 0.6);
                    c = lerp(c, starC * (light * 0.4 + _StarGlow), s * (1 - core));
                    c = lerp(c, stitch, saturate(ring + hem));
                    c = lerp(c, _Inner.rgb * (light * 0.8 + 0.35), core);
                    c = lerp(c, _Star.rgb * (light * 0.5 + _StarGlow), planet);
                }
                else
                {
                    c = _Inner.rgb * light + sheen * L.color * 0.3;
                }
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
