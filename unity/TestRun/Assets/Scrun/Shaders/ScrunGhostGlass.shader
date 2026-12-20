// 고스트 유리(12/02 상준 "지금 너무 번져서 별로, 라이브러리 적극 활용, 이런 느낌(우윳빛 유리 고스트) 생각했어"):
// 빛을 내는 대신 URP 조명 라이브러리(UniversalFragmentPBR: 해·그림자·주변광·반사)로 비춘 우윳빛 반투명 유리 몸 + 얇고 또렷한 테두리.
//  - 깊이 먼저(GhostDepth): 팔다리·옷이 몸 뒤로 겹쳐 비치지 않고 한 덩어리로
//  - 몸(GhostGlass): 미리 곱한 반투명(Blend One OneMinusSrcAlpha) → 반사 하이라이트가 투명해도 또렷하게 남음(URP Lit의 "Preserve Specular"와 같은 방식)
//    가운데는 _BodyAlpha, 가장자리로 갈수록 진해짐(프레넬). 안쪽 산란(_Inner)으로 얇은 곳이 밝게, 테두리(_Rim)는 얇고 블룸 문턱 근처까지만
//  - 서리 굴절(_GHOST_REFRACT, 선택): 몸 뒤 배경(_CameraOpaqueTexture)을 법선만큼 비틀고 흐리게 비춤. URP 에셋의 Opaque Texture를 켜야 함(폰은 꺼져 있음)
//  - 가까우면 사라짐(_NearFade, H2와 같음), 시간 전역 _GhostTime(숨쉬기), 그림자 패스 없음
Shader "Scrun/GhostGlass"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette (옷 경계용, 없어도 됨)", 2D) = "white" {}
        _Tint ("Glass Tint", Color) = (0.82, 0.92, 1.0, 1)
        _BodyAlpha ("Body Alpha", Range(0, 1)) = 0.5
        _EdgeAlpha ("Edge Alpha", Range(0, 1)) = 0.9
        _EdgePower ("Edge Power", Range(0.5, 8)) = 2.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.82
        _Wrap ("Soft Diffuse Wrap", Range(0, 1)) = 0.45
        [HDR] _Inner ("Inner Scatter", Color) = (0.30, 0.45, 0.65, 1)
        _InnerPower ("Inner Scatter Power", Range(0.5, 6)) = 1.6
        [HDR] _Rim ("Rim", Color) = (0.85, 1.0, 1.15, 1)
        _RimPower ("Rim Power", Range(1, 12)) = 5.0
        _Detail ("Clothes Detail", Range(0, 1)) = 0.25
        _Breath ("Breath", Range(0, 1)) = 0.0
        _BreathSpeed ("Breath Speed (Hz)", Float) = 0.9
        _Refract ("Refract Strength (UV)", Range(0, 0.08)) = 0.025
        _Frost ("Frost Blur (UV)", Range(0, 0.02)) = 0.006
        [Toggle(_GHOST_REFRACT)] _UseRefract ("Frosted Refraction (needs Opaque Texture)", Float) = 0
        _NearFade ("Near Camera Fade", Range(0, 1)) = 1
        _NearStart ("Near Fade Start (m)", Float) = 5.0
        _NearEnd ("Near Fade End (m)", Float) = 3.0
        _Alpha ("Overall Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Tint; half _BodyAlpha; half _EdgeAlpha; half _EdgePower;
            half _Smoothness; half _Wrap;
            half4 _Inner; half _InnerPower;
            half4 _Rim; half _RimPower;
            half _Detail; half _Breath; half _BreathSpeed;
            half _Refract; half _Frost; half _UseRefract;
            half _NearFade; half _NearStart; half _NearEnd; half _Alpha;
        CBUFFER_END
        float _GhostTime;
        float GhostT() { return _GhostTime > 0.0 ? _GhostTime : _Time.y; }
        // 앱 C# App/Run/GhostFade.cs의 GhostFade.Keep과 같은 식(발자국·"어제의 나" 이름표가 몸과 같이 사라짐). 바꾸면 둘 다
        half NearKeep(float3 positionWS)
        {
            float dist = length(GetCameraPositionWS() - positionWS);
            return 1.0h - _NearFade * (1.0h - smoothstep(_NearEnd, _NearStart, dist));
        }
        ENDHLSL

        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(NearKeep(i.positionWS) - 0.5h); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "GhostGlass"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Back
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _GHOST_REFRACT
            #define _ALPHAPREMULTIPLY_ON 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(_GHOST_REFRACT)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndv = saturate(dot(n, v));
                half edge = pow(1.0h - ndv, _EdgePower);
                half keep = NearKeep(i.positionWS) * _Alpha;

                half lum = dot(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb, half3(0.299h, 0.587h, 0.114h));
                half cloth = lerp(1.0h, 0.8h + 0.3h * lum, _Detail);
                half breath = 1.0h + _Breath * sin(GhostT() * _BreathSpeed * 6.2831853);

                // URP 조명 라이브러리: 해(그림자 받음)·주변광(SH)·반사 프로브·하이라이트
                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                // 부드러운 확산: 법선을 해 쪽으로 조금 감싸 반대쪽도 너무 어둡지 않게(우윳빛 유리)
                Light sun0 = GetMainLight();
                d.normalWS = normalize(lerp(n, sun0.direction, _Wrap * 0.35h));
                d.viewDirectionWS = v;
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = _Tint.rgb * cloth;
                s.alpha = saturate(lerp(_BodyAlpha, _EdgeAlpha, edge)) * keep;
                s.metallic = 0; s.specular = 0; s.smoothness = _Smoothness; s.occlusion = 1;
                s.normalTS = half3(0, 0, 1);
                // 안쪽 산란(가장자리 쪽이 은은히 밝음) + 얇고 또렷한 테두리. 둘 다 미리 곱하지 않은 빛이라 알파와 따로 더함
                half3 glow = (_Inner.rgb * pow(1.0h - ndv, _InnerPower) + _Rim.rgb * pow(1.0h - ndv, _RimPower)) * breath * keep;
                s.emission = 0;

                half4 c = UniversalFragmentPBR(d, s);   // 미리 곱한 확산 + 하이라이트, 알파
                c.rgb += glow;

                #if defined(_GHOST_REFRACT)
                // 서리 굴절: 화면 쪽 법선만큼 비틀고, 5점 평균으로 흐리게. 유리색을 곱해 비춤
                float2 suv = d.normalizedScreenSpaceUV;
                float3 nv = mul((float3x3)UNITY_MATRIX_V, n);
                float2 off = nv.xy * _Refract * (0.4 + 0.6 * (1.0 - ndv));
                float2 uv0 = suv + off;
                half3 bg = SampleSceneColor(uv0) * 0.4h;
                bg += SampleSceneColor(uv0 + float2( _Frost, 0)) * 0.15h;
                bg += SampleSceneColor(uv0 + float2(-_Frost, 0)) * 0.15h;
                bg += SampleSceneColor(uv0 + float2(0,  _Frost)) * 0.15h;
                bg += SampleSceneColor(uv0 + float2(0, -_Frost)) * 0.15h;
                half cover = c.a;                         // 유리가 가린 만큼
                c.rgb += bg * lerp(half3(1, 1, 1), _Tint.rgb, 0.6h) * (1.0h - cover) * keep;
                c.a = lerp(c.a, 1.0h, keep);              // 뒤 배경을 직접 그렸으니 덮어씀(가까이 사라질 때는 원래대로)
                #endif

                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
