// Aussehen der Stadt: Fenster, Schaufenster, Glas, Nachtlicht, Nässe, Schnee und die Bewegung von Bäumen und Figuren.
// Je Ecke: Farbe (wurzelkodiert, Alpha = Oberflächenart·16) und UV in Metern.
// Oberflächenarten: 0 schlicht, 1 Fensterraster, 2 leuchtet, 3 Schaufenster, 4 Glasfassade, 5 Glas mit warmem Raum,
// 6 Pflanze, 7 Asphalt, 8 nimmt die Farbe der Figur an, 9 Gehwegplatten
#ifndef FLUTWERK_LOOK
#define FLUTWERK_LOOK
float _FwNight,_FwWet,_FwSnow,_FwWind,_FwTide;

// Farbe und Bewegung je Figur. Der Wald läuft über Entities (DOTS) und braucht beides nicht.
#if defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_DOTS_INSTANCING_ENABLED)
UNITY_INSTANCING_BUFFER_START(Flutwerk)
    UNITY_DEFINE_INSTANCED_PROP(float4,_FwTint) // rgb, w: 0 keine, 1 alles färben, 2 nur Art 8, 3 gehen, 4 fliegen
    UNITY_DEFINE_INSTANCED_PROP(float4,_FwMove) // Phase, Ausschlag
UNITY_INSTANCING_BUFFER_END(Flutwerk)
#define FW_TINT UNITY_ACCESS_INSTANCED_PROP(Flutwerk,_FwTint)
#define FW_MOVE UNITY_ACCESS_INSTANCED_PROP(Flutwerk,_FwMove)
#else
#define FW_TINT float4(0,0,0,0)
#define FW_MOVE float4(0,0,0,0)
#endif

AttributesMesh ApplyMeshModification(AttributesMesh input,float3 time)
{
    float4 tint=FW_TINT,move=FW_MOVE;
    float skin=round(input.color.a*255/16);
    float3 c=input.color.rgb*input.color.rgb,p=input.positionOS;
#ifdef DOTS_INSTANCING_ON
    float4x4 m=UNITY_DOTS_MATRIX_M;
#else
    float4x4 m=GetRawUnityObjectToWorld();
#endif
    float seed=tint.w>.5?0:frac(sin(dot(m._m03_m23,float2(12.9898,78.233)))*43758.5453);
    if(tint.w>.5&&(skin==8||(tint.w<1.5&&skin!=2)))c*=tint.rgb;
    if(skin==6){
        float h=max(p.y-.6,0);
        input.positionOS.xz+=float2(sin(time.x*1.35+seed*6.28+p.y*.35),cos(time.x*1.05+seed*9))*h*h*.0052*(.4+_FwWind);
        c*=float3(.8+seed*.4,.88+frac(seed*7)*.26,.76+frac(seed*13)*.34);
    }
    else if(tint.w>2.5&&tint.w<3.5){
        float swing=sin(move.x)*move.y*sign(p.x);
        if(p.y<.84)input.positionOS.z+=swing*(.84-p.y)*.62;
        else if(abs(p.x)>.2&&p.y<1.41)input.positionOS.z-=swing*(1.41-p.y)*.62;
        input.positionOS.y+=abs(cos(move.x))*.035*move.y;
    }
    else if(tint.w>3.5)input.positionOS.y+=(sin(move.x)*move.y+.12)*p.x*p.x*.8;
    input.color=float4(c,1);
    input.uv1=float2(seed,skin);
    return input;
}

float FwHash(float2 p){p=frac(p*float2(.1031,.1130));p+=dot(p,p.yx+33.33);return frac((p.x+p.y)*p.x*7.13);}
float FwNoise(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(FwHash(i),FwHash(i+float2(1,0)),f.x),lerp(FwHash(i+float2(0,1)),FwHash(i+1),f.x),f.y);
}
// Rechteck a…b in einer Zelle, mit weichem Rand in Pixelbreite w
float FwBox(float2 f,float2 a,float2 b,float2 w){
    float2 q=smoothstep(a-w,a+w,f)*smoothstep(b+w,b-w,f);return q.x*q.y;
}

void FlutwerkLook(FragInputs input,float2 uv,float2 extra,inout SurfaceData s,inout float3 glow)
{
    float skin=round(extra.y),seed=extra.x*97;
    float3 color=input.color.rgb,world=GetAbsolutePositionWS(input.positionRWS);
    float up=saturate(input.tangentToWorld[2].y),smoothness=.2,metal=0,glass=0,lit=0,pane=0;
    float3 lamp=float3(1,.70,.36);
    float2 cell=skin==1?float2(2.6,3.1):skin==3?float2(3.2,3.6):float2(1.7,3.5);
    float2 g=uv/cell,i=floor(g),f=frac(g),w=clamp(fwidth(g)*.75,.012,.5);
    // Weit weg geht das Raster in seinen Mittelwert über, damit nichts flimmert.
    float distant=smoothstep(.28,.8,max(fwidth(g).x,fwidth(g).y));
    if(skin==1){
        float a=lerp(FwBox(f,float2(.235,.295),float2(.765,.785),w),.26,distant);
        float frame=FwBox(f,float2(.195,.255),float2(.805,.825),w)*(1-distant);
        color*=lerp(1,1.13,frame);
        color*=1-.13*smoothstep(.93,.95,f.y)*(1-distant);
        color=lerp(color,color*float3(.24,.31,.37)+float3(.018,.030,.042),a);
        float cross=smoothstep(.022+w.x,.022,abs(f.x-.5))*a*(1-distant);
        color=lerp(color,.55,cross*.6);
        float h=FwHash(i+seed+17.3);
        glass=a*(1-cross);pane=FwHash(i+seed+41.7);
        lit=glass*lerp(step(.68,h)*(.22+.5*FwHash(i+seed+3.1)),.15,distant);
        lamp=pane>.72?float3(1,.86,.62):pane<.08?float3(.62,.80,1):lamp;
    }else if(skin==2){lamp=color;lit=1.5;}
    else if(skin==3){
        float a=lerp(FwBox(f,float2(.07,.11),float2(.93,.71),w),.52,distant);
        color=lerp(color,color*float3(.40,.55,.64)+float3(.015,.03,.04),a);
        glass=a;pane=FwHash(i+seed+5.5);lit=a*(.55+.5*pane)*(1.15-.55*f.y);
        lamp=pane>.6?float3(1,.88,.68):float3(1,.76,.45);
    }else if(skin==4){
        float a=lerp(FwBox(f,float2(.07,.135),float2(.93,1.2),w),.76,distant),h=FwHash(i+seed+17.3);
        color=lerp(saturate(color*1.25+.10),color*lerp(.5+.24*h,.62,distant),a);
        glass=a;pane=FwHash(i+seed+41.7);
        lit=a*lerp(step(.70,h)*(.12+.36*FwHash(i+seed+3.1)),.09,distant);
        if(pane>.5)lamp=float3(1,.88,.70);
    }else if(skin==5){glass=.6;lit=.5;color*=.75;}
    else if(skin==6)smoothness=.12;
    else if(skin==7){
        float n=FwNoise(world.xz*.21)*.6+FwNoise(world.xz*1.3)*.25+FwHash(floor(world.xz*14))*.15*(1-saturate(fwidth(world.x)*9));
        color*=.80+.42*n;smoothness=.24;
    }else if(skin==9){
        float2 q=world.xz/float2(.92,.92);float2 e=abs(frac(q)-.5),v=fwidth(q);
        float fade=1-saturate(max(v.x,v.y)*2.2);
        color*=lerp(1,.88+.22*FwHash(floor(q)),fade)*(1-.28*smoothstep(.46,.49,max(e.x,e.y))*fade);
    }
    if(skin==1||skin==3||skin==4){
        color*=lerp(.72,1,smoothstep(0,4.5,uv.y));                      // Schmutz und Schatten am Sockel
        color*=lerp(1,.93+.12*FwNoise(uv*float2(.35,.12)+seed),1-glass); // leichte Verwitterung
    }
    // Glas spiegelt Himmel und Nachbarn: kräftiger als blanker Kunststoff, dafür als dunkles Metall gerechnet.
    if(glass>.01){
        smoothness=lerp(smoothness,.94,glass);metal=glass*.42;
        color=lerp(color,color*.8+float3(.145,.165,.18),glass*.75);
        float3 wobble=float3(frac(pane*7.3),frac(pane*3.1),frac(pane*11.7))-.5;
        s.normalWS=normalize(s.normalWS+wobble*.035*glass*(1-distant));
    }
    // Nässe: dunkler und spiegelnd, auf Straßen und Dächern stehen Pfützen.
    float flatness=smoothstep(.6,.95,up);
    float wet=saturate(max(_FwWet,(1-smoothstep(_FwTide+.05,_FwTide+.5,world.y))*.8)*(skin==6?.35:1));
    if(wet>.001){
        float puddle=smoothstep(.50,.62,FwNoise(world.xz*.16)*.65+FwNoise(world.xz*.71)*.35)*flatness;
        color*=lerp(1,skin==7||skin==9?.58:.78,wet*(1-glass));
        smoothness=lerp(smoothness,max(smoothness,lerp(.55,.95,puddle)*lerp(.75,1,flatness)),wet);
        s.normalWS=normalize(lerp(s.normalWS,float3(0,1,0),puddle*wet*.8));
    }
    float snow=_FwSnow*smoothstep(.35,.8,up+FwNoise(world.xz*.9)*.24-.12)*(skin==7?.42:skin==2?0:1);
    color=lerp(color,float3(.80,.84,.90),snow);smoothness=lerp(smoothness,.28,snow);metal*=1-snow;
    s.baseColor=saturate(color);
    s.perceptualSmoothness=smoothness;
    s.metallic=metal;
    float evening=smoothstep(.22,.8,_FwNight+(FwHash(float2(seed,7.7))-.5)*.22);
    // Streulicht im Schatten der Häuser, von kühlem Himmel und hellem Gehweg.
    // Auf Glas bleibt ein heller Horizont über den dunkleren Reflexen der Straße.
    float3 skyTint=lerp(float3(.45,.63,.94),float3(.70,.86,1),1-_FwNight);
    float3 bounce=color*skyTint*lerp(.24,.065,_FwNight)*lerp(1,.34,up);
    float3 v=GetWorldSpaceNormalizeViewDir(input.positionRWS);
    float3 reflected=reflect(-v,s.normalWS);
    float horizon=saturate(reflected.y*2.7+.61);
    float3 sheen=lerp(float3(.036,.073,.092),float3(.24,.46,.66),horizon);
    sheen*=glass*lerp(.45,.028,_FwNight)*(.78+.18*pane+.13*FwNoise(reflected.xz*15));
    glow=lamp*lit*evening*(1-snow)*.85+bounce+sheen;
}
#endif
