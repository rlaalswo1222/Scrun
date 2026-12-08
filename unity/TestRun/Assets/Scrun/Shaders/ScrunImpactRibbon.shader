// 임팩트 시안 "바람 리본"(12/03): 손목에서 뒤로 흐르는 천 리본 한 장. 빛 번짐 없이 천처럼 조명을 받음(앞뒤 두 면).
// 색은 정점 색(손 쪽 시안 → 끝 브랜드 파랑), 끝으로 갈수록 투명. 앞뒤 면 색을 조금 다르게(_BackTint) 해서 꼬일 때 결이 보임.
// 2차(12/03): 빛 선·번개도 이 셰이더로. _Unlit 1이면 조명 대신 정점 색 그대로(밝기 1 이하라 블룸으로 번지지 않음), _Core는 폭 가운데 흰 심.
Shader "Scrun/ImpactRibbon"
{
    Properties
    {
        _Wrap ("Light Wrap", Range(0, 1)) = 0.5
        _Ambient ("Ambient", Range(0, 2)) = 1.0
        _Glow ("Self Light", Range(0, 1)) = 0.25
        _BackTint ("Back Face Tint", Color) = (0.78, 0.86, 1.0, 1)
        _Sheen ("Sheen", Range(0, 1)) = 0.35
        _Unlit ("Unlit", Range(0, 1)) = 0
        _Core ("Core", Range(0, 1)) = 0
        _CoreColor ("Core Color", Color) = (0.96, 0.99, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ImpactRibbon"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Wrap; half _Ambient; half _Glow; half4 _BackTint; half _Sheen; half _Unlit; half _Core; half4 _CoreColor;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; float2 uv : TEXCOORD2; half fog : TEXCOORD3; };
            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color; o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i, half face : VFACE) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (face > 0 ? 1.0 : -1.0);
                Light L = GetMainLight();
                half ndl = saturate((dot(n, L.direction) + _Wrap) / (1.0 + _Wrap));
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                half sheen = pow(1.0 - saturate(abs(dot(n, v))), 3.0) * _Sheen;   // 비스듬히 보이는 곳이 살짝 밝게(천 광택)
                half3 base = i.color.rgb * (face > 0 ? half3(1, 1, 1) : _BackTint.rgb);
                half3 c = base * (L.color * ndl + SampleSH(n) * _Ambient) + base * _Glow + sheen * L.color * 0.5;
                // 가장자리(폭 방향)를 조금 더 진하게 → 천의 두께감
                half edge = 1.0 - smoothstep(0.75, 1.0, abs(i.uv.y * 2.0 - 1.0)) * 0.25;
                c *= edge;
                c = lerp(c, i.color.rgb, _Unlit);
                half core = exp(-pow((i.uv.y - 0.5) / 0.17, 2.0)) * _Core;
                c = lerp(c, _CoreColor.rgb, core);
                c = MixFog(c, i.fog);
                return half4(c, i.color.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
