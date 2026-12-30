Shader "PawDefense/ForestToon"
{
    Properties
    {
        _Tint("Tint",Color) = (1,1,1,1)
        _Pose("Weapon / head / tail / draw",Vector) = (0,0,0,0)
        [HideInInspector] _Reach("Range center and radius",Vector) = (0,0,0,0)
        [HideInInspector] _Lane("Lane start, scale and half-width",Vector) = (0,1,0,0)
        [Toggle(_MEADOW)] _Terrain("Forest ground", Float) = 0
        _Canopy("Sunlight / occlusion / soil",2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float4 _Pose;
            float4 _Reach, _Lane;
            half _Terrain;
        CBUFFER_END
        TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
        struct InData { float4 pos:POSITION; float3 normal:NORMAL; half4 color:COLOR; };
        float2 Turn(float2 p, float a)
        {
            float s,c; sincos(a,s,c);
            return float2(c*p.x-s*p.y,s*p.x+c*p.y);
        }
        // Blender's alpha tags rigid islands. The shadow pass uses the same pose.
        void Pose(inout float3 p, inout float3 n, half tag)
        {
            if(tag < .375)
            {
                p.yz = Turn(p.yz-float2(.44,-.05),_Pose.x)+float2(.44,-.05);
                n.yz = Turn(n.yz,_Pose.x);
                p.z += .14 * _Pose.w * smoothstep(-.3,.2,p.x);
            }
            else if(tag < .625)
            {
                p.yz = Turn(p.yz-float2(.55,0),_Pose.y)+float2(.55,0);
                n.yz = Turn(n.yz,_Pose.y);
            }
            else if(tag < .875)
            {
                p.xz = Turn(p.xz-float2(0,.2),_Pose.z)+float2(0,.2);
                n.xz = Turn(n.xz,_Pose.z);
            }
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _MEADOW
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct Vary { float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half3 albedo:COLOR; };
            Vary vert(InData v)
            {
                Vary o;
                Pose(v.pos.xyz,v.normal,v.color.a);
                o.world = TransformObjectToWorld(v.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.albedo = SRGBToLinear(v.color.rgb) * _Tint.rgb;
                return o;
            }
            half4 frag(Vary i):SV_Target
            {
                half3 n = normalize(i.normal);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half shadow = sun.shadowAttenuation;
                half3 base = i.albedo;
                half occlusion = 1;
                #if defined(_MEADOW)
                    float2 uv = (i.world.xz + float2(12,8)) / float2(24,32);
                    half3 mask = SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,uv).rgb;
                    half low = 1 - smoothstep(.04,.38,i.world.y);
                    half dirt = low * smoothstep(.65,.95,n.y);
                    shadow = min(shadow,lerp(1,mask.r,low));
                    occlusion = lerp(1, .46 + .54 * mask.g,low);
                    half noise = mask.b - .5;
                    half grain = SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,frac(uv * 5.7)).b - .5;
                    base *= 1 + (.44*noise + .16*grain) * dirt;
                    base *= lerp(half3(1,1,1),half3(.96,.855,.75),dirt);
                #endif
                half diffuse = saturate(dot(n,sun.direction) * .83h + .17h);
                half3 hemi = lerp(half3(.15,.11,.16),half3(.32,.37,.51),saturate(n.y*.6+.45));
                half3 rgb = base * (hemi * occlusion + half3(1.05,.88,.65)*diffuse*shadow);
                half rim = 1 - saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world)));
                rgb += rim*rim*rim * (.04h + .18h * shadow * diffuse) * half3(1,.82,.52);
                #if defined(_MEADOW)
                    if (_Reach.y > 0 && i.world.y < .06 && abs(i.world.x) <= _Lane.z && i.world.z >= _Lane.x)
                    {
                        float2 delta = float2(i.world.x - _Reach.x, (i.world.z - _Lane.x) / _Lane.y);
                        float edge = _Reach.y - length(delta);
                        half fill = smoothstep(-.025, .025, edge);
                        half ring = 1 - smoothstep(.045, .085, abs(edge));
                        rgb = lerp(rgb, half3(.02,.81,.62), fill * .32h);
                        rgb = lerp(rgb, half3(.01,.52,.42), .65h * (1 - smoothstep(.10,.20,abs(edge))));
                        rgb = lerp(rgb, half3(.73,1,.93), ring);
                    }
                #endif
                float mist = smoothstep(12,74,i.world.z);
                return half4(lerp(rgb,half3(.56,.79,.88),.83*mist),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "PetPreview"
            Tags { "LightMode"="PetPreview" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vertPreview
            #pragma fragment fragPreview
            float4x4 _PreviewVP;
            struct Portrait { float4 pos:SV_POSITION; half3 rgb:COLOR; };
            Portrait vertPreview(InData v)
            {
                Portrait o;
                Pose(v.pos.xyz,v.normal,v.color.a);
                o.pos = mul(_PreviewVP, float4(TransformObjectToWorld(v.pos.xyz),1));
                half3 n = TransformObjectToWorldNormal(v.normal);
                half light = saturate(dot(n,half3(-.48,.71,-.51)));
                o.rgb = SRGBToLinear(v.color.rgb) * (.54h + .78h * light);
                o.rgb += half3(.34,.83,1) * pow(1 - saturate(-n.z), 3) * .55;
                return o;
            }
            half4 fragPreview(Portrait i):SV_Target { return half4(i.rgb,1); }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            float3 _LightDirection;
            float4 vertShadow(InData v):SV_POSITION
            {
                Pose(v.pos.xyz,v.normal,v.color.a);
                float3 world = TransformObjectToWorld(v.pos.xyz);
                float3 n = TransformObjectToWorldNormal(v.normal);
                return TransformWorldToHClip(ApplyShadowBias(world,n,_LightDirection));
            }
            half4 fragShadow():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
