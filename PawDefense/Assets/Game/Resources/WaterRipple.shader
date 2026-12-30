Shader "PawDefense/WaterRipple"
{
    Properties
    {
        _RippleTint("Ripple tint", Color) = (0.86, 0.98, 1, 1)
        _Speed("Speed", Float) = 1
        _Strength("Strength", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Ripple"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RippleTint;
                float _Speed;
                float _Strength;
            CBUFFER_END

            struct InData { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 uv2:TEXCOORD1; };
            struct Vary { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 uv2:TEXCOORD1; };

            Vary vert(InData v)
            {
                Vary o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                o.uv2 = v.uv2;
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            half4 frag(Vary i) : SV_Target
            {
                float2 p = i.uv;
                float shore = i.uv2.x;
                float t = _Time.y * _Speed;

                // 1. Foam bands lapping along coasts and river banks.
                float coast = saturate(1.0 - abs(shore + 0.42) / 0.95) * step(shore, 0.26);
                float lap = sin(shore * 30.0 - t * 1.7 + sin(p.x * 0.9 + p.y * 1.15) * 1.8);
                float foam = smoothstep(0.35, 0.92, lap * 0.5 + 0.5) * pow(coast, 1.6) * 0.55;

                // 2. Thin second foam line that follows the shore more slowly.
                float lap2 = sin(shore * 58.0 - t * 2.6 + sin(p.y * 1.4 - t * 0.3) * 1.2);
                foam += smoothstep(0.72, 0.98, lap2 * 0.5 + 0.5) * saturate(1.0 - abs(shore + 0.15) / 0.45) * step(shore, 0.2) * 0.3;

                // 3. Flowing dashes in rivers and narrow channels (shallow water near land).
                float shallow = saturate(1.0 - abs(shore + 0.9) / 0.9) * step(shore, 0.12);
                float meander = p.x + 0.5 * sin(p.y * 0.85 + t * 0.12);
                float stream = sin((p.y * 0.95 - t * 0.42) * 5.0 + sin(meander * 2.4) * 2.2);
                float lane = smoothstep(-0.15, 0.35, sin(meander * 3.6 + p.y * 0.25));
                float flow = smoothstep(0.62, 0.96, stream * 0.5 + 0.5) * shallow * lane * 0.42;

                // 4. Long soft swell glints on open water.
                float swell = sin(p.y * 1.05 + sin(p.x * 0.58 + t * 0.18) * 1.6 + t * 0.55);
                float wave = smoothstep(0.9, 1.0, swell * 0.5 + 0.5) * saturate(-(shore + 0.9) * 0.5) * 0.24;

                // 5. Twinkling diamond sparks scattered on the sea.
                float2 g = floor(p * 0.92);
                float2 f = frac(p * 0.92) - 0.5;
                float h = Hash(g + 3.7);
                float2 c = (float2(Hash(g + 11.3), Hash(g + 23.1)) - 0.5) * 0.6;
                float tw = pow(saturate(sin(t * (0.7 + h * 1.6) + h * 41.0)), 10.0);
                float spark = tw * smoothstep(0.085, 0.012, length(f - c)) * step(0.5, h) * saturate(-(shore + 0.15) * 0.7);

                float alpha = saturate(foam + flow + wave + spark * 0.95) * _Strength;
                half3 rgb = _RippleTint.rgb * (1.0 + 0.45 * spark);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
