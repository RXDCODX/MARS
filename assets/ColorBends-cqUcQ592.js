import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{A as i,K as a,L as o,V as s,X as c,at as l,c as u,lt as d,ot as f,q as p,ut as m}from"./three.module-Ds0sCxVj.js";function h({className:e,style:t,rotation:n=45,speed:r=.2,colors:m=[],transparent:h=!0,autoRotate:x=0,scale:S=1,frequency:C=1,warpStrength:w=1,mouseInfluence:T=1,parallax:E=.5,noise:D=.1}){let O=(0,g.useRef)(null),k=(0,g.useRef)(null),A=(0,g.useRef)(null),j=(0,g.useRef)(null),M=(0,g.useRef)(null),N=(0,g.useRef)(n),P=(0,g.useRef)(x),F=(0,g.useRef)(new l(0,0)),I=(0,g.useRef)(new l(0,0)),L=(0,g.useRef)(8);return(0,g.useEffect)(()=>{let e=O.current,t=new p,n=new o(-1,1,1,-1,0,1),m=new s(2,2),g=Array.from({length:v},()=>new f(0,0,0)),_=new c({vertexShader:b,fragmentShader:y,uniforms:{uCanvas:{value:new l(1,1)},uTime:{value:0},uSpeed:{value:r},uRot:{value:new l(1,0)},uColorCount:{value:0},uColors:{value:g},uTransparent:{value:+!!h},uScale:{value:S},uFrequency:{value:C},uWarpStrength:{value:w},uPointer:{value:new l(0,0)},uMouseInfluence:{value:T},uParallax:{value:E},uNoise:{value:D}},premultipliedAlpha:!0,transparent:!0});j.current=_;let x=new i(m,_);t.add(x);let R=new d({antialias:!1,powerPreference:`high-performance`,alpha:!0});k.current=R,R.outputColorSpace=a,R.setPixelRatio(Math.min(window.devicePixelRatio||1,2)),R.setClearColor(0,+!h),R.domElement.style.width=`100%`,R.domElement.style.height=`100%`,R.domElement.style.display=`block`,e.append(R.domElement);let z=new u,B=()=>{let t=e.clientWidth||1,n=e.clientHeight||1;R.setSize(t,n,!1),_.uniforms.uCanvas.value.set(t,n)};if(B(),`ResizeObserver`in globalThis){let t=new ResizeObserver(B);t.observe(e),M.current=t}else window.addEventListener(`resize`,B);let V=()=>{let e=z.getDelta(),r=z.elapsedTime;_.uniforms.uTime.value=r;let i=(N.current%360+P.current*r)*Math.PI/180,a=Math.cos(i),o=Math.sin(i);_.uniforms.uRot.value.set(a,o);let s=I.current,c=F.current,l=Math.min(1,e*L.current);s.lerp(c,l),_.uniforms.uPointer.value.copy(s),R.render(t,n),A.current=requestAnimationFrame(V)};return A.current=requestAnimationFrame(V),()=>{A.current!==null&&cancelAnimationFrame(A.current),M.current?M.current.disconnect():window.removeEventListener(`resize`,B),m.dispose(),_.dispose(),R.dispose(),R.forceContextLoss(),R.domElement&&R.domElement.parentElement===e&&R.domElement.remove()}},[]),(0,g.useEffect)(()=>{let e=j.current,t=k.current;if(!e)return;N.current=n,P.current=x,e.uniforms.uSpeed.value=r,e.uniforms.uScale.value=S,e.uniforms.uFrequency.value=C,e.uniforms.uWarpStrength.value=w,e.uniforms.uMouseInfluence.value=T,e.uniforms.uParallax.value=E,e.uniforms.uNoise.value=D;let i=(m||[]).filter(Boolean).slice(0,v).map(e=>{let t=e.replace(`#`,``).trim(),n=t.length===3?[Number.parseInt(t[0]+t[0],16),Number.parseInt(t[1]+t[1],16),Number.parseInt(t[2]+t[2],16)]:[Number.parseInt(t.slice(0,2),16),Number.parseInt(t.slice(2,4),16),Number.parseInt(t.slice(4,6),16)];return new f(n[0]/255,n[1]/255,n[2]/255)});for(let t=0;t<v;t++){let n=e.uniforms.uColors.value[t];t<i.length?n.copy(i[t]):n.set(0,0,0)}e.uniforms.uColorCount.value=i.length,e.uniforms.uTransparent.value=+!!h,t&&t.setClearColor(0,+!h)},[n,x,r,S,C,w,T,E,D,m,h]),(0,g.useEffect)(()=>{let e=j.current,t=O.current;if(!e||!t)return;let n=e=>{let n=t.getBoundingClientRect(),r=(e.clientX-n.left)/(n.width||1)*2-1,i=-((e.clientY-n.top)/(n.height||1)*2-1);F.current.set(r,i)};return t.addEventListener(`pointermove`,n),()=>{t.removeEventListener(`pointermove`,n)}},[]),(0,_.jsx)(`div`,{ref:O,className:`color-bends-container ${e}`,style:t})}var g,_,v,y,b;function x(){return(x=e((()=>{g=t(n(),1),m(),_=r(),v=8,y=`
#define MAX_COLORS ${v}
uniform vec2 uCanvas;
uniform float uTime;
uniform float uSpeed;
uniform vec2 uRot;
uniform int uColorCount;
uniform vec3 uColors[MAX_COLORS];
uniform int uTransparent;
uniform float uScale;
uniform float uFrequency;
uniform float uWarpStrength;
uniform vec2 uPointer; // in NDC [-1,1]
uniform float uMouseInfluence;
uniform float uParallax;
uniform float uNoise;
varying vec2 vUv;

void main() {
  float t = uTime * uSpeed;
  vec2 p = vUv * 2.0 - 1.0;
  p += uPointer * uParallax * 0.1;
  vec2 rp = vec2(p.x * uRot.x - p.y * uRot.y, p.x * uRot.y + p.y * uRot.x);
  vec2 q = vec2(rp.x * (uCanvas.x / uCanvas.y), rp.y);
  q /= max(uScale, 0.0001);
  q /= 0.5 + 0.2 * dot(q, q);
  q += 0.2 * cos(t) - 7.56;
  vec2 toward = (uPointer - rp);
  q += toward * uMouseInfluence * 0.2;

    vec3 col = vec3(0.0);
    float a = 1.0;

    if (uColorCount > 0) {
      vec2 s = q;
      vec3 sumCol = vec3(0.0);
      float cover = 0.0;
      for (int i = 0; i < MAX_COLORS; ++i) {
            if (i >= uColorCount) break;
            s -= 0.01;
            vec2 r = sin(1.5 * (s.yx * uFrequency) + 2.0 * cos(s * uFrequency));
            float m0 = length(r + sin(5.0 * r.y * uFrequency - 3.0 * t + float(i)) / 4.0);
            float kBelow = clamp(uWarpStrength, 0.0, 1.0);
            float kMix = pow(kBelow, 0.3); // strong response across 0..1
            float gain = 1.0 + max(uWarpStrength - 1.0, 0.0); // allow >1 to amplify displacement
            vec2 disp = (r - s) * kBelow;
            vec2 warped = s + disp * gain;
            float m1 = length(warped + sin(5.0 * warped.y * uFrequency - 3.0 * t + float(i)) / 4.0);
            float m = mix(m0, m1, kMix);
            float w = 1.0 - exp(-6.0 / exp(6.0 * m));
            sumCol += uColors[i] * w;
            cover = max(cover, w);
      }
      col = clamp(sumCol, 0.0, 1.0);
      a = uTransparent > 0 ? cover : 1.0;
    } else {
        vec2 s = q;
        for (int k = 0; k < 3; ++k) {
            s -= 0.01;
            vec2 r = sin(1.5 * (s.yx * uFrequency) + 2.0 * cos(s * uFrequency));
            float m0 = length(r + sin(5.0 * r.y * uFrequency - 3.0 * t + float(k)) / 4.0);
            float kBelow = clamp(uWarpStrength, 0.0, 1.0);
            float kMix = pow(kBelow, 0.3);
            float gain = 1.0 + max(uWarpStrength - 1.0, 0.0);
            vec2 disp = (r - s) * kBelow;
            vec2 warped = s + disp * gain;
            float m1 = length(warped + sin(5.0 * warped.y * uFrequency - 3.0 * t + float(k)) / 4.0);
            float m = mix(m0, m1, kMix);
            col[k] = 1.0 - exp(-6.0 / exp(6.0 * m));
        }
        a = uTransparent > 0 ? max(max(col.r, col.g), col.b) : 1.0;
    }

    if (uNoise > 0.0001) {
      float n = fract(sin(dot(gl_FragCoord.xy + vec2(uTime), vec2(12.9898, 78.233))) * 43758.5453123);
      col += (n - 0.5) * uNoise;
      col = clamp(col, 0.0, 1.0);
    }

    vec3 rgb = (uTransparent > 0) ? col * a : col;
    gl_FragColor = vec4(rgb, a);
}
`,b=`
varying vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = vec4(position, 1.0);
}
`})))()}x();export{h as default};