// Silhouette outline used to highlight the grabbable object under the crosshair.
//
// Inverted-hull technique: the mesh is drawn a second time with front faces
// culled, and every vertex is pushed outward in SCREEN space (away from the
// object's centre) by a fixed number of pixels. The object's own front faces
// hide the middle, so only a constant-width rim around the silhouette shows,
// whatever the object's size or distance. Pushing along the centre->vertex
// direction from the mesh's bounds centre (instead of the normal) keeps hard-edged meshes like cubes
// watertight at the corners.
//
// Drawn in the transparent queue after all opaques, with depth testing, so the
// outline is hidden by walls in front of it.
Shader "Edgevision/Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (1, 1, 1, 1)
        _OutlineWidth ("Outline Width (pixels)", Float) = 4
        _CenterOS ("Object-space centre", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
                float4 _CenterOS;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert (Attributes input)
            {
                Varyings output;
                float4 clip = TransformObjectToHClip(input.positionOS.xyz);
                float4 centreClip = TransformObjectToHClip(_CenterOS.xyz);

                // Direction from the object's centre to this vertex on screen.
                float2 dir = clip.xy / clip.w - centreClip.xy / max(centreClip.w, 1e-4);
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);

                // Offset by a constant pixel width (NDC spans 2 units per screen).
                float2 pixelToNdc = 2.0 / _ScreenParams.xy;
                clip.xy += dir * _OutlineWidth * pixelToNdc * clip.w;

                output.positionCS = clip;
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
