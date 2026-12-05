// Draws the live webcam image behind every 3D object (Background queue, no depth write, always passes depth test).
Shader "Anatomia/WebcamBackground"
{
    Properties
    {
        _MainTex ("Webcam", 2D) = "black" {}
        _UVScaleOffset ("UV scale (xy) offset (zw)", Vector) = (1, 1, 0, 0)
        _Rotation ("Rotation (degrees, multiple of 90)", Float) = 0
        _Dim ("Dim", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "WebcamBackground"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _UVScaleOffset;
                float _Rotation;
                float _Dim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                float2 uv = v.uv - 0.5;
                float a = radians(_Rotation);
                float s = sin(a), c = cos(a);
                uv = float2(c * uv.x - s * uv.y, s * uv.x + c * uv.y);
                o.uv = uv * _UVScaleOffset.xy + 0.5 + _UVScaleOffset.zw;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                return half4(col * (1.0h - _Dim), 1.0h);
            }
            ENDHLSL
        }
    }
}
