// MF_SHADOW analog for the stop-motion 3D path: the spectre shares the
// demon's meshes, so the ghost look must come from the material — the mesh
// equivalent of the billboard's Doom/Spectre (shimmer + ~0.5 alpha).
//
// A translucent MESH needs one extra trick a quad does not: with plain alpha
// blending every interior triangle blends its own layer and the body turns
// into overlapping shells. The depth prepass (ColorMask 0) primes the depth
// buffer with the nearest surface, and the color pass draws with ZTest Equal,
// so exactly one layer of the mesh blends over the scene.
Shader "Doom/ExperimentalSpectre"
{
    Properties
    {
        [MainTexture] _MainTex ("Albedo", 2D) = "white" {}
        _Exposure ("Exposure", Range(0.25, 8)) = 1
        _AlphaScale ("Alpha", Range(0, 1)) = 0.5
        // Metres of sideways ripple. The billboard ripples its UVs; a mesh
        // atlas is thousands of islands over dark padding, so any UV shift
        // tears black cracks along their borders. The body ripples instead.
        _DistortStrength ("Distort", Float) = 0.018
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Cull Back

        // Depth prepass: nearest-surface depth only, no color.
        Pass
        {
            Name "SpectreDepthPrime"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Exposure;
                half _AlphaScale;
                half _DistortStrength;
            CBUFFER_END

            // Sideways in view, in waves running up the body, at the
            // billboard's cadence. Both passes must displace identically:
            // the color pass draws with ZTest Equal.
            float3 Ripple(float3 positionWS)
            {
                float t = _Time.y;
                float wave = sin(t * 2.1 + positionWS.y * 9.0)
                           + 0.5 * sin(t * 5.3 - positionWS.y * 17.0);
                return positionWS + UNITY_MATRIX_V[0].xyz * (wave * _DistortStrength);
            }

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(
                    Ripple(TransformObjectToWorld(input.positionOS.xyz)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // Color pass: blends the single primed layer over the scene.
        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            ZTest Equal
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Exposure;
                half _AlphaScale;
                half _DistortStrength;
            CBUFFER_END

            // SectorFogSystem globals (same contract as the pickup shader).
            float4 _DoomFogColor;
            float4 _DoomFogParams; // x=density y=start z=end w=enabled

            // Sideways in view, in waves running up the body, at the
            // billboard's cadence. Both passes must displace identically:
            // the color pass draws with ZTest Equal.
            float3 Ripple(float3 positionWS)
            {
                float t = _Time.y;
                float wave = sin(t * 2.1 + positionWS.y * 9.0)
                           + 0.5 * sin(t * 5.3 - positionWS.y * 17.0);
                return positionWS + UNITY_MATRIX_V[0].xyz * (wave * _DistortStrength);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            half3 ApplyDoomFog(half3 color, float3 positionWS)
            {
                if (_DoomFogParams.w < 0.5) return color;
                float dist = distance(GetCameraPositionWS(), positionWS);
                float start = _DoomFogParams.y;
                float end = max(_DoomFogParams.z, start + 0.01);
                float t = saturate((dist - start) / (end - start));
                t = 1.0 - exp(-_DoomFogParams.x * t * t * 8.0);
                return lerp(color, _DoomFogColor.rgb, t);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = Ripple(TransformObjectToWorld(input.positionOS.xyz));
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex, input.uv).rgb;
                half3 color = ApplyDoomFog(albedo * _Exposure, input.positionWS);
                return half4(color, saturate(_AlphaScale));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
