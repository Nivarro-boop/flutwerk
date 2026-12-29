// Aussehen der Stadt: Fenster, Schaufenster, Glas, Nachtlicht, Nässe, Schnee und die Bewegung von Bäumen und Figuren.
// Je Ecke: Farbe (wurzelkodiert, Alpha = Oberflächenart·16) und UV in Metern.
// Oberflächenarten: 0 schlicht, 1 Fensterraster, 2 leuchtet, 3 Schaufenster, 4 Glasfassade, 5 Glas mit warmem Raum,
// 6 Pflanze, 7 Asphalt, 8 nimmt die Farbe der Figur an, 9 Gehwegplatten
// 10 Ziegel, 11 Mauerwerk, 12 Fahrzeugscheibe, 13 Flachdach, 14 Einzelfenster, 15 Rasen
// 16 Gelände (weiße Eckfarbe), nur zur Laufzeit: 17 Gebäude in einer Infoansicht
#ifndef FLUTWERK_LOOK
#define FLUTWERK_LOOK
float _FwNight,_FwWet,_FwSnow,_FwWind,_FwTide,_FwSeason;

// Farbe und Bewegung je Figur. Der Wald läuft über Entities (DOTS) und braucht beides nicht.
#if defined(UNITY_INSTANCING_ENABLED) && !defined(UNITY_DOTS_INSTANCING_ENABLED)
UNITY_INSTANCING_BUFFER_START(Flutwerk)
    UNITY_DEFINE_INSTANCED_PROP(float4,_FwTint) // rgb, w: 0 keine, 1 alles färben, 2 nur Art 8, 3 gehen, 4 fliegen, 5 Infoansicht, 6 Bauvorschau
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
    if(tint.w>4.5){
        // Infoansicht: einfarbiger Baukörper, Bauvorschau: das echte Gebäude mit farbigem Schleier
        float light=sqrt(dot(c,float3(.30,.59,.11)));
        if(tint.w<5.5){c=tint.rgb*(.58+.62*light);skin=17;}
        else c=lerp(c,tint.rgb*(.35+.9*light),.62);
    }
    else if(tint.w>.5&&(skin==8||(tint.w<1.5&&skin!=2)))c*=tint.rgb;
    if(skin==6){
        float h=min(max(p.y-.18,0),6.5)*(1-smoothstep(7,10,p.y));
        input.positionOS.xz+=float2(sin(time.x*1.35+seed*6.28+p.y*.35),cos(time.x*1.05+seed*9))*h*h*.0052*(.4+_FwWind);
        c*=float3(.8+seed*.4,.88+frac(seed*7)*.26,.76+frac(seed*13)*.34);
        // Keep ground grass and a fraction of the conifers green.
        float deciduous=smoothstep(.55,1.35,p.y)*step(.18,seed);
        float fall=smoothstep(1.82,2.38,_FwSeason+seed*.18);
        float winter=smoothstep(2.72,3.04,_FwSeason);
        float3 foliage=lerp(float3(.41,.056,.014),float3(.78,.45,.048),frac(seed*23.65));
        float energy=saturate(dot(c,float3(.48,2.4,.16))+.13);
        c=lerp(c,foliage*energy,deciduous*fall);
        c=lerp(c,float3(.19,.178,.128)*energy,deciduous*winter*.94);
        c*=lerp(float3(1.17,1.27,.91),1,smoothstep(0,.82,_FwSeason));
    }
    else if(tint.w>2.5&&tint.w<3.5){
        float swing=sin(move.x)*move.y*sign(p.x);
        if(p.y<.84)input.positionOS.z+=swing*(.84-p.y)*.62;
        else if(abs(p.x)>.2&&p.y<1.41)input.positionOS.z-=swing*(1.41-p.y)*.62;
        input.positionOS.y+=abs(cos(move.x))*.035*move.y;
        input.positionOS.x+=sin(move.x)*.029*move.y*smoothstep(.5,1.5,p.y);
    }
    else if(tint.w>3.5&&tint.w<4.5)input.positionOS.y+=(sin(move.x)*move.y+.12)*p.x*p.x*.8;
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
    float up=saturate(input.tangentToWorld[2].y),smoothness=.2,metal=0,glass=0,lit=0,pane=0,meadow=0;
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
    else if(skin==6){
        float leaf=FwNoise(world.xz*3.1+world.y*1.6);
        color*=lerp(.86,1.31,leaf);smoothness=.12;
        // Simulate light transmitted through the canopy on the dark leaf backs.
        s.normalWS=normalize(float3(s.normalWS.x,.7+abs(s.normalWS.y)*.65,s.normalWS.z));
    }
    else if(skin==8){smoothness=.57;metal=.22;}
    else if(skin==10){
        float2 tileUV=float2(abs(s.normalWS.z)>.3?world.x:world.z,world.y*1.73)*float2(3.9,3.2);
        float2 fw=fwidth(tileUV);
        float fade=1-smoothstep(.22,.96,max(fw.x,fw.y));
        tileUV.x+=.5*frac(.5*floor(tileUV.y));
        float2 tile=frac(tileUV);
        float ridge=.86+.11*cos(tile.x*6.283)+.22*tile.y;
        float shadow=1-.28*smoothstep(.79,.98,tile.y);
        color*=lerp(.94,ridge*shadow*(.84+.32*FwHash(floor(tileUV))),fade);
        smoothness=.29;
    }
    else if(skin==11||skin==13){
        float2 q=skin==13?world.xz/1.26:float2(abs(s.normalWS.z)>.65?world.x:world.z,world.y)*float2(3.5,8.4);
        float2 dd=fwidth(q);
        float fade=1-smoothstep(.25,1.08,max(dd.x,dd.y));
        if(skin==11)q.x+=frac(floor(q.y)*.5);
        float2 cellPos=frac(q);
        float face=FwBox(cellPos,float2(.025,.051),float2(.975,.949),clamp(dd*.58,.01,.46));
        float3 grain=color*(.86+.25*FwHash(floor(q)+seed));
        color=lerp(color,lerp(skin==13?color*.6:color*.74+.049,grain,face),fade);
        color*=.85+.22*FwNoise(world.xz*.7+world.y*.31);
        smoothness=skin==13?.32:.17;
    }
    else if(skin==12){glass=.83;color*=.49;pane=.37;}
    else if(skin==14){
        pane=FwHash(floor(uv)+seed);
        float2 local=frac(uv);
        float blind=step(.73,pane)*smoothstep(.38,.43,local.y);
        float inside=.66+.25*FwHash(floor(uv)+seed+8.8);
        color=lerp(color*inside*.47,float3(.36,.34,.28),blind*.65);
        color*=.75+.3*local.y;
        glass=.88-blind*.43;
        lit=step(.59,pane)*(.11+.42*FwHash(floor(uv)+seed+3.1))*(1-.64*blind);
    }
    else if(skin==15){
        // Gepflegter Rasen: etwas satter als die Wiese ringsum, aber nicht mehr als dunkles Rechteck abgesetzt
        color=lerp(color,float3(.115,.185,.060),.75)*(.78+.30*FwNoise(world.xz*.82)+.16*FwNoise(world.xz*3.93));
        smoothness=.075;
    }
    else if(skin==7){
        float n=FwNoise(world.xz*.21)*.6+FwNoise(world.xz*1.3)*.25+FwHash(floor(world.xz*14))*.15*(1-saturate(fwidth(world.x)*9));
        float2 asphalt=world.xz;
        float px=max(fwidth(asphalt.x),fwidth(asphalt.y));
        float micro=(1-smoothstep(.022,.095,px))*(FwNoise(asphalt*21)-.5);
        float repair=FwNoise(asphalt*.63+FwNoise(asphalt*1.35)*.16);
        float patch=smoothstep(.79,.86,repair);
        float joint=1-smoothstep(.005,.025+px*.18,abs(repair-.79));
        color*=(.82+.36*n+micro*.38)*(1-.11*patch-.075*joint);
        smoothness=.19+.08*patch+.15*n;
        s.normalWS=normalize(s.normalWS+float3(micro,.0,micro*.67)*.17);
    }else if(skin==9){
        float2 q=world.xz/float2(.92,.92);float2 e=abs(frac(q)-.5),v=fwidth(q);
        float fade=1-saturate(max(v.x,v.y)*2.2);
        color*=lerp(1,.88+.22*FwHash(floor(q)),fade)*(1-.28*smoothstep(.46,.49,max(e.x,e.y))*fade);
    }
    else if(skin==16){
        // Gelände: Die Bodenkarte liefert den Grundton, Halme, Flecken, Fels und Sandkörner kommen aus dem Rauschen.
        // Jede Stufe blendet aus, sobald sie feiner als ein Bildpunkt wird.
        color=s.baseColor;
        float2 q=world.xz;float px=max(fwidth(q.x),fwidth(q.y));
        float4 keep=1-smoothstep(.22,.75,px*float4(.23,1.1,4.6,17));
        float broad=FwNoise(q*.23+7)-.5,tuft=(FwNoise(q*1.1)-.5)*keep.y,blade=(FwNoise(q*4.6+broad*3)-.5)*keep.z,fine=(FwNoise(q*float2(17,14))-.5)*keep.w;
        float grass=saturate((color.g-max(color.r*.86,color.b))*13),steep=smoothstep(.10,.34,1-up);
        float3 lawn=color*(1+broad*.10+tuft*.16+blade*.30+fine*.42);
        lawn=lerp(lawn,lawn*float3(1.14,1.04,.86),saturate(broad*.8+tuft*.5));
        float3 sand=color*(1+broad*.10+tuft*.10+blade*.16+fine*.24);
        float seam=FwNoise(float2(world.y*.9+broad*3,dot(q,float2(.05,.04))));
        float3 rock=float3(.235,.225,.205)*(.62+.55*seam+tuft*.5+blade*.5);
        color=lerp(lerp(sand,lawn,grass),rock,steep*.85);
        float2 bump=float2(FwNoise(q*4.6+float2(.31,0)+broad*3)-.5,FwNoise(q*4.6+float2(0,.31)+broad*3)-.5)*keep.z-blade;
        s.normalWS=normalize(s.normalWS-float3(bump.x,0,bump.y)*lerp(.3,.55,grass));
        smoothness=lerp(.16,.07,grass);meadow=grass;
    }
    if(skin==1||skin==3||skin==4){
        color*=lerp(.72,1,smoothstep(0,4.5,uv.y));                      // Schmutz und Schatten am Sockel
        color*=lerp(1,.93+.12*FwNoise(uv*float2(.35,.12)+seed),1-glass); // leichte Verwitterung
    }
    if(skin==1||skin==11){
        float2 wall=float2(abs(s.normalWS.z)>.65?world.x:world.z,world.y);
        float streak=FwNoise(wall*float2(2.65,.095));
        float grain=(FwNoise(wall*13.4)-.5)*(1-smoothstep(.04,.25,length(fwidth(wall))));
        color*=1+(streak*.094-.047+grain*.19)*(1-glass);
    }
    // Glas spiegelt Himmel und Nachbarn: kräftiger als blanker Kunststoff, dafür als dunkles Metall gerechnet.
    if(glass>.01){
        smoothness=lerp(smoothness,.94,glass);metal=glass*.42;
        float2 cellUV=frac(uv/cell);
        float blinds=step(.79,pane)*smoothstep(.52,.56,cellUV.y)*(1-distant);
        if(skin==1||skin==4){
            color*=.74+.23*pane+.1*cellUV.y;
            color=lerp(color,float3(.29,.26,.224),blinds*.39);
            lit*=1-.62*blinds;
        }
        color=lerp(color,color*.84+float3(.028,.048,.066),glass*.73);
        float3 wobble=float3(frac(pane*7.3),frac(pane*3.1),frac(pane*11.7))-.5;
        s.normalWS=normalize(s.normalWS+wobble*.035*glass*(1-distant));
    }
    // Nässe: dunkler und spiegelnd. Pfützen stehen auf Straßen und Flachdächern, nicht auf Ziegeln, Rasen oder Wiese.
    float flatness=smoothstep(.6,.95,up);
    float wet=saturate(max(_FwWet,(1-smoothstep(_FwTide+.05,_FwTide+.5,world.y))*.8)*(skin==6||skin==15?.35:skin==17?0:skin==16?lerp(1,.35,meadow):1));
    if(wet>.001){
        float puddle=smoothstep(.50,.62,FwNoise(world.xz*.16)*.65+FwNoise(world.xz*.71)*.35)*flatness*(skin==6||skin==10||skin==15||skin==16?0:1);
        color*=lerp(1,skin==7||skin==9?.58:.78,wet*(1-glass));
        smoothness=lerp(smoothness,max(smoothness,lerp(.55,.95,puddle)*lerp(.75,1,flatness)),wet);
        s.normalWS=normalize(lerp(s.normalWS,float3(0,1,0),puddle*wet*.8));
    }
    float snow=_FwSnow*smoothstep(.35,.8,up+FwNoise(world.xz*.9)*.24-.12)*(skin==7?.42:skin==2||skin==17?0:1);
    color=lerp(color,float3(.80,.84,.90)*(.91+.10*FwNoise(world.xz*.31)+.05*FwNoise(world.xz*2.3)),snow);smoothness=lerp(smoothness,.28,snow);metal*=1-snow;
    s.baseColor=saturate(color);
    s.perceptualSmoothness=smoothness;
    s.metallic=metal;
    float evening=smoothstep(.22,.8,_FwNight+(FwHash(float2(seed,7.7))-.5)*.22);
    // Streulicht im Schatten der Häuser, von kühlem Himmel und hellem Gehweg.
    // Auf Glas bleibt ein heller Horizont über den dunkleren Reflexen der Straße.
    float3 skyTint=lerp(float3(.45,.63,.94),float3(.70,.86,1),1-_FwNight);
    float3 bounce=color*skyTint*lerp(.14,.059,_FwNight)*lerp(1,.34,up);
    float3 v=GetWorldSpaceNormalizeViewDir(input.positionRWS);
    float3 reflected=reflect(-v,s.normalWS);
    float horizon=saturate(reflected.y*2.7+.61);
    float3 sheen=lerp(float3(.036,.073,.092),float3(.24,.46,.66),horizon);
    sheen*=glass*lerp(.34,.028,_FwNight)*(.78+.18*pane+.13*FwNoise(reflected.xz*15));
    float emission=skin==2?1.26:skin==3?1.13:.99;
    glow=lamp*lit*evening*(1-snow)*emission+bounce+sheen;
    if(skin==6)glow+=color*.23*(1-_FwNight);
    if(skin==2)glow+=lamp*(1-evening)*(lamp.b>lamp.r*2?1.25:.32);
    // Infoansichten müssen auch nachts und im Schatten lesbar bleiben.
    if(skin==17)glow=color*lerp(.34,.30,_FwNight);
}
#endif
