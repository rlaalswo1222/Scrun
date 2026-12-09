// 고스트 빛 발자국(12/02 상준 "발자국이 진해서 다듬으면 좋겠어, 캐릭터에 맞게"): 캐릭터 운동화 밑창 모양.
// 납작한 사각형(GhostLook이 발 자리에 발끝 방향으로 둠, 크기는 아바타 밑창을 재서)에 그리는 더하기 빛.
//  - 모양: 앞꿈치 원 + 뒤꿈치 원을 부드럽게 이은 땅콩형(가운데 아치가 안쪽으로 들어감). _Side(+1 오른발, −1 왼발)로 거울
//  - 빛: 속은 옅게(_Fill), 가장자리 안쪽만 살짝 밝게(_Edge) → 눌린 자국처럼. 밑창 줄무늬(_Tread)는 아주 옅게
//  - 색은 고스트 유리(Scrun/GhostGlass) 쪽 흰 하늘색. 세기(_Intensity)는 GhostLook이 자국마다 줄여 가며 사라지게 함
Shader "Scrun/GhostPrint"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.62, 0.82, 1.0, 1)
        _Intensity ("Intensity", Range(0, 3)) = 0.8
        _Fill ("Fill", Range(0, 1)) = 0.4
        _Edge ("Edge", Range(0, 2)) = 1.0
        _EdgeWidth ("Edge Width (0–1)", Range(0.01, 0.3)) = 0.09
        _Soft ("Edge Softness (0–1)", Range(0.005, 0.2)) = 0.05
        _Tread ("Tread Lines", Range(0, 1)) = 0.25
        _Side ("Side (+1 R, -1 L)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "GhostPrint"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Intensity; half _Fill; half _Edge; half _EdgeWidth; half _Soft; half _Tread; half _Side;
            CBUFFER_END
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
            // 부드러운 합집합(두 원을 잇는 허리)
            float SMin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1.0 - h); }
            half4 frag(Varyings i) : SV_Target
            {
                // x: 옆(−1–1), y: 앞뒤(−1 뒤꿈치 – 1 발끝)
                float2 p = i.uv * 2.0 - 1.0;
                p.x *= (_Side >= 0 ? 1.0 : -1.0);
                // 아치: 가운데쯤 안쪽(오른발 기준 −x)이 들어감 → 그 높이의 단면을 바깥쪽(+x)으로 밀어 잼
                // 캐릭터 운동화는 둥글고 넓음(밑창 약 0.2 x 0.28m) → 뒤꿈치를 크게, 허리는 살짝만 잘록하게(12/02 처음 안은 땅콩처럼 끊겨 보였음)
                float px = p.x - 0.10 * exp(-pow((p.y + 0.05) / 0.35, 2.0));
                float toe = length(float2(px * 1.0, (p.y - 0.32) * 1.12)) - 0.66;
                float heel = length(float2(px * 1.1, (p.y + 0.48) * 1.05)) - 0.52;
                float d = SMin(toe, heel, 0.4);                       // 0 = 밑창 테두리, 음수 = 안
                half aa = max(fwidth(d), 1e-3);
                half inside = smoothstep(_Soft + aa, -_Soft - aa, d);
                half edge = exp(-pow((d + _EdgeWidth * 0.6) / max(_EdgeWidth, 1e-3), 2.0)) * inside;
                half tread = 1.0h - _Tread * 0.5h * (1.0h + cos(p.y * 3.14159 * 7.0)) * saturate(-d / 0.15);
                half g = (_Fill * inside * tread + _Edge * edge) * _Intensity;
                half3 c = _Color.rgb * g;
                c = MixFogColor(c, half3(0, 0, 0), i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
