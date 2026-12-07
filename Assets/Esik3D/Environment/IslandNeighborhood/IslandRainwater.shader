Shader "Esik/Island Rainwater"
{
    Properties
    {
        _Deep ("Deep water", Color) = (.22,.46,.51,1)
        _Shallow ("Sky reflection", Color) = (.39,.63,.64,1)
        _Foam ("Rain glints", Color) = (.73,.84,.78,1)
        _Flow ("Flow in world XZ", Vector) = (1,0,.34,0)
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Painted rainwater"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shallow, _Foam;
                float4 _Flow;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; half fog : TEXCOORD1; };
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(position.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }
            float Hash(float2 p)
            {
                float3 q=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 dir=normalize(_Flow.xy+float2(.00001,0));
                float2 p=float2(dot(i.world.xz,dir),dot(i.world.xz,float2(-dir.y,dir.x)));
                float t=_Time.y*_Flow.z;
                float current=sin(p.y*7.8 + .82*sin(p.x*2.1-t*1.3) + .34*sin(p.x*4.8-t));
                float reflection=.48+.24*sin(p.y*2.5+.62*sin(p.x*1.17-t*.48))+.12*current;
                half3 colour=lerp(_Deep.rgb,_Shallow.rgb,saturate(reflection));
                float filament=smoothstep(.94,.995,current)*smoothstep(.31,.86,sin(p.x*5.3+p.y*2.2-t*1.9));
                // Broken, widening rings read as rain, even when the camera is stationary.
                float2 cell=i.world.xz*2.12;
                float salt=Hash(floor(cell));
                float2 centre=.32+.36*float2(salt,Hash(floor(cell)+8.2));
                float phase=frac(_Time.y*.68+salt*15.);
                float dist=length(frac(cell)-centre);
                float aa=max(.007,fwidth(dist));
                float ring=(1-smoothstep(.012,.012+aa,abs(dist-lerp(.035,.206,phase))))*
                           smoothstep(.02,.15,phase)*(1-smoothstep(.54,.95,phase))*step(.45,salt);
                colour=lerp(colour,_Foam.rgb,saturate(filament*.18+ring*.26));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                return half4(MixFog(colour*lerp(.83,1.,sun.shadowAttenuation),i.fog),1);
            }
            ENDHLSL
        }
        // Opaque floodwater hides submerged contours in the world's depth and normal buffers.
        UsePass "Universal Render Pipeline/Unlit/DepthOnly"
        UsePass "Universal Render Pipeline/Unlit/DepthNormalsOnly"
    }
}
