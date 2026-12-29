// Durchsichtige Kleinigkeiten: 0 Kielwasser, 1 Lichtkegel auf dem Boden, 2 Regen und Schnee, 3 Wasserdampf und Rauch,
// 4 Fläche mit Rand (Bauland, Abriss), 5 Linie (Werkzeuge), 6 Leitung oder Fahrbahn in den Infoansichten
Shader "Flutwerk/Effects"
{
    Properties{_Mode("Art",Float)=0}
    SubShader
    {
        Tags{"RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+20" "RenderType"="Transparent"}
        Pass
        {
            Name "ForwardOnly"
            Tags{"LightMode"="ForwardOnly"}
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Off
            Offset -2,-40
            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 vulkan metal
            #pragma multi_compile_instancing
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Mode;
            CBUFFER_END
            float _FwNight,_FwLight,_FwFall,_FwSnow,_FwWind;
            UNITY_INSTANCING_BUFFER_START(Effects)
                UNITY_DEFINE_INSTANCED_PROP(float4,_FwTint)
            UNITY_INSTANCING_BUFFER_END(Effects)
            struct A{float3 p:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V{float4 cs:SV_POSITION;float2 uv:TEXCOORD0;float4 tint:TEXCOORD1;float3 ws:TEXCOORD2;float2 size:TEXCOORD3;};
            float H(float2 p){p=frac(p*float2(.1031,.1130));p+=dot(p,p.yx+33.33);return frac((p.x+p.y)*p.x*7.13);}
            float N(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(H(i),H(i+float2(1,0)),f.x),lerp(H(i+float2(0,1)),H(i+1),f.x),f.y);}
            V Vert(A a)
            {
                V o;UNITY_SETUP_INSTANCE_ID(a);
                o.uv=a.uv;o.tint=UNITY_ACCESS_INSTANCED_PROP(Effects,_FwTint);
                float4x4 m=GetObjectToWorldMatrix();
                o.size=float2(length(m._m00_m10_m20),length(m._m02_m12_m22));
                float3 rws;
                if(_Mode>1.5&&_Mode<2.5)
                {
                    // p ist ein Zufallspunkt im Einheitswürfel; der Würfel wandert mit der Kamera, die Tropfen bleiben in der Welt.
                    const float3 box=float3(46,30,46);
                    float snow=step(.5,_FwSnow),fall=lerp(24+frac(a.p.x*91)*7,1.9+frac(a.p.x*91),snow),t=_TimeParameters.x;
                    float3 dir=normalize(float3(_FwWind*lerp(5,1.6,snow),-fall,_FwWind*lerp(2,.7,snow)));
                    float3 q=a.p*box+dir*fall*t+snow*float3(sin(t*1.3+a.p.y*40),0,cos(t+a.p.z*40))*.4;
                    float3 rel=q-_WorldSpaceCameraPos;rel=(frac(rel/box)-.5)*box;
                    float3 side=normalize(cross(dir,normalize(rel)+.0001));
                    float len=lerp(.62,.035,snow),width=lerp(.007+length(rel)*.0007,.026,snow);
                    rws=rel+dir*(a.uv.y-.5)*2*len+side*(a.uv.x-.5)*2*width;
                    o.tint=float4(1,1,1,_FwFall*step(frac(a.p.z*57),_FwFall)*smoothstep(1.2,4,length(rel)));
                }
                else rws=TransformObjectToWorld(a.p);
                o.ws=rws;o.cs=TransformWorldToHClip(rws);
                return o;
            }
            float4 Frag(V i):SV_Target0
            {
                float day=lerp(.045,1,_FwLight);
                if(_Mode>3.5)
                {
                    // Werkzeuge und Infoansichten: Die Farbe steht fest, egal wie hell es in der Stadt ist.
                    float a=i.tint.a;
                    if(_Mode<4.5)
                    {
                        const float corner=1.7;
                        float2 q=abs(i.uv-.5)*i.size-i.size*.5+corner;
                        float inside=corner-length(max(q,0))-min(max(q.x,q.y),0),w=max(fwidth(inside),.001);
                        float rim=1-smoothstep(.55,.55+w,inside);
                        a=min(1,a*(1+rim*1.35))*saturate(inside/w);
                    }
                    else
                    {
                        float e=abs((_Mode<5.5?i.uv.y:i.uv.x)*2-1);
                        a*=saturate((1-e)/max(fwidth(e),.001));
                    }
                    return float4(i.tint.rgb*a,a);
                }
                if(_Mode>2.5)
                {
                    float2 p=i.uv*2-1;
                    float2 flow=float2(_TimeParameters.x*.044,-_TimeParameters.x*.12);
                    float noise=N(2.7*p+flow)*.70+N(6.7*p+flow*2)*.30;
                    float a=i.tint.a*(1-smoothstep(.04,1,length(p)+(.5-noise)*.53))*(.62+noise*.56);
                    return float4(i.tint.rgb*day*a,a);
                }
                if(_Mode>1.5)
                {
                    float2 d=abs(i.uv-.5)*2;
                    float a=i.tint.a*(_FwSnow>.5?smoothstep(1,.3,length(d))*.85:(1-d.x)*(1-d.y)*.20);
                    return float4(lerp(float3(.62,.70,.76),float3(.92,.95,1),_FwSnow)*day*a,a);
                }
                if(_Mode>.5)
                {
                    float r=length(i.uv*2-1),a=pow(saturate(1-r),2.1);
                    return float4(i.tint.rgb*a*i.tint.a*smoothstep(.25,.8,_FwNight),0);
                }
                float x=abs(i.uv.x*2-1),y=i.uv.y,v=.14+.76*y;
                float2 w=(i.ws+_WorldSpaceCameraPos).xz;
                float a=smoothstep(.1+y*.08,0,abs(x-v))*pow(saturate(1-y),1.4)*.75+smoothstep(.2+y*.12,0,x)*pow(saturate(1-y),2.2)*.8;
                a*=smoothstep(0,.12,y)*(.35+.9*N(w*1.7+_TimeParameters.x*.4));
                a=saturate(a*i.tint.a)*.85;
                return float4(float3(.86,.94,.95)*day*a,a);
            }
            ENDHLSL
        }
    }
}
