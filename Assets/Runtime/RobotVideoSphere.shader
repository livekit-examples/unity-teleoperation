Shader "URP/RobotVideoSphere"
{
    // The lens parameters below are normally driven at runtime by RobotVideoSphere.cs
    // from the calibration the camera publishes; the values authored here are the
    // fallback when nothing is published (or when that is switched off on the component).
    Properties
    {
        _LeftTex     ("Left Eye Video",  2D)    = "black" {}
        _RightTex    ("Right Eye Video", 2D)    = "black" {}
        _FovH        ("Field Of View (horizontal, degrees)", Float) = 102.0
        _FovV        ("Field Of View (vertical, degrees, 0 = derive from aspect)", Float) = 0.0
        _PrincipalOffset ("Principal point offset (uv)", Vector) = (0, 0, 0, 0)

        // Lens-undistortion path (raw, unrectified ZED images). 0 = pinhole path above.
        _Undistort   ("Undistort raw image (0/1)", Float) = 0.0
        _IntrL       ("Left intrinsics (fx, fy, cx, cy)",  Vector) = (1, 1, 0.5, 0.5)
        _IntrR       ("Right intrinsics (fx, fy, cx, cy)", Vector) = (1, 1, 0.5, 0.5)
        _RadialL     ("Left radial (k1, k2, k3)",  Vector) = (0, 0, 0, 0)
        _RadialR     ("Right radial (k1, k2, k3)", Vector) = (0, 0, 0, 0)
        _TangL       ("Left tangential (p1, p2)",  Vector) = (0, 0, 0, 0)
        _TangR       ("Right tangential (p1, p2)", Vector) = (0, 0, 0, 0)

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
                float  _Undistort;
                float4 _IntrL;
                float4 _IntrR;
                float4 _RadialL;
                float4 _RadialR;
                float4 _TangL;
                float4 _TangR;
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

                float2 uv;
                if (_Undistort > 0.5)
                {
                    // Sample the RAW (unrectified) image directly: map each viewing ray to the
                    // pixel that captured it via the camera's forward Brown-Conrady model. This
                    // preserves the full lens FOV (the barrel term pulls wide rays back onto the
                    // sensor) instead of cropping it away like a pinhole rectification would.
                    bool   left = unity_StereoEyeIndex == 0;
                    float4 intr = left ? _IntrL : _IntrR;          // fx, fy, cx, cy (pixels)
                    float3 rad  = (left ? _RadialL : _RadialR).xyz; // k1, k2, k3
                    float2 tang = (left ? _TangL : _TangR).xy;      // p1, p2
                    float4 tex  = left ? _LeftTex_TexelSize : _RightTex_TexelSize;
                    float  W = tex.z;
                    float  H = max(tex.w, 1.0);

                    float x  = dir.x / dir.z;
                    float y  = dir.y / dir.z;            // +y is up (Unity convention)
                    float r2 = x * x + y * y;
                    float radial = 1.0 + rad.x * r2 + rad.y * r2 * r2 + rad.z * r2 * r2 * r2;
                    float p1 = tang.x;
                    float p2 = tang.y;
                    // Tangential terms carry the y-up sign flip relative to OpenCV's y-down model.
                    float xd = x * radial + p2 * (r2 + 2.0 * x * x) - 2.0 * p1 * x * y;
                    float yd = y * radial - p1 * (r2 + 2.0 * y * y) + 2.0 * p2 * x * y;

                    // cy is measured from the image top (OpenCV); Unity's v runs bottom-up.
                    uv = float2((intr.x * xd + intr.z) / W,
                                ((H - intr.w) + intr.y * yd) / H);
                }
                else
                {
                    // Pinhole path (virtual camera): horizontal FOV is the source of truth;
                    // vertical FOV derives from the texture aspect (set _FovV > 0 to override).
                    float texAspect = _LeftTex_TexelSize.z / max(_LeftTex_TexelSize.w, 1.0);
                    float tanHalfH  = tan(radians(_FovH * 0.5));
                    float tanHalfV  = _FovV > 0.0 ? tan(radians(_FovV * 0.5)) : tanHalfH / texAspect;

                    // _PrincipalOffset shifts the optical centre (maps to real-camera cx/cy
                    // as (cx/width - 0.5, 0.5 - cy/height) — v runs bottom-up, cy from the
                    // top; also a by-eye vertical calibration).
                    uv = float2(
                        0.5 + 0.5 * (dir.x / dir.z) / tanHalfH,
                        0.5 + 0.5 * (dir.y / dir.z) / tanHalfV
                    ) + _PrincipalOffset.xy;
                }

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
