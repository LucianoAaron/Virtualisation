// Panorama 360° (équirectangulaire) projeté depuis le point de prise de vue sur un dôme à fond plat :
// le sol de la photo tombe sur le sol de la scène, à la bonne distance, ce qui garde le relief en VR.
// Sans éclairage ni ombres : un seul échantillon de texture par pixel (léger pour le Quest).
Shader "Virtual Chimie/Panorama au sol"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama (équirectangulaire)", 2D) = "grey" {}
        _Centre ("Point de prise de vue (monde)", Vector) = (0, 1.7, 0, 0)
        _Rotation ("Rotation (degrés)", Float) = 0
        _Exposition ("Exposition", Float) = 1
    }
    SubShader
    {
        // Après le reste des opaques : les murs remplissent d'abord la profondeur, le dôme ne colorie que ce qui se voit par les fenêtres
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+400" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Panorama"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Centre;
                float _Rotation;
                float _Exposition;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 monde = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(monde);
                o.direction = monde - _Centre.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.direction);
                float s, c;
                sincos(radians(_Rotation), s, c);
                d.xz = float2(c * d.x - s * d.z, s * d.x + c * d.z);
                // Même convention que le Skybox/Panoramic d'Unity
                float2 uv = float2(0.5 - atan2(d.z, d.x) * (0.5 / PI), 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI);
                // Raccord de la photo : les dérivées viennent de la longitude décalée d'un demi-tour quand elle est continue
                float2 uv2 = float2(frac(uv.x + 0.5), uv.y);
                float2 dx = ddx(uv), dy = ddy(uv), dx2 = ddx(uv2), dy2 = ddy(uv2);
                if (abs(dx2.x) + abs(dy2.x) < abs(dx.x) + abs(dy.x)) { dx = dx2; dy = dy2; }
                half3 couleur = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, dx, dy).rgb;
                return half4(couleur * _Exposition, 1.0);
            }
            ENDHLSL
        }
    }
}
