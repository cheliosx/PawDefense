Shader "PawDefense/Spark"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:SV_POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; };
            V vert(float4 pos:POSITION, half4 tint:COLOR, float2 uv:TEXCOORD0)
            {
                V o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.tint = tint;
                o.uv = uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half4 color = i.tint;
                // Contact quads use U = 2..3; LineRenderer uses 0..1.
                if (i.uv.x > 1.5)
                {
                    float2 offset = i.uv * 2 - float2(5,1);
                    color.a *= 1 - smoothstep(.02, 1, dot(offset,offset));
                }
                else
                {
                    half edge = abs(i.uv.y * 2 - 1);
                    color.rgb = lerp(color.rgb, 1, .65h * (1 - smoothstep(0,.48h,edge)));
                    color.a *= 1 - smoothstep(.55h,1,edge);
                }
                return color;
            }
            ENDHLSL
        }
    }
}
