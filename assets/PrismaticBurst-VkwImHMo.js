import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Texture-C0QfovOa.js";import{n as f,t as p}from"./Triangle-BqXXcY-2.js";var m,h,g,_,v,y,b;function x(){return(x=e((()=>{o(),l(),i(),u(),f(),m=t(n(),1),h=r(),g=`#version 300 es
in vec2 position;
in vec2 uv;
out vec2 vUv;
void main() {
    vUv = uv;
    gl_Position = vec4(position, 0.0, 1.0);
}
`,_=`#version 300 es
precision highp float;
precision highp int;

out vec4 fragColor;

uniform vec2  uResolution;
uniform float uTime;

uniform float uIntensity;
uniform float uSpeed;
uniform int   uAnimType;
uniform vec2  uMouse;
uniform int   uColorCount;
uniform float uDistort;
uniform vec2  uOffset;
uniform sampler2D uGradient;
uniform float uNoiseAmount;
uniform int   uRayCount;

float hash21(vec2 p){
    p = floor(p);
    float f = 52.9829189 * fract(dot(p, vec2(0.065, 0.005)));
    return fract(f);
}

mat2 rot30(){ return mat2(0.8, -0.5, 0.5, 0.8); }

float layeredNoise(vec2 fragPx){
    vec2 p = mod(fragPx + vec2(uTime * 30.0, -uTime * 21.0), 1024.0);
    vec2 q = rot30() * p;
    float n = 0.0;
    n += 0.40 * hash21(q);
    n += 0.25 * hash21(q * 2.0 + 17.0);
    n += 0.20 * hash21(q * 4.0 + 47.0);
    n += 0.10 * hash21(q * 8.0 + 113.0);
    n += 0.05 * hash21(q * 16.0 + 191.0);
    return n;
}

vec3 rayDir(vec2 frag, vec2 res, vec2 offset, float dist){
    float focal = res.y * max(dist, 1e-3);
    return normalize(vec3(2.0 * (frag - offset) - res, focal));
}

float edgeFade(vec2 frag, vec2 res, vec2 offset){
    vec2 toC = frag - 0.5 * res - offset;
    float r = length(toC) / (0.5 * min(res.x, res.y));
    float x = clamp(r, 0.0, 1.0);
    float q = x * x * x * (x * (x * 6.0 - 15.0) + 10.0);
    float s = q * 0.5;
    s = pow(s, 1.5);
    float tail = 1.0 - pow(1.0 - s, 2.0);
    s = mix(s, tail, 0.2);
    float dn = (layeredNoise(frag * 0.15) - 0.5) * 0.0015 * s;
    return clamp(s + dn, 0.0, 1.0);
}

mat3 rotX(float a){ float c = cos(a), s = sin(a); return mat3(1.0,0.0,0.0, 0.0,c,-s, 0.0,s,c); }
mat3 rotY(float a){ float c = cos(a), s = sin(a); return mat3(c,0.0,s, 0.0,1.0,0.0, -s,0.0,c); }
mat3 rotZ(float a){ float c = cos(a), s = sin(a); return mat3(c,-s,0.0, s,c,0.0, 0.0,0.0,1.0); }

vec3 sampleGradient(float t){
    t = clamp(t, 0.0, 1.0);
    return texture(uGradient, vec2(t, 0.5)).rgb;
}

vec2 rot2(vec2 v, float a){
    float s = sin(a), c = cos(a);
    return mat2(c, -s, s, c) * v;
}

float bendAngle(vec3 q, float t){
    float a = 0.8 * sin(q.x * 0.55 + t * 0.6)
            + 0.7 * sin(q.y * 0.50 - t * 0.5)
            + 0.6 * sin(q.z * 0.60 + t * 0.7);
    return a;
}

void main(){
    vec2 frag = gl_FragCoord.xy;
    float t = uTime * uSpeed;
    float jitterAmp = 0.1 * clamp(uNoiseAmount, 0.0, 1.0);
    vec3 dir = rayDir(frag, uResolution, uOffset, 1.0);
    float marchT = 0.0;
    vec3 col = vec3(0.0);
    float n = layeredNoise(frag);
    vec4 c = cos(t * 0.2 + vec4(0.0, 33.0, 11.0, 0.0));
    mat2 M2 = mat2(c.x, c.y, c.z, c.w);
    float amp = clamp(uDistort, 0.0, 50.0) * 0.15;

    mat3 rot3dMat = mat3(1.0);
    if(uAnimType == 1){
      vec3 ang = vec3(t * 0.31, t * 0.21, t * 0.17);
      rot3dMat = rotZ(ang.z) * rotY(ang.y) * rotX(ang.x);
    }
    mat3 hoverMat = mat3(1.0);
    if(uAnimType == 2){
      vec2 m = uMouse * 2.0 - 1.0;
      vec3 ang = vec3(m.y * 0.6, m.x * 0.6, 0.0);
      hoverMat = rotY(ang.y) * rotX(ang.x);
    }

    for (int i = 0; i < 44; ++i) {
        vec3 P = marchT * dir;
        P.z -= 2.0;
        float rad = length(P);
        vec3 Pl = P * (10.0 / max(rad, 1e-6));

        if(uAnimType == 0){
            Pl.xz *= M2;
        } else if(uAnimType == 1){
      Pl = rot3dMat * Pl;
        } else {
      Pl = hoverMat * Pl;
        }

        float stepLen = min(rad - 0.3, n * jitterAmp) + 0.1;

        float grow = smoothstep(0.35, 3.0, marchT);
        float a1 = amp * grow * bendAngle(Pl * 0.6, t);
        float a2 = 0.5 * amp * grow * bendAngle(Pl.zyx * 0.5 + 3.1, t * 0.9);
        vec3 Pb = Pl;
        Pb.xz = rot2(Pb.xz, a1);
        Pb.xy = rot2(Pb.xy, a2);

        float rayPattern = smoothstep(
            0.5, 0.7,
            sin(Pb.x + cos(Pb.y) * cos(Pb.z)) *
            sin(Pb.z + sin(Pb.y) * cos(Pb.x + t))
        );

        if (uRayCount > 0) {
            float ang = atan(Pb.y, Pb.x);
            float comb = 0.5 + 0.5 * cos(float(uRayCount) * ang);
            comb = pow(comb, 3.0);
            rayPattern *= smoothstep(0.15, 0.95, comb);
        }

        vec3 spectralDefault = 1.0 + vec3(
            cos(marchT * 3.0 + 0.0),
            cos(marchT * 3.0 + 1.0),
            cos(marchT * 3.0 + 2.0)
        );

        float saw = fract(marchT * 0.25);
        float tRay = saw * saw * (3.0 - 2.0 * saw);
        vec3 userGradient = 2.0 * sampleGradient(tRay);
        vec3 spectral = (uColorCount > 0) ? userGradient : spectralDefault;
        vec3 base = (0.05 / (0.4 + stepLen))
                  * smoothstep(5.0, 0.0, rad)
                  * spectral;

        col += base * rayPattern;
        marchT += stepLen;
    }

    col *= edgeFade(frag, uResolution, uOffset);
    col *= uIntensity;

    fragColor = vec4(clamp(col, 0.0, 1.0), 1.0);
}`,v=e=>{let t=e.trim();if(t.startsWith(`#`)&&(t=t.slice(1)),t.length===3){let e=t[0],n=t[1],r=t[2];t=e+e+n+n+r+r}let n=Number.parseInt(t,16);return isNaN(n)||t.length!==6&&t.length!==8?[1,1,1]:[(n>>16&255)/255,(n>>8&255)/255,(n&255)/255]},y=e=>{if(e==null)return 0;if(typeof e==`number`)return e;let t=String(e).trim(),n=Number.parseFloat(t.replace(`px`,``));return isNaN(n)?0:n},b=({intensity:e=2,speed:t=.5,animationType:n=`rotate3d`,colors:r,distort:i=0,paused:o=!1,offset:l={x:0,y:0},hoverDampness:u=0,rayCount:f,mixBlendMode:b=`lighten`})=>{let x=(0,m.useRef)(null),S=(0,m.useRef)(null),C=(0,m.useRef)(null),w=(0,m.useRef)([.5,.5]),T=(0,m.useRef)([.5,.5]),E=(0,m.useRef)(o),D=(0,m.useRef)(null),O=(0,m.useRef)(u),k=(0,m.useRef)(!0),A=(0,m.useRef)(null),j=(0,m.useRef)(null);return(0,m.useEffect)(()=>{E.current=o},[o]),(0,m.useEffect)(()=>{O.current=u},[u]),(0,m.useEffect)(()=>{let e=x.current;if(!e)return;let t=Math.min(window.devicePixelRatio||1,2),n=new s({dpr:t,alpha:!1,antialias:!1});C.current=n;let r=n.gl;r.canvas.style.position=`absolute`,r.canvas.style.inset=`0`,r.canvas.style.width=`100%`,r.canvas.style.height=`100%`,r.canvas.style.mixBlendMode=b&&b!==`none`?b:``,e.append(r.canvas);let i=new Uint8Array([255,255,255,255]),o=new d(r,{image:i,width:1,height:1,generateMipmaps:!1,flipY:!1});o.minFilter=r.LINEAR,o.magFilter=r.LINEAR,o.wrapS=r.CLAMP_TO_EDGE,o.wrapT=r.CLAMP_TO_EDGE,D.current=o;let l=new a(r,{vertex:g,fragment:_,uniforms:{uResolution:{value:[1,1]},uTime:{value:0},uIntensity:{value:1},uSpeed:{value:1},uAnimType:{value:0},uMouse:{value:[.5,.5]},uColorCount:{value:0},uDistort:{value:0},uOffset:{value:[0,0]},uGradient:{value:o},uNoiseAmount:{value:.8},uRayCount:{value:0}}});S.current=l;let u=new p(r),f=new c(r,{geometry:u,program:l});j.current=u,A.current=f;let m=()=>{let t=e.clientWidth||1,i=e.clientHeight||1;n.setSize(t,i),l.uniforms.uResolution.value=[r.drawingBufferWidth,r.drawingBufferHeight]},h=null;`ResizeObserver`in globalThis?(h=new ResizeObserver(m),h.observe(e)):window.addEventListener(`resize`,m),m();let v=t=>{let n=e.getBoundingClientRect(),r=(t.clientX-n.left)/Math.max(n.width,1),i=(t.clientY-n.top)/Math.max(n.height,1);w.current=[Math.min(Math.max(r,0),1),Math.min(Math.max(i,0),1)]};e.addEventListener(`pointermove`,v,{passive:!0});let y=null;`IntersectionObserver`in globalThis&&(y=new IntersectionObserver(e=>{e[0]&&(k.current=e[0].isIntersecting)},{root:null,threshold:.01}),y.observe(e));let M=()=>{};document.addEventListener(`visibilitychange`,M);let N=0,P=performance.now(),F=0,I=e=>{let t=Math.max(0,e-P)*.001;P=e;let r=k.current&&!document.hidden;if(E.current||(F+=t),!r){N=requestAnimationFrame(I);return}let i=.02+Math.max(0,Math.min(1,O.current))*.5,a=1-Math.exp(-t/i),o=w.current,s=T.current;s[0]+=(o[0]-s[0])*a,s[1]+=(o[1]-s[1])*a,l.uniforms.uMouse.value=s,l.uniforms.uTime.value=F,n.render({scene:A.current}),N=requestAnimationFrame(I)};return N=requestAnimationFrame(I),()=>{cancelAnimationFrame(N),e.removeEventListener(`pointermove`,v),h?.disconnect(),h||window.removeEventListener(`resize`,m),y?.disconnect(),document.removeEventListener(`visibilitychange`,M);try{r.canvas.remove()}catch{}A.current=null,j.current=null,S.current=null;try{let e=C.current?.gl;e&&D.current?.texture&&e.deleteTexture(D.current.texture)}catch{}S.current=null,C.current=null,D.current=null,A.current=null,j.current=null}},[]),(0,m.useEffect)(()=>{let e=C.current?.gl?.canvas;e&&(e.style.mixBlendMode=b&&b!==`none`?b:``)},[b]),(0,m.useEffect)(()=>{let a=S.current,o=C.current,s=D.current;if(!a||!o||!s)return;a.uniforms.uIntensity.value=e??1,a.uniforms.uSpeed.value=t??1;let c={rotate:0,rotate3d:1,hover:2};a.uniforms.uAnimType.value=c[n??`rotate`],a.uniforms.uDistort.value=typeof i==`number`?i:0;let u=y(l?.x),d=y(l?.y);a.uniforms.uOffset.value=[u,d],a.uniforms.uRayCount.value=Math.max(0,Math.floor(f??0));let p=0;if(Array.isArray(r)&&r.length>0){let e=o.gl,t=r.slice(0,64);p=t.length;let n=new Uint8Array(p*4);for(let e=0;e<p;e++){let[r,i,a]=v(t[e]);n[e*4+0]=Math.round(r*255),n[e*4+1]=Math.round(i*255),n[e*4+2]=Math.round(a*255),n[e*4+3]=255}s.image=n,s.width=p,s.height=1,s.minFilter=e.LINEAR,s.magFilter=e.LINEAR,s.wrapS=e.CLAMP_TO_EDGE,s.wrapT=e.CLAMP_TO_EDGE,s.flipY=!1,s.generateMipmaps=!1,s.format=e.RGBA,s.type=e.UNSIGNED_BYTE,s.needsUpdate=!0}else p=0;a.uniforms.uColorCount.value=p},[e,t,n,r,i,l,f]),(0,h.jsx)(`div`,{className:`prismatic-burst-container`,ref:x})}})))()}x();export{b as default};