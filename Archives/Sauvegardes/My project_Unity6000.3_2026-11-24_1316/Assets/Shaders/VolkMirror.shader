// Miroir (consignes section 8) : affiche l'image de la caméra de reflet (MirrorSurface),
// lue en coordonnées écran et retournée horizontalement. Bords salis, teinte terne (maison délabrée).
Shader "Volk/Miroir"
{
    Properties
    {
        _ReflectionTex ("Reflet", 2D) = "black" {}
        _Tint ("Teinte", Color) = (0.72, 0.76, 0.8, 1)
        _Dirt ("Saleté des bords", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Miroir"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ReflectionTex_ST;
                float4 _Tint;
                float _Dirt;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.screenPos.xy / i.screenPos.w;
                s.x = 1.0 - s.x; // la caméra de reflet voit le monde inversé gauche-droite
                half3 c = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, s).rgb * _Tint.rgb;
                float2 d = i.uv - 0.5;
                float edge = saturate(dot(d, d) * 4.0);
                c *= lerp(1.0, 1.0 - _Dirt, edge);
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
