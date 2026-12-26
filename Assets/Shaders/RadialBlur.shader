// The view during a capture: the picture smears away from the centre and the edges turn red.
// JumpscareController sets _CaptureBlur. At 0 the pass is switched off.
Shader "Hidden/MidnightBooth/RadialBlur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            Name "RadialBlur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _CaptureBlur;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord, away = uv - 0.5;
                float edge = saturate(dot(away, away) * 3.2);
                float2 stride = away * _CaptureBlur * (0.15 + edge) * 0.035;
                // Every pixel starts at another place between two samples, so the smear has no steps.
                float start = InterleavedGradientNoise(input.positionCS.xy, 0);
                half3 sum = 0;
                for (int i = 0; i < 12; i++) sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - stride * (i + start) * 0.8).rgb;
                sum /= 12;
                sum = lerp(sum, sum * half3(1.25, 0.35, 0.3), saturate(edge * _CaptureBlur));
                return half4(sum, 1);
            }
            ENDHLSL
        }
    }
}
