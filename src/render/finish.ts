// Nachbearbeitung: weiche Kontaktschatten aus der Tiefe (halbe Auflösung), Farbkraft und Randabdunklung.
import * as THREE from 'three';
import { FullScreenQuad, Pass } from 'three/addons/postprocessing/Pass.js';

const VS = 'varying vec2 u; void main(){ u=uv; gl_Position=vec4(position.xy,0.,1.); }';
export class FinishPass extends Pass {
  private half = new THREE.WebGLRenderTarget(1, 1, { type: THREE.HalfFloatType, format: THREE.RGFormat, minFilter: THREE.NearestFilter, magFilter: THREE.NearestFilter, depthBuffer: false });
  private ao: THREE.ShaderMaterial; private mix: THREE.ShaderMaterial; private quad = new FullScreenQuad();
  constructor(private cam: THREE.PerspectiveCamera, night: { value: number }) {
    super();
    this.ao = new THREE.ShaderMaterial({ depthTest: false, depthWrite: false, uniforms: { dep: { value: null }, inv: { value: new THREE.Matrix4() }, foc: { value: 1 }, asp: { value: 1 }, px: { value: new THREE.Vector2() } }, vertexShader: VS, fragmentShader: `varying vec2 u; uniform sampler2D dep; uniform mat4 inv; uniform float foc,asp; uniform vec2 px;
      vec3 P(vec2 q){ vec4 p=inv*vec4(q*2.-1.,texture2D(dep,q).r*2.-1.,1.); return p.xyz/p.w; }
      void main(){ vec3 p=P(u); float z=-p.z; if(z>3500.){ gl_FragColor=vec4(1.,z,0.,1.); return; }
        vec3 l=p-P(u-vec2(px.x,0.)), r=P(u+vec2(px.x,0.))-p, d=p-P(u-vec2(0.,px.y)), t=P(u+vec2(0.,px.y))-p;
        vec3 n=normalize(cross(abs(l.z)<abs(r.z)?l:r,abs(d.z)<abs(t.z)?d:t));
        float R=clamp(z*.045,2.5,16.), rs=min(R*foc/z*.5,.16), a0=6.2832*fract(52.9829189*fract(dot(gl_FragCoord.xy,vec2(.06711056,.00583715)))), o=0.;
        for(int i=0;i<14;i++){ float k=(float(i)+.5)/14., a=a0+float(i)*2.39996; vec2 q=u+vec2(cos(a)/asp,sin(a))*rs*k; if(q.x<0.||q.y<0.||q.x>1.||q.y>1.) continue;
          vec3 v=P(q)-p; float vv=dot(v,v), f=max(0.,1.-vv/(R*R)); o+=f*max(0.,dot(v,n)/sqrt(vv+.02)-.09); }
        gl_FragColor=vec4(clamp(1.-o*3.4/14.,0.,1.),z,0.,1.); }` });
    this.mix = new THREE.ShaderMaterial({ depthTest: false, depthWrite: false, uniforms: { img: { value: null }, ao: { value: null }, px: { value: new THREE.Vector2() }, night }, vertexShader: VS, fragmentShader: `varying vec2 u; uniform sampler2D img,ao; uniform vec2 px; uniform float night;
      void main(){ vec4 c=texture2D(img,u); float z=texture2D(ao,u).g, s=0., w=0.;
        for(int j=-2;j<2;j++) for(int i=-2;i<2;i++){ vec2 a=texture2D(ao,u+(vec2(i,j)+.5)*px).rg; float k=1./(.02+abs(a.g-z)/z*40.); s+=a.r*k; w+=k; }
        float o=mix(s/w,1.,smoothstep(900.,2600.,z)), lum=dot(c.rgb,vec3(.2126,.7152,.0722)); o=mix(o,1.,smoothstep(.9,1.8,lum));
        c.rgb*=mix(vec3(o),vec3(1.),vec3(.0,.06,.12)*(1.-o)); // Schatten leicht kühl
        lum=dot(c.rgb,vec3(.2126,.7152,.0722)); c.rgb=max(mix(vec3(lum),c.rgb,mix(1.12,.9,night)),0.);
        vec2 q=u-.5; c.rgb*=1.-dot(q,q)*mix(.34,.5,night); gl_FragColor=c; }` });
  }
  setSize(w: number, h: number) { const x = Math.max(1, w >> 1), y = Math.max(1, h >> 1); this.half.setSize(x, y); this.ao.uniforms.px.value.set(1 / x, 1 / y); this.mix.uniforms.px.value.set(1 / x, 1 / y); }
  render(r: THREE.WebGLRenderer, write: THREE.WebGLRenderTarget, read: THREE.WebGLRenderTarget) {
    const a = this.ao.uniforms; a.dep.value = read.depthTexture; a.inv.value.copy(this.cam.projectionMatrixInverse); a.foc.value = this.cam.projectionMatrix.elements[5]; a.asp.value = this.cam.aspect;
    this.quad.material = this.ao; r.setRenderTarget(this.half); this.quad.render(r);
    this.mix.uniforms.img.value = read.texture; this.mix.uniforms.ao.value = this.half.texture; this.quad.material = this.mix; r.setRenderTarget(this.renderToScreen ? null : write); this.quad.render(r);
  }
}
