Shader "URP/RobotVideoSphere"
{
    Properties
    {
        _LeftTex     ("Left Eye Video",  2D)    = "black" {}
        _RightTex    ("Right Eye Video", 2D)    = "black" {}
        _FovH        ("Field Of View (horizontal, degrees)", Float) = 102.0
        _FovV        ("Field Of View (vertical, degrees, 0 = derive from aspect)", Float) = 0.0
        _PrincipalOffset ("Principal point offset (uv)", Vector) = (0, 0, 0, 0)
        _Tint        ("Tint",            Color) = (1, 1, 1, 1)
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
                float4 _LeftTex_TexelSize;
                float4 _RightTex_TexelSize;
                float  _FovH;
                float  _FovV;
                float4 _PrincipalOffset;
                float4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS      : TEXCOORD0;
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
                OUT.dirOS      = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 dir = normalize(IN.dirOS);

                // Behind the camera: no image data here.
                if (dir.z <= 0.0) return half4(0, 0, 0, 1);

                // Horizontal FOV is the single source of truth. The vertical FOV is
                // derived from the texture's aspect ratio so the projection stays
                // self-consistent for any streamed resolution (assumes square pixels /
                // a rectilinear image). Set _FovV > 0 to override the derived value.
                float texAspect = _LeftTex_TexelSize.z / max(_LeftTex_TexelSize.w, 1.0);
                float tanHalfH  = tan(radians(_FovH * 0.5));
                float tanHalfV  = _FovV > 0.0 ? tan(radians(_FovV * 0.5)) : tanHalfH / texAspect;

                // _PrincipalOffset shifts the optical centre (maps to real-camera cx/cy
                // as (cx/width - 0.5, cy/height - 0.5); also a by-eye vertical calibration).
                float2 uv = float2(
                    0.5 + 0.5 * (dir.x / dir.z) / tanHalfH,
                    0.5 + 0.5 * (dir.y / dir.z) / tanHalfV
                ) + _PrincipalOffset.xy;

                // Outside the camera's frustum on the image plane.
                if (any(uv < 0.0) || any(uv > 1.0)) return half4(0, 0, 0, 1);

                half4 col = unity_StereoEyeIndex == 0
                    ? SAMPLE_TEXTURE2D(_LeftTex,  sampler_LeftTex,  uv)
                    : SAMPLE_TEXTURE2D(_RightTex, sampler_RightTex, uv);

                return col * _Tint;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
