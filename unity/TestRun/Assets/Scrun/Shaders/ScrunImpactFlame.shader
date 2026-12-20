// 임팩트 "불꽃 발자국"(12/03, Figma 이름 그대로): 입자 없이 그린 만화 불꽃.
//  _Mode 0 = 디딘 자리의 밑창 모양 불씨 자국(땅에 눕힌 면, 고스트 발자국과 같은 밑창 모양이지만 주황 불씨 색)
//  _Mode 1 = 그 위로 잠깐 솟는 불꽃(카메라를 보는 세운 면): 둥근 밑동 + 뾰족한 끝 + 옆 작은 불꽃 둘, 겉·가운데·심 세 겹
//  _Mode 2 = 디딜 때 0.2초 터지는 만화 불티 별(스파크 트레일·번개 질주): 긴 가시 넷 + 짧은 가시 넷, 흰 심 + 색 테두리
//  _Mode 3 = 바람 자국(4차): 길과 나란히 세운 면에 바람 결 두 줄(위로 굽은 호), _Prog로 앞에서 뒤로 그려짐
//  테두리는 또렷하게(fwidth 한 픽셀만 부드럽게), 밝기 1 이하(블룸으로 번지지 않음). 흔들림은 _ImpactTime(전역)으로
Shader "Scrun/ImpactFlame"
{
    Properties
    {
        _Mode ("Mode (0 print, 1 flame)", Float) = 1
        _Outer ("Outer", Color) = (1, 0.45, 0.16, 1)
        _Mid ("Mid", Color) = (1, 0.70, 0.24, 1)
        _CoreC ("Core", Color) = (1, 0.95, 0.66, 1)
        _Fade ("Fade", Range(0, 1)) = 1
        _Seed ("Seed", Float) = 0
        _Side ("Side (+1 R, -1 L)", Float) = 1
        _Prog ("Progress", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ImpactFlame"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Mode; half4 _Outer; half4 _Mid; half4 _CoreC; half _Fade; half _Seed; half _Side; half _Prog;
            CBUFFER_END
            float _ImpactTime;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float SMin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1.0 - h); }
            // 불꽃 반폭: 아래 0–0.30은 둥근 밑동, 위는 끝으로 가늘어짐(0.98에서 0)
            float W(float y)
            {
                if (y < 0.0) return -1.0;
                if (y < 0.30) return 0.62 * sqrt(saturate(1.0 - pow((y - 0.30) / 0.30, 2.0)));
                return 0.62 * pow(saturate(1.0 - (y - 0.30) / 0.68), 1.5);
            }
            half Mask(float d) { float aa = max(fwidth(d), 1e-4); return smoothstep(aa, -aa, d); }
            half4 frag(Varyings i) : SV_Target
            {
                half3 c; half a;
                if (_Mode > 2.5)
                {
                    float2 q = i.uv;
                    float u = _Side >= 0 ? q.x : 1.0 - q.x;          // 0 앞 → 1 뒤(달리는 반대쪽으로 그려짐)
                    float2 c0 = float2(0.5, -0.55);
                    float L = length(q - c0);
                    float tp1 = pow(saturate(sin(3.14159 * saturate((q.x - 0.04) / 0.92))), 0.7);
                    float tp2 = pow(saturate(sin(3.14159 * saturate((q.x - 0.18) / 0.66))), 0.7);
                    float w1 = 0.052 * tp1, w2 = 0.038 * tp2;
                    float d1 = abs(L - 1.15) - w1, d2 = abs(L - 0.93) - w2;
                    half m = Mask(min(d1, d2));
                    half wipe = smoothstep(_Prog + 0.03, _Prog - 0.03, u);
                    float core = saturate(1.0 - min(abs(L - 1.15) / max(w1, 1e-3), abs(L - 0.93) / max(w2, 1e-3)));
                    c = lerp(_Outer.rgb, _CoreC.rgb, core);
                    a = m * wipe * _Fade;
                }
                else if (_Mode > 1.5)
                {
                    float2 p = i.uv * 2.0 - 1.0;
                    float r = length(p); float ang = atan2(p.y, p.x) + _Seed;
                    float longS = pow(abs(cos(ang * 2.0)), 5.0);             // 긴 가시 넷(4차: 굵게)
                    float shortS = pow(abs(sin(ang * 2.0)), 7.0) * 0.6;      // 짧은 가시 넷(사이사이)
                    float R = 0.30 + 0.68 * max(longS, shortS);
                    float dO = r - R;
                    float dI = r - R * 0.55;
                    half mo = Mask(dO), mi = Mask(dI);
                    c = lerp(_Outer.rgb, _CoreC.rgb, mi);
                    a = mo * _Fade;
                }
                else if (_Mode < 0.5)
                {
                    // 밑창 모양(GhostPrint와 같은 모양): 가운데 노란 심 → 가장자리 주황, 테두리 한 줄 밝게
                    float2 p = i.uv * 2.0 - 1.0;
                    p.x *= (_Side >= 0 ? 1.0 : -1.0);
                    float px = p.x - 0.10 * exp(-pow((p.y + 0.05) / 0.35, 2.0));
                    float toe = length(float2(px, (p.y - 0.32) * 1.12)) - 0.66;
                    float heel = length(float2(px * 1.1, (p.y + 0.48) * 1.05)) - 0.52;
                    float d = SMin(toe, heel, 0.4);
                    half inside = Mask(d);
                    half t = smoothstep(-0.55, 0.0, d);
                    c = lerp(_CoreC.rgb, _Outer.rgb, t);
                    half rim = exp(-pow((d + 0.07) / 0.045, 2.0));
                    c = lerp(c, _Mid.rgb, rim * 0.8);
                    a = inside * _Fade;
                }
                else
                {
                    float y = i.uv.y; float x = (i.uv.x - 0.5) * 2.0;
                    float t = _ImpactTime * 1.0 + _Seed;
                    float wob = (sin(y * 7.0 - t * 14.0) * 0.10 + sin(y * 13.0 - t * 21.0 + 1.3) * 0.04) * y;
                    float xs = x - wob;
                    float tip = 1.0 + sin(t * 9.0) * 0.05;
                    float dOuter = abs(xs) - W(y / tip);
                    // 옆 작은 불꽃 둘(왼쪽이 조금 큼)
                    float dL = abs((x + 0.40) - wob * 0.6) - 0.44 * W(y / 0.58);
                    float dR = abs((x - 0.42) - wob * 0.6) - 0.38 * W(y / 0.50);
                    float o = min(dOuter, min(dL, dR));
                    float dMid = abs(xs) - 0.70 * W(y / (0.74 * tip));
                    float dCore = abs(xs * 1.05) - 0.40 * W(y / 0.52);
                    half mo = Mask(o), mm = Mask(dMid), mc = Mask(dCore);
                    c = _Outer.rgb;
                    c = lerp(c, _Mid.rgb, mm);
                    c = lerp(c, _CoreC.rgb, mc);
                    a = mo * _Fade;
                }
                c = MixFog(c, i.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
