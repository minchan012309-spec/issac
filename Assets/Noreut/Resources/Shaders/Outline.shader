// 물체를 법선 방향으로 부풀려 빛나는 테두리를 만든다. 두께는 화면 픽셀 기준.
// 먼저 물체 자리를 스텐실에 찍어 두고(색 없음), 그 바깥만 칠한다.
// 스텐실로 한 화소를 한 번만 칠해서, 안쪽부터 그린 껍질 위에 바깥 껍질이 겹치지 않는다.
Shader "Noreut/Outline"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _Width ("Width", Float) = 3
        _Bias ("Toward camera", Float) = 0.06
        _Comp ("Stencil compare", Float) = 6
        _Mask ("Color mask", Float) = 15
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" }
        Pass
        {
            Name "Outline"
            Cull Off
            ZWrite Off
            ZTest LEqual
            ColorMask [_Mask]
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 7 Comp [_Comp] Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Width;
                float _Bias;
                float _Comp;
                float _Mask;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 view = TransformWorldToView(TransformObjectToWorld(v.positionOS.xyz));
                o.positionCS = TransformWViewToHClip(view);
                // 깊이만 카메라 쪽으로 당겨, 바닥에 놓인 물건도 아래쪽 빛이 바닥에 묻히지 않게 한다.
                float4 pulled = TransformWViewToHClip(view + float3(0, 0, _Bias));
                o.positionCS.z = pulled.z / pulled.w * o.positionCS.w;
                float2 n = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(v.normalOS)).xy;
                n = n / max(length(n), 1e-4);
                o.positionCS.xy += n * _Width * 2.0 * o.positionCS.w / _ScreenParams.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
