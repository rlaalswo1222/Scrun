// 임팩트 오라(12/03 상준 "임팩트는 평상시 뛸 때도 등장해야 해, 오로라든 효과든 자연스럽게"): 아바타 몸·옷을 몸 겉면 바로 바깥(_Width m)으로
// 한 겹 더 그려 테두리(프레넬)만 빛나게. 몸과 똑같이 움직여 늦게 따라오는 부품이 없고, 입자·가산 합성·블룸 없이 밝기 1 이하의 또렷한 테두리.
// 임팩트마다 테두리 안의 무늬가 다름(_Mode):
//  0 스파크 트레일: 얇은 시안 테두리 + 몸 겉면에 붙은 작은 반짝점(몸 쉬는 자세 좌표에 고정, 차례로 반짝)
//  1 바람 자국: 흰·청록 테두리 + 몸을 앞에서 뒤로 스쳐 지나가는 얇은 바람 결
//  2 불꽃 발자국: 발·종아리 쪽이 진한 주황 테두리 + 위로 일렁이며 허리에서 사라지는 불꽃 혀
//  3 별빛 오라: 금빛 ↔ 청록이 아래에서 위로 천천히 흐르는 오로라 테두리 + 반짝이는 별점
//  4 번개 질주: 노랑 테두리 + 1.6초마다 0.2초 다리에서 머리로 타고 오르는 지그재그 전기
// _Origin = 러너 발밑(세계), _Fwd = 달리는 방향, _Height = 아바타 키. 시간은 전역 _ImpactTime(RunImpact가 넣음). 반짝점 자리는 uv2(쉬는 자세 좌표)
Shader "Scrun/ImpactAura"
{
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Color ("Rim Color", Color) = (0.24, 0.85, 1, 1)
        _Color2 ("Accent Color", Color) = (1, 1, 1, 1)
        _Width ("Shell Width (m)", Float) = 0.01
        _Rim ("Rim Power", Range(0.5, 8)) = 3
        _Alpha ("Alpha", Range(0, 1)) = 0.6
        _Origin ("Origin", Vector) = (0, 0, 0, 0)
        _Fwd ("Forward", Vector) = (0, 0, 1, 0)
        _Height ("Height", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ImpactAura"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Mode; half4 _Color; half4 _Color2; float _Width; half _Rim; half _Alpha; float4 _Origin; float4 _Fwd; float _Height;
            CBUFFER_END
            float _ImpactTime;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 rest : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 rest : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 nWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz) + normalize(nWS) * _Width;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = nWS; o.rest = i.rest;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float Hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            // 쉬는 자세 좌표 격자마다 하나씩, 저마다 다른 때 반짝(몸 겉면에 붙어 있음)
            half Speckle(float3 rest, float scale, float keep, float t)
            {
                float3 g = rest * scale; float3 c = floor(g); float h = Hash(c);
                float3 f = frac(g) - 0.5;
                half dotm = smoothstep(0.32, 0.12, length(f));
                half tw = pow(saturate(sin(t * 2.6 + h * 40.0)), 10.0);
                return (h > keep ? 1.0 : 0.0) * dotm * tw;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                half fres = 1.0 - saturate(dot(n, v));
                // 테두리만: 실루엣 가까이(fres 높은 곳)에서만 켜지고 안쪽은 완전히 비움(밝은 구간에서 몸이 뿌옇게 덮이지 않게)
                half lo = 0.56 - 0.05 * _Rim;
                half rim = smoothstep(lo, lo + 0.22, fres);
                float t = _ImpactTime;
                float3 rel = i.positionWS - _Origin.xyz;
                float h = saturate(rel.y / max(_Height, 0.1));
                float along = dot(rel, normalize(_Fwd.xyz));
                half3 c = _Color.rgb; half a = rim * 0.55;
                if (_Mode < 0.5)
                {
                    half s = Speckle(i.rest, 10.0, 0.72, t);
                    a = rim * 0.5 + s * 0.85;
                    c = lerp(_Color.rgb, _Color2.rgb, s);
                }
                else if (_Mode < 1.5)
                {
                    // 앞에서 뒤로 흐르는 결(달리는 반대 방향), 높이마다 조금씩 어긋나게
                    half band = smoothstep(0.62, 1.0, sin(along * 9.0 + t * 9.0 + h * 4.0));
                    a = rim * (0.35 + 0.65 * band);
                    c = lerp(_Color.rgb, _Color2.rgb, band);
                }
                else if (_Mode < 2.5)
                {
                    half low = 1.0 - smoothstep(0.12, 0.55, h);
                    float fl = sin(h * 18.0 - t * 7.0 + rel.x * 9.0) * 0.5 + sin(h * 31.0 - t * 11.0 + rel.z * 13.0) * 0.3;
                    half tongue = smoothstep(0.15, 0.6, fl + low * 0.8 - h * 0.6);
                    a = rim * (0.08 + 0.92 * low) * (0.55 + 0.45 * tongue);
                    c = lerp(_Color2.rgb, _Color.rgb, saturate(h * 2.2 + (1.0 - tongue) * 0.3));
                }
                else if (_Mode < 3.5)
                {
                    half aur = 0.5 + 0.5 * sin(h * 5.5 - t * 1.4 + rel.x * 2.0);
                    c = lerp(_Color.rgb, _Color2.rgb, aur);
                    half s = Speckle(i.rest, 9.0, 0.74, t);
                    a = rim * (0.45 + 0.25 * aur) + s * 0.9;
                    c = lerp(c, half3(1, 0.98, 0.9), s);
                }
                else
                {
                    float ph = frac(t / 1.6);
                    half on = step(ph, 0.14);
                    float rise = saturate(ph / 0.14);            // 0.2초 동안 다리에서 머리로
                    float zz = abs(frac(h * 6.0 + sin(along * 23.0 + floor(t * 14.0) * 1.7) * 0.18) - 0.5);
                    half zline = smoothstep(0.07, 0.02, zz) * step(h, rise + 0.05) * on;
                    a = rim * 0.45 + zline * 0.95 * saturate(rim * 3.0);
                    c = lerp(_Color.rgb, _Color2.rgb, zline);
                }
                c = MixFog(c, i.fog);
                return half4(c, saturate(a) * _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
