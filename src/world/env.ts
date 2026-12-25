// Gelände, Wasser, Himmel, Licht und Wetter.
import * as THREE from 'three';
import { CELL, HALF, N, WORLD, fbm, type Terrain } from '../sim/terrain';
import { clamp, lerp, smooth } from '../sim/geom';
import type { Weather } from '../sim/sim';

export const U = { night: { value: 0 }, time: { value: 0 }, overlay: { value: null as THREE.Texture | null }, overlayOn: { value: 0 }, wetness: { value: 0 }, level: { value: 0 }, flood: { value: 0 } };
const NOISE = `float h21(vec2 p){p=fract(p*vec2(123.34,345.45));p+=dot(p,p+34.345);return fract(p.x*p.y);} float vn(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h21(i),h21(i+vec2(1,0)),f.x),mix(h21(i+vec2(0,1)),h21(i+vec2(1,1)),f.x),f.y);} float fb(vec2 p){return vn(p)*.5+vn(p*2.03+7.)*.27+vn(p*4.1+3.)*.15+vn(p*8.3)*.08;}`;

export class Env {
  group = new THREE.Group(); sun = new THREE.DirectionalLight('#fff', 3); hemi = new THREE.HemisphereLight('#cfe4ea', '#8a8264', 1.1); fog = new THREE.FogExp2('#cfdde0', 0.00042);
  terrain: THREE.Mesh | null = null; private water: THREE.Mesh; private sky: THREE.Mesh; private wu: Record<string, { value: any }>; private su: Record<string, { value: any }>; private rain: THREE.LineSegments; private wetTex: THREE.DataTexture; private cloud = 0.3; private wetSky = 0; private haze = 0;
  constructor(scene: THREE.Scene) {
    scene.add(this.group); scene.fog = this.fog; this.group.add(this.hemi, this.sun, this.sun.target);
    this.sun.castShadow = true; this.sun.shadow.mapSize.set(3072, 3072); this.sun.shadow.bias = -0.0004; this.sun.shadow.normalBias = 0.6;
    this.su = { sun: { value: new THREE.Vector3(0, 1, 0) }, top: { value: new THREE.Color() }, low: { value: new THREE.Color() }, glow: { value: new THREE.Color() }, cloud: { value: 0.3 }, time: U.time, night: U.night };
    this.sky = new THREE.Mesh(new THREE.SphereGeometry(6000, 32, 20), new THREE.ShaderMaterial({ side: THREE.BackSide, depthWrite: false, fog: false, uniforms: this.su, vertexShader: 'varying vec3 d; void main(){ d=normalize(position); gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.); }', fragmentShader: `varying vec3 d; uniform vec3 sun,top,low,glow; uniform float cloud,time,night; ${NOISE}
      void main(){ vec3 n=normalize(d); float y=max(n.y,0.); vec3 c=mix(low,top,pow(y,.55)); float s=max(dot(n,sun),0.); c+=glow*(pow(s,8.)*.35+pow(s,400.)*3.*(1.-night));
      vec3 m=normalize(vec3(-sun.x,abs(sun.y)+.35,-sun.z)); float md=dot(n,m); c+=vec3(1.,.96,.82)*night*(smoothstep(.9994,.9997,md)*1.1+pow(max(md,0.),600.)*.12);
      if(n.y>.02){ vec2 p=n.xz/(n.y+.12); float st=step(.9975,h21(floor(p*140.)))*night*(1.-cloud); c+=st*.8*smoothstep(.02,.3,n.y); float f=smoothstep(1.-cloud*.95,1.25-cloud*.5,fb(p*1.6+time*.006)+.32); c=mix(c,mix(low,vec3(1.),.45*(1.-night))*(1.-.45*cloud*cloud),f*.85*smoothstep(.02,.22,n.y)); }
      gl_FragColor=vec4(c,1.);
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
      }` })); this.sky.frustumCulled = false; this.sky.renderOrder = -10; this.group.add(this.sky);
    this.wetTex = new THREE.DataTexture(new Uint8Array(N * N).fill(255), N, N, THREE.RedFormat); this.wetTex.magFilter = this.wetTex.minFilter = THREE.LinearFilter; this.wetTex.needsUpdate = true;
    this.wu = { hmap: { value: null }, wet: { value: this.wetTex }, time: U.time, level: U.level, sun: this.su.sun, top: this.su.top, low: this.su.low, glow: this.su.glow, night: U.night, storm: { value: 0 }, fogD: { value: 0.0004 }, fogC: { value: this.fog.color } };
    const g = new THREE.PlaneGeometry(9000, 9000); g.rotateX(-Math.PI / 2);
    this.water = new THREE.Mesh(g, new THREE.ShaderMaterial({ transparent: true, uniforms: this.wu, vertexShader: 'varying vec3 w; void main(){ vec4 p=modelMatrix*vec4(position,1.); w=p.xyz; gl_Position=projectionMatrix*viewMatrix*p; }', fragmentShader: `varying vec3 w; uniform sampler2D hmap,wet; uniform float time,level,night,storm,fogD; uniform vec3 sun,top,low,glow,fogC; ${NOISE}
      float H(vec2 p){ return vn(p*.09+vec2(time*.35,time*.2))*1.2+vn(p*.23-vec2(time*.5,-time*.3))*.6+vn(p*.6+vec2(-time*.6,time*.7))*.25; }
      void main(){ vec2 uv=(w.xz+${HALF}.)/${WORLD}.; uv=clamp(uv,0.,1.)*${(N - 1) / N}+${0.5 / N}; float h=texture2D(hmap,uv).r, q=texture2D(wet,uv).r, dep=level-h; if(dep>0.05&&q<.45&&h>-1.) discard;
      float e=.8, a=.16+storm*.3, far=length(cameraPosition-w); a*=1./(1.+far*.0025); vec3 n=normalize(vec3((H(w.xz-vec2(e,0))-H(w.xz+vec2(e,0)))*a,1.,(H(w.xz-vec2(0,e))-H(w.xz+vec2(0,e)))*a));
      vec3 v=normalize(cameraPosition-w), r=reflect(-v,n); float fr=.04+.96*pow(1.-max(dot(v,n),0.),5.); vec3 sk=mix(low,top,pow(max(r.y,0.),.55));
      float day=1.-night*.68; vec3 deep=vec3(.015,.13,.17)*day, shal=vec3(.12,.42,.40)*day; vec3 c=mix(shal,deep,smoothstep(0.,6.,dep)); c*=.55+.45*max(sun.y,0.)+.1;
      c=mix(c,sk,clamp(fr,0.,.85)); c+=glow*pow(max(dot(r,sun),0.),220.)*2.2*(1.-night); vec3 m=normalize(vec3(-sun.x,abs(sun.y)+.35,-sun.z)); c+=vec3(.6,.62,.55)*night*pow(max(dot(r,m),0.),160.);
      float fo=smoothstep(.75+.3*sin(time*.7+vn(w.xz*.05)*9.),0.,dep)*smoothstep(.35,.7,vn(w.xz*.7+time*.25)); fo=max(fo,storm*smoothstep(.72,.95,vn(w.xz*.12+time*.5))*.7); c=mix(c,vec3(.93,.96,.94)*day,fo*.75);
      float al=mix(.62,.97,smoothstep(0.,3.5,dep)); al=max(al,fo); float f=1.-exp(-fogD*fogD*far*far); gl_FragColor=vec4(mix(c,fogC,f),max(al,f));
      #include <tonemapping_fragment>
      #include <colorspace_fragment>
      }` })); this.water.renderOrder = 2; this.group.add(this.water);
    const R = 2600, p = new Float32Array(R * 6); for (let i = 0; i < R; i++) { const x = Math.random() * 260 - 130, y = Math.random() * 130, z = Math.random() * 260 - 130; p.set([x, y, z, x + 0.5, y + 3.2, z], i * 6); } const rg = new THREE.BufferGeometry(); rg.setAttribute('position', new THREE.BufferAttribute(p, 3)); this.rain = new THREE.LineSegments(rg, new THREE.LineBasicMaterial({ color: '#dce9ec', transparent: true, opacity: 0.35, fog: false })); this.rain.frustumCulled = false; this.rain.visible = false; this.group.add(this.rain);
  }
  build(t: Terrain) {
    if (this.terrain) { this.group.remove(this.terrain); this.terrain.geometry.dispose(); }
    // Innenfläche plus Rand, der die Kante bis in den Dunst verlängert
    const ext = [2600, 1500, 800, 380, 160, 60], M = N + ext.length * 2, xs: number[] = [...ext.map(e => -HALF - e), ...Array.from({ length: N }, (_, i) => i * CELL - HALF), ...[...ext].reverse().map(e => HALF + e)];
    const pos = new Float32Array(M * M * 3), col = new Float32Array(M * M * 3), c = new THREE.Color(), H = (x: number, z: number) => t.height(clamp(x, -HALF, HALF), clamp(z, -HALF, HALF));
    const sand = new THREE.Color('#cdb98b'), mud = new THREE.Color('#7d7358'), marsh = new THREE.Color('#93a262'), grass = new THREE.Color('#7f9f57'), dry = new THREE.Color('#a9a868'), rock = new THREE.Color('#8f897d');
    for (let j = 0; j < M; j++) for (let i = 0; i < M; i++) { const x = xs[i], z = xs[j], h = H(x, z), k = (j * M + i) * 3; pos.set([x, h, z], k); const n = fbm(t.seed + 77, x / 60, z / 60, 3), sl = Math.hypot(H(x + 8, z) - H(x - 8, z), H(x, z + 8) - H(x, z - 8)) / 16;
      c.copy(mud).lerp(sand, smooth(-2.2, 0.1, h)).lerp(marsh, smooth(0.5, 1.3, h + n * 0.7 - 0.3)).lerp(grass, smooth(1.6, 3.4, h + n)).lerp(dry, smooth(0.45, 0.75, n) * 0.55 * smooth(1, 4, h)).lerp(rock, smooth(0.45, 0.9, sl)).multiplyScalar(0.92 + n * 0.2); col.set([c.r, c.g, c.b], k); }
    const idx = new Uint32Array((M - 1) * (M - 1) * 6); let q = 0; for (let j = 0; j < M - 1; j++) for (let i = 0; i < M - 1; i++) { const k = j * M + i; idx.set([k, k + M, k + 1, k + 1, k + M, k + M + 1], q); q += 6; }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.setIndex(new THREE.BufferAttribute(idx, 1)); g.computeVertexNormals();
    const m = new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.96 }); m.onBeforeCompile = s => {
      Object.assign(s.uniforms, { ov: U.overlay, ovOn: U.overlayOn, wetness: U.wetness, lvl: U.level, fl: U.flood }); s.vertexShader = 'varying vec3 vW;\n' + s.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\nvW=position;');
      s.fragmentShader = `varying vec3 vW; uniform sampler2D ov; uniform float ovOn,wetness,lvl,fl; ${NOISE}\n` + s.fragmentShader.replace('#include <color_fragment>', `#include <color_fragment>
        float gn=vn(vW.xz*.9)*.6+vn(vW.xz*3.7)*.4; diffuseColor.rgb*=.86+gn*.26; diffuseColor.rgb*=mix(.62,1.,smoothstep(-.1,.7,vW.y-lvl)); diffuseColor.rgb*=1.-wetness*.25;
        if(ovOn>.5){ vec4 o=texture2D(ov,(vW.xz+${HALF}.)/${WORLD}.); float g=dot(diffuseColor.rgb,vec3(.33)); diffuseColor.rgb=mix(mix(diffuseColor.rgb,vec3(g),.6),o.rgb,o.a); }
        if(fl>.5&&vW.y>-.2){ vec3 k=vW.y<1.3?vec3(.85,.16,.08):vW.y<2.6?vec3(.93,.52,.1):vW.y<3.6?vec3(.9,.8,.25):vec3(.25,.55,.35); diffuseColor.rgb=mix(diffuseColor.rgb,k,.62); }`).replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor=mix(roughnessFactor,.55,wetness);'); };
    this.terrain = new THREE.Mesh(g, m); this.terrain.receiveShadow = true; this.group.add(this.terrain);
    const hm = new THREE.DataTexture(new Float32Array(t.h), N, N, THREE.RedFormat, THREE.FloatType); hm.magFilter = hm.minFilter = THREE.LinearFilter; hm.needsUpdate = true; this.wu.hmap.value = hm;
  }
  setWet(w: Uint8Array) { const d = this.wetTex.image.data as Uint8Array; for (let i = 0; i < w.length; i++) d[i] = w[i] * 255; this.wetTex.needsUpdate = true; }
  update(dt: number, hour: number, level: number, weather: Weather, focus: THREE.Vector3, dist: number, cam: THREE.Vector3) {
    U.time.value += dt; U.level.value += (level - U.level.value) * Math.min(1, dt * 3); this.water.position.y = U.level.value; const k = Math.min(1, dt * 0.6);
    const tc = { klar: 0.22, wolkig: 0.62, regen: 0.9, nebel: 0.7, sturm: 1 }[weather], rain = weather === 'regen' ? 1 : weather === 'sturm' ? 1.6 : 0; this.cloud += (tc - this.cloud) * k; this.wetSky += (rain - this.wetSky) * k; this.haze += ((weather === 'nebel' ? 1 : 0) - this.haze) * k; U.wetness.value = Math.min(1, this.wetSky); this.wu.storm.value += ((weather === 'sturm' ? 1 : weather === 'regen' ? 0.25 : 0) - this.wu.storm.value) * k;
    const a = ((hour - 6) / 14) * Math.PI, day = hour > 6 && hour < 20, el = day ? Math.sin(a) : -0.2, sx = -Math.cos(a), night = 1 - smooth(-0.02, 0.24, day ? el : -0.1), s = this.su.sun.value as THREE.Vector3; const nk = Math.min(1, dt * 1.5); U.night.value += (night - U.night.value) * nk; const n = U.night.value;
    s.set(sx * 0.82, Math.max(el, -0.2) * 0.9 + 0.04, 0.42).normalize(); const gold = (1 - smooth(0.12, 0.55, Math.max(el, 0))) * (1 - n), cl = this.cloud;
    const mix = (d: string, g: string, m: string, o: THREE.Color) => { const t = new THREE.Color(g); return o.set(d).lerp(t, gold).lerp(new THREE.Color(m), n); };
    mix('#4d93b8', '#7d92a8', '#0a1424', this.su.top.value); mix('#cfe3e6', '#f0bf8d', '#1c2c40', this.su.low.value); mix('#fff2cf', '#ffb066', '#000000', this.su.glow.value); const grey = new THREE.Color(n > 0.5 ? '#182028' : '#93a0a4'); this.su.top.value.lerp(grey, cl * cl * 0.72); this.su.low.value.lerp(grey, cl * cl * 0.55); this.su.glow.value.multiplyScalar(1 - cl * 0.7); this.su.cloud.value = cl;
    this.fog.color.copy(this.su.low.value); this.fog.density = lerp(0.00032, 0.0016, this.haze) + this.wetSky * 0.00025; this.wu.fogD.value = this.fog.density;
    this.sun.color.set('#fff3dc').lerp(new THREE.Color('#ffb273'), gold).lerp(new THREE.Color('#8fb0e0'), n); this.sun.intensity = lerp(3.3 * (1 - cl * 0.62), 1.25, n); this.hemi.intensity = lerp(1.15 + cl * 0.35, 1.15, n); this.hemi.color.set('#d6e8ee').lerp(new THREE.Color('#7d9ad0'), n); this.hemi.groundColor.set('#958c6c').lerp(new THREE.Color('#3c465c'), n);
    const dir = n > 0.6 ? new THREE.Vector3(-s.x * 0.6, 0.75, -0.4).normalize() : new THREE.Vector3(s.x, Math.max(s.y, 0.16), s.z).normalize(), r = clamp(dist * 0.95, 90, 780), snap = (r * 2) / 3072 * 8; this.sun.target.position.set(Math.round(focus.x / snap) * snap, focus.y, Math.round(focus.z / snap) * snap); this.sun.position.copy(this.sun.target.position).addScaledVector(dir, 1400);
    const c = this.sun.shadow.camera; if (Math.abs(c.right - r) > r * 0.04) { c.left = c.bottom = -r; c.right = c.top = r; c.near = 200; c.far = 2600; c.updateProjectionMatrix(); }
    this.sky.position.copy(cam); this.rain.visible = this.wetSky > 0.15; if (this.rain.visible) { this.rain.position.set(cam.x, cam.y - 90 - ((U.time.value * 95) % 60), cam.z); (this.rain.material as THREE.LineBasicMaterial).opacity = 0.28 * Math.min(1, this.wetSky); }
  }
  shadows(size: number) { this.sun.castShadow = size > 0; if (size) { this.sun.shadow.mapSize.set(size, size); this.sun.shadow.map?.dispose(); this.sun.shadow.map = null as any; } }
}
