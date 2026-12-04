// Miroir (consignes section 8) : affiche l'image de la caméra de reflet (MirrorSurface),
// lue en coordonnées écran et retournée horizontalement. Bords salis, teinte terne (maison délabrée).
Shader "Volk/Miroir"
{
    Properties
    {
        _ReflectionTex ("Reflet", 2D) = "black" {}
        _Tint ("Teinte", Color) = (0.72, 0.76, 0.8, 1)
        _Dirt ("Saleté des bords", Range(0, 1)) = 0.35
        _Poussiere ("Poussière éclairée par les lampes", Range(0, 0.5)) = 0.05
        [Toggle] _Ovale ("Glace ovale (coupe hors de l'ellipse)", Float) = 0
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ReflectionTex_ST;
                float4 _Tint;
                float _Dirt;
                float _Ovale;
                float _Poussiere;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; float2 uv : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.uv = i.uv;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 s = i.screenPos.xy / i.screenPos.w;
                s.x = 1.0 - s.x; // la caméra de reflet voit le monde inversé gauche-droite
                half3 c = SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, s).rgb * _Tint.rgb;
                float2 d = i.uv - 0.5;
                if (_Ovale > 0.5) clip(0.25 - dot(d, d)); // miroir ovale : rien hors de l'ellipse inscrite
                float edge = saturate(dot(d, d) * 4.0);
                c *= lerp(1.0, 1.0 - _Dirt, edge);
                // La nuit le reflet d'une pièce noire est noir : la poussière sur la glace, éclairée par la lampe
                // torche et les lampes, fait lire une vitre au lieu d'un trou.
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = s;
                inputData.normalizedScreenSpaceUV.x = 1.0 - s.x;
                half3 lum = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    lum += l.color * l.distanceAttenuation;
                LIGHT_LOOP_END
                #endif
                half3 pous = lum * _Poussiere * lerp(0.5, 1.5, edge);
                c += pous / (1.0 + pous) * 0.35; // plafonné : collée à la lampe, la glace reste grise, jamais blanche
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
