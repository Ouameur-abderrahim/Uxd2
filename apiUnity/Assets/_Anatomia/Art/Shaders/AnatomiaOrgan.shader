// Anatomia AR — organ shader (URP, mobile friendly, no keywords / no variants).
// Wrapped-diffuse + soft specular + rim, with an animated highlight and per-material alpha.
// Opaque vs transparent is controlled at runtime from C# (OrganShader.Apply) through
// _ZWrite and Material.renderQueue, so a single variant serves both states.
Shader "Anatomia/Organ"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _HighlightColor ("Highlight Color", Color) = (0.25, 0.85, 1, 1)
        _Highlight ("Highlight", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Wrap ("Diffuse Wrap", Range(0, 1)) = 0.45
        _Specular ("Specular", Range(0, 1)) = 0.18
        _Gloss ("Gloss", Range(4, 128)) = 28
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.18
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HighlightColor;
                half _Highlight;
                half _Alpha;
                half _Wrap;
                half _Specular;
                half _Gloss;
                half _RimPower;
                half _RimStrength;
                half _ZWrite;
                half _Cull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light mainLight = GetMainLight();

                half ndl = dot(n, mainLight.direction);
                half diffuse = saturate((ndl + _Wrap) / (1.0h + _Wrap));
                half3 h = normalize(mainLight.direction + v);
                half spec = pow(saturate(dot(n, h)), _Gloss) * _Specular;
                half rim = pow(1.0h - saturate(dot(n, v)), _RimPower);

                half3 ambient = SampleSH(n);
                half3 col = _BaseColor.rgb * (mainLight.color * diffuse + ambient) + spec * mainLight.color;
                col += rim * _RimStrength;

                // Highlight: tint + glowing rim.
                col = lerp(col, _HighlightColor.rgb, _Highlight * 0.35h);
                col += _HighlightColor.rgb * rim * _Highlight * 1.2h;

                // Transparent parts keep a readable silhouette thanks to the rim term.
                half alpha = saturate(_Alpha + rim * _Alpha * 0.6h);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite [_ZWrite]
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _HighlightColor;
                half _Highlight;
                half _Alpha;
                half _Wrap;
                half _Specular;
                half _Gloss;
                half _RimPower;
                half _RimStrength;
                half _ZWrite;
                half _Cull;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth (A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth (V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
