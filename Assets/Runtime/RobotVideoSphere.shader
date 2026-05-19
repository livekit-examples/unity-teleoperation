Shader "URP/RobotVideoSphere"
{
    Properties
    {
        _LeftTex  ("Left Eye Video",  2D)    = "black" {}
        _RightTex ("Right Eye Video", 2D)    = "black" {}
        _Tint     ("Tint",            Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType"     = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue"          = "Geometry"
        }

        // Render the inside of the sphere.
        Cull Front

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex   vert
            #pragma fragment frag

            #pragma multi_compile_instancing
            #pragma multi_compile _ STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_LeftTex);  SAMPLER(sampler_LeftTex);
            TEXTURE2D(_RightTex); SAMPLER(sampler_RightTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _LeftTex_ST;
                float4 _RightTex_ST;
                float4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv         = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 leftUV  = TRANSFORM_TEX(IN.uv, _LeftTex);
                float2 rightUV = TRANSFORM_TEX(IN.uv, _RightTex);

                half4 left  = SAMPLE_TEXTURE2D(_LeftTex,  sampler_LeftTex,  leftUV);
                half4 right = SAMPLE_TEXTURE2D(_RightTex, sampler_RightTex, rightUV);

                half4 col = unity_StereoEyeIndex == 0 ? left : right;
                return col * _Tint;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
