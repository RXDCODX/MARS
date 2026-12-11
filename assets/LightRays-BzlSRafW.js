import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";var d,f,p,m,h,g;function _(){return(_=e((()=>{a(),c(),r(),l(),d=t(),f=n(),p=`#ffffff`,m=e=>{let t=/^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(e);return t?[Number.parseInt(t[1],16)/255,Number.parseInt(t[2],16)/255,Number.parseInt(t[3],16)/255]:[1,1,1]},h=(e,t,n)=>{switch(e){case`top-left`:return{anchor:[0,-.2*n],dir:[0,1]};case`top-right`:return{anchor:[t,-.2*n],dir:[0,1]};case`left`:return{anchor:[-.2*t,.5*n],dir:[1,0]};case`right`:return{anchor:[1.2*t,.5*n],dir:[-1,0]};case`bottom-left`:return{anchor:[0,1.2*n],dir:[0,-1]};case`bottom-center`:return{anchor:[.5*t,1.2*n],dir:[0,-1]};case`bottom-right`:return{anchor:[t,1.2*n],dir:[0,-1]};default:return{anchor:[.5*t,-.2*n],dir:[0,1]}}},g=({raysOrigin:e=`top-center`,raysColor:t=p,raysSpeed:n=1,lightSpread:r=1,rayLength:a=2,pulsating:c=!1,fadeDistance:l=1,saturation:g=1,followMouse:_=!0,mouseInfluence:v=.1,noiseAmount:y=0,distortion:b=0,className:x=``})=>{let S=(0,d.useRef)(null),C=(0,d.useRef)(null),w=(0,d.useRef)(null),T=(0,d.useRef)({x:.5,y:.5}),E=(0,d.useRef)({x:.5,y:.5}),D=(0,d.useRef)(null),O=(0,d.useRef)(null),k=(0,d.useRef)(null),[A,j]=(0,d.useState)(!1),M=(0,d.useRef)(null);return(0,d.useEffect)(()=>{if(S.current)return M.current=new IntersectionObserver(e=>{let t=e[0];j(t.isIntersecting)},{threshold:.1}),M.current.observe(S.current),()=>{M.current&&=(M.current.disconnect(),null)}},[]),(0,d.useEffect)(()=>!A||!S.current?void 0:(k.current&&=(k.current(),null),(async()=>{if(!S.current||(await new Promise(e=>setTimeout(e,10)),!S.current))return;let d=new o({dpr:Math.min(window.devicePixelRatio,2),alpha:!0});w.current=d;let f=d.gl;f.canvas.style.width=`100%`,f.canvas.style.height=`100%`,S.current.replaceChildren(),S.current.append(f.canvas);let p={iTime:{value:0},iResolution:{value:[1,1]},rayPos:{value:[0,0]},rayDir:{value:[0,1]},raysColor:{value:m(t)},raysSpeed:{value:n},lightSpread:{value:r},rayLength:{value:a},pulsating:{value:+!!c},fadeDistance:{value:l},saturation:{value:g},mousePos:{value:[.5,.5]},mouseInfluence:{value:v},noiseAmount:{value:y},distortion:{value:b}};C.current=p;let x=new u(f),A=new i(f,{vertex:`
attribute vec2 position;
varying vec2 vUv;
void main() {
  vUv = position * 0.5 + 0.5;
  gl_Position = vec4(position, 0.0, 1.0);
}`,fragment:`precision highp float;

uniform float iTime;
uniform vec2  iResolution;

uniform vec2  rayPos;
uniform vec2  rayDir;
uniform vec3  raysColor;
uniform float raysSpeed;
uniform float lightSpread;
uniform float rayLength;
uniform float pulsating;
uniform float fadeDistance;
uniform float saturation;
uniform vec2  mousePos;
uniform float mouseInfluence;
uniform float noiseAmount;
uniform float distortion;

varying vec2 vUv;

float noise(vec2 st) {
  return fract(sin(dot(st.xy, vec2(12.9898,78.233))) * 43758.5453123);
}

float rayStrength(vec2 raySource, vec2 rayRefDirection, vec2 coord,
                  float seedA, float seedB, float speed) {
  vec2 sourceToCoord = coord - raySource;
  vec2 dirNorm = normalize(sourceToCoord);
  float cosAngle = dot(dirNorm, rayRefDirection);

  float distortedAngle = cosAngle + distortion * sin(iTime * 2.0 + length(sourceToCoord) * 0.01) * 0.2;
  
  float spreadFactor = pow(max(distortedAngle, 0.0), 1.0 / max(lightSpread, 0.001));

  float distance = length(sourceToCoord);
  float maxDistance = iResolution.x * rayLength;
  float lengthFalloff = clamp((maxDistance - distance) / maxDistance, 0.0, 1.0);
  
  float fadeFalloff = clamp((iResolution.x * fadeDistance - distance) / (iResolution.x * fadeDistance), 0.5, 1.0);
  float pulse = pulsating > 0.5 ? (0.8 + 0.2 * sin(iTime * speed * 3.0)) : 1.0;

  float baseStrength = clamp(
    (0.45 + 0.15 * sin(distortedAngle * seedA + iTime * speed)) +
    (0.3 + 0.2 * cos(-distortedAngle * seedB + iTime * speed)),
    0.0, 1.0
  );

  return baseStrength * lengthFalloff * fadeFalloff * spreadFactor * pulse;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
  vec2 coord = vec2(fragCoord.x, iResolution.y - fragCoord.y);
  
  vec2 finalRayDir = rayDir;
  if (mouseInfluence > 0.0) {
    vec2 mouseScreenPos = mousePos * iResolution.xy;
    vec2 mouseDirection = normalize(mouseScreenPos - rayPos);
    finalRayDir = normalize(mix(rayDir, mouseDirection, mouseInfluence));
  }

  vec4 rays1 = vec4(1.0) *
               rayStrength(rayPos, finalRayDir, coord, 36.2214, 21.11349,
                           1.5 * raysSpeed);
  vec4 rays2 = vec4(1.0) *
               rayStrength(rayPos, finalRayDir, coord, 22.3991, 18.0234,
                           1.1 * raysSpeed);

  fragColor = rays1 * 0.5 + rays2 * 0.4;

  if (noiseAmount > 0.0) {
    float n = noise(coord * 0.01 + iTime * 0.1);
    fragColor.rgb *= (1.0 - noiseAmount + noiseAmount * n);
  }

  float brightness = 1.0 - (coord.y / iResolution.y);
  fragColor.x *= 0.1 + brightness * 0.8;
  fragColor.y *= 0.3 + brightness * 0.6;
  fragColor.z *= 0.5 + brightness * 0.5;

  if (saturation != 1.0) {
    float gray = dot(fragColor.rgb, vec3(0.299, 0.587, 0.114));
    fragColor.rgb = mix(vec3(gray), fragColor.rgb, saturation);
  }

  fragColor.rgb *= raysColor;
}

void main() {
  vec4 color;
  mainImage(color, gl_FragCoord.xy);
  gl_FragColor  = color;
}`,uniforms:p}),j=new s(f,{geometry:x,program:A});O.current=j;let M=()=>{if(!S.current||!d)return;d.dpr=Math.min(window.devicePixelRatio,2);let{clientWidth:t,clientHeight:n}=S.current;d.setSize(t,n);let r=d.dpr,i=t*r,a=n*r;p.iResolution.value=[i,a];let{anchor:o,dir:s}=h(e,i,a);p.rayPos.value=o,p.rayDir.value=s},N=e=>{if(!(!w.current||!C.current||!O.current)){if(p.iTime.value=e*.001,_&&v>0){let e=.92;E.current.x=E.current.x*e+T.current.x*.07999999999999996,E.current.y=E.current.y*e+T.current.y*.07999999999999996,p.mousePos.value=[E.current.x,E.current.y]}try{d.render({scene:j}),D.current=requestAnimationFrame(N)}catch(e){console.warn(`WebGL rendering error:`,e);return}}};window.addEventListener(`resize`,M),M(),D.current=requestAnimationFrame(N),k.current=()=>{if(D.current&&=(cancelAnimationFrame(D.current),null),window.removeEventListener(`resize`,M),d)try{let e=d.gl.canvas,t=d.gl.getExtension(`WEBGL_lose_context`);t&&t.loseContext(),e&&e.parentNode&&e.remove()}catch(e){console.warn(`Error during WebGL cleanup:`,e)}w.current=null,C.current=null,O.current=null}})(),()=>{k.current&&=(k.current(),null)}),[A,e,t,n,r,a,c,l,g,_,v,y,b]),(0,d.useEffect)(()=>{if(!C.current||!S.current||!w.current)return;let i=C.current,o=w.current;i.raysColor.value=m(t),i.raysSpeed.value=n,i.lightSpread.value=r,i.rayLength.value=a,i.pulsating.value=+!!c,i.fadeDistance.value=l,i.saturation.value=g,i.mouseInfluence.value=v,i.noiseAmount.value=y,i.distortion.value=b;let{clientWidth:s,clientHeight:u}=S.current,d=o.dpr,{anchor:f,dir:p}=h(e,s*d,u*d);i.rayPos.value=f,i.rayDir.value=p},[t,n,r,e,a,c,l,g,v,y,b]),(0,d.useEffect)(()=>{let e=e=>{if(!S.current||!w.current)return;let t=S.current.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=(e.clientY-t.top)/t.height;T.current={x:n,y:r}};if(_)return globalThis.addEventListener(`mousemove`,e),()=>globalThis.removeEventListener(`mousemove`,e)},[_]),(0,f.jsx)(`div`,{ref:S,className:`light-rays-container ${x}`.trim()})}})))()}_();export{g as default};