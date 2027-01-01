import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Triangle-BqXXcY-2.js";var f,p,m,h,g,_;function v(){return(v=e((()=>{o(),l(),i(),u(),f=t(n(),1),p=r(),m=8,h=e=>{let t=e.replace(`#`,``).padEnd(6,`0`);return[Number.parseInt(t.slice(0,2),16)/255,Number.parseInt(t.slice(2,4),16)/255,Number.parseInt(t.slice(4,6),16)/255]},g=e=>{let t=(e&&e.length>0?e:[`#FF9FFC`,`#5227FF`]).slice(0,m);for(t.length===1&&t.push(t[0]);t.length<m;)t.push(t[t.length-1]);let n=[];for(let e=0;e<m;e++)n.push(h(t[e]));return{arr:n,count:Math.max(2,Math.min(m,e?.length??2))}},_=({className:e,dpr:t,paused:n=!1,gradientColors:r,angle:i=0,noise:o=.3,blindCount:l=16,blindMinWidth:u=60,mouseDampening:m=.15,mirrorGradient:h=!1,spotlightRadius:_=.5,spotlightSoftness:v=1,spotlightOpacity:y=1,distortAmount:b=0,shineDirection:x=`left`,mixBlendMode:S=`lighten`})=>{let C=(0,f.useRef)(null),w=(0,f.useRef)(null),T=(0,f.useRef)(null),E=(0,f.useRef)(null),D=(0,f.useRef)(null),O=(0,f.useRef)(null),k=(0,f.useRef)([0,0]),A=(0,f.useRef)(0),j=(0,f.useRef)(!0);return(0,f.useEffect)(()=>{let e=C.current;if(!e)return;let f=new s({dpr:t??(typeof window>`u`?1:window.devicePixelRatio||1),alpha:!0,antialias:!0});O.current=f;let p=f.gl,S=p.canvas;S.style.width=`100%`,S.style.height=`100%`,S.style.display=`block`,e.append(S);let{arr:M,count:N}=g(r),P={iResolution:{value:[p.drawingBufferWidth,p.drawingBufferHeight,1]},iMouse:{value:[0,0]},iTime:{value:0},uAngle:{value:i*Math.PI/180},uNoise:{value:o},uBlindCount:{value:Math.max(1,l)},uSpotlightRadius:{value:_},uSpotlightSoftness:{value:v},uSpotlightOpacity:{value:y},uMirror:{value:+!!h},uDistort:{value:b},uShineFlip:{value:+(x===`right`)},uColor0:{value:M[0]},uColor1:{value:M[1]},uColor2:{value:M[2]},uColor3:{value:M[3]},uColor4:{value:M[4]},uColor5:{value:M[5]},uColor6:{value:M[6]},uColor7:{value:M[7]},uColorCount:{value:N}},F=new a(p,{vertex:`
attribute vec2 position;
attribute vec2 uv;
varying vec2 vUv;

void main() {
  vUv = uv;
  gl_Position = vec4(position, 0.0, 1.0);
}
`,fragment:`
#ifdef GL_ES
precision mediump float;
#endif

uniform vec3  iResolution;
uniform vec2  iMouse;
uniform float iTime;

uniform float uAngle;
uniform float uNoise;
uniform float uBlindCount;
uniform float uSpotlightRadius;
uniform float uSpotlightSoftness;
uniform float uSpotlightOpacity;
uniform float uMirror;
uniform float uDistort;
uniform float uShineFlip;
uniform vec3  uColor0;
uniform vec3  uColor1;
uniform vec3  uColor2;
uniform vec3  uColor3;
uniform vec3  uColor4;
uniform vec3  uColor5;
uniform vec3  uColor6;
uniform vec3  uColor7;
uniform int   uColorCount;

varying vec2 vUv;

float rand(vec2 co){
  return fract(sin(dot(co, vec2(12.9898,78.233))) * 43758.5453);
}

vec2 rotate2D(vec2 p, float a){
  float c = cos(a);
  float s = sin(a);
  return mat2(c, -s, s, c) * p;
}

vec3 getGradientColor(float t){
  float tt = clamp(t, 0.0, 1.0);
  int count = uColorCount;
  if (count < 2) count = 2;
  float scaled = tt * float(count - 1);
  float seg = floor(scaled);
  float f = fract(scaled);

  if (seg < 1.0) return mix(uColor0, uColor1, f);
  if (seg < 2.0 && count > 2) return mix(uColor1, uColor2, f);
  if (seg < 3.0 && count > 3) return mix(uColor2, uColor3, f);
  if (seg < 4.0 && count > 4) return mix(uColor3, uColor4, f);
  if (seg < 5.0 && count > 5) return mix(uColor4, uColor5, f);
  if (seg < 6.0 && count > 6) return mix(uColor5, uColor6, f);
  if (seg < 7.0 && count > 7) return mix(uColor6, uColor7, f);
  if (count > 7) return uColor7;
  if (count > 6) return uColor6;
  if (count > 5) return uColor5;
  if (count > 4) return uColor4;
  if (count > 3) return uColor3;
  if (count > 2) return uColor2;
  return uColor1;
}

void mainImage( out vec4 fragColor, in vec2 fragCoord )
{
    vec2 uv0 = fragCoord.xy / iResolution.xy;

    float aspect = iResolution.x / iResolution.y;
    vec2 p = uv0 * 2.0 - 1.0;
    p.x *= aspect;
    vec2 pr = rotate2D(p, uAngle);
    pr.x /= aspect;
    vec2 uv = pr * 0.5 + 0.5;

    vec2 uvMod = uv;
    if (uDistort > 0.0) {
      float a = uvMod.y * 6.0;
      float b = uvMod.x * 6.0;
      float w = 0.01 * uDistort;
      uvMod.x += sin(a) * w;
      uvMod.y += cos(b) * w;
    }
    float t = uvMod.x;
    if (uMirror > 0.5) {
      t = 1.0 - abs(1.0 - 2.0 * fract(t));
    }
    vec3 base = getGradientColor(t);

    vec2 offset = vec2(iMouse.x/iResolution.x, iMouse.y/iResolution.y);
  float d = length(uv0 - offset);
  float r = max(uSpotlightRadius, 1e-4);
  float dn = d / r;
  float spot = (1.0 - 2.0 * pow(dn, uSpotlightSoftness)) * uSpotlightOpacity;
  vec3 cir = vec3(spot);
  float stripe = fract(uvMod.x * max(uBlindCount, 1.0));
  if (uShineFlip > 0.5) stripe = 1.0 - stripe;
    vec3 ran = vec3(stripe);

    vec3 col = cir + base - ran;
    col += (rand(gl_FragCoord.xy + iTime) - 0.5) * uNoise;

    fragColor = vec4(col, 1.0);
}

void main() {
    vec4 color;
    mainImage(color, vUv * iResolution.xy);
    gl_FragColor = color;
}
`,uniforms:P});T.current=F;let I=new d(p);D.current=I;let L=new c(p,{geometry:I,program:F});E.current=L;let R=()=>{let t=e.getBoundingClientRect();if(f.setSize(t.width,t.height),P.iResolution.value=[p.drawingBufferWidth,p.drawingBufferHeight,1],u&&u>0){let e=Math.max(1,Math.floor(t.width/u)),n=l?Math.min(l,e):e;P.uBlindCount.value=Math.max(1,n)}else P.uBlindCount.value=Math.max(1,l);if(j.current){j.current=!1;let e=p.drawingBufferWidth/2,t=p.drawingBufferHeight/2;P.iMouse.value=[e,t],k.current=[e,t]}};R();let z=new ResizeObserver(R);z.observe(e);let B=e=>{let t=S.getBoundingClientRect(),n=f.dpr||1,r=(e.clientX-t.left)*n,i=(t.height-(e.clientY-t.top))*n;k.current=[r,i],m<=0&&(P.iMouse.value=[r,i])};S.addEventListener(`pointermove`,B);let V=e=>{if(w.current=requestAnimationFrame(V),P.iTime.value=e*.001,m>0){A.current||=e;let t=(e-A.current)/1e3;A.current=e;let n=Math.max(1e-4,m),r=1-Math.exp(-t/n);r>1&&(r=1);let i=k.current,a=P.iMouse.value;a[0]+=(i[0]-a[0])*r,a[1]+=(i[1]-a[1])*r}else A.current=e;if(!n&&T.current&&E.current)try{f.render({scene:E.current})}catch(e){console.error(e)}};return w.current=requestAnimationFrame(V),()=>{w.current&&cancelAnimationFrame(w.current),S.removeEventListener(`pointermove`,B),z.disconnect(),S.parentElement===e&&S.remove();let t=(e,t)=>{e&&typeof e[t]==`function`&&e[t].call(e)};t(T.current,`remove`),t(D.current,`remove`),t(E.current,`remove`),t(O.current,`destroy`),T.current=null,D.current=null,E.current=null,O.current=null}},[t,n,r,i,o,l,u,m,h,_,v,y,b,x]),(0,p.jsx)(`div`,{ref:C,className:`gradient-blinds-container ${e}`,style:{...S&&{mixBlendMode:S}}})}})))()}v();export{_ as default};