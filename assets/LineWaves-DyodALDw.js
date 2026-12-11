import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";function d(e){let t=e.replace(`#`,``);return[Number.parseInt(t.slice(0,2),16)/255,Number.parseInt(t.slice(2,4),16)/255,Number.parseInt(t.slice(4,6),16)/255]}function f({speed:e=.3,innerLineCount:t=32,outerLineCount:n=36,warpIntensity:r=1,rotation:a=-45,edgeFadeWidth:c=0,colorCycleSpeed:l=1,brightness:f=.2,color1:_=`#ffffff`,color2:v=`#ffffff`,color3:y=`#ffffff`,enableMouseInteraction:b=!0,mouseInfluence:x=2}){let S=(0,p.useRef)(null);return(0,p.useEffect)(()=>{if(!S.current)return;let p=S.current,m=new o({alpha:!0,premultipliedAlpha:!1}),C=m.gl;C.clearColor(0,0,0,0);let w,T=[.5,.5],E=[.5,.5];function D(e){let t=C.canvas.getBoundingClientRect();E=[(e.clientX-t.left)/t.width,1-(e.clientY-t.top)/t.height]}function O(){E=[.5,.5]}function k(){m.setSize(p.offsetWidth,p.offsetHeight),w&&(w.uniforms.uResolution.value=[C.canvas.width,C.canvas.height,C.canvas.width/C.canvas.height])}window.addEventListener(`resize`,k),k();let A=new u(C),j=a*Math.PI/180;w=new i(C,{vertex:h,fragment:g,uniforms:{uTime:{value:0},uResolution:{value:[C.canvas.width,C.canvas.height,C.canvas.width/C.canvas.height]},uSpeed:{value:e},uInnerLines:{value:t},uOuterLines:{value:n},uWarpIntensity:{value:r},uRotation:{value:j},uEdgeFadeWidth:{value:c},uColorCycleSpeed:{value:l},uBrightness:{value:f},uColor1:{value:d(_)},uColor2:{value:d(v)},uColor3:{value:d(y)},uMouse:{value:new Float32Array([.5,.5])},uMouseInfluence:{value:x},uEnableMouse:{value:b}}});let M=new s(C,{geometry:A,program:w});p.append(C.canvas),b&&(C.canvas.addEventListener(`mousemove`,D),C.canvas.addEventListener(`mouseleave`,O));let N;function P(e){N=requestAnimationFrame(P),w.uniforms.uTime.value=e*.001,b?(T[0]+=.05*(E[0]-T[0]),T[1]+=.05*(E[1]-T[1]),w.uniforms.uMouse.value[0]=T[0],w.uniforms.uMouse.value[1]=T[1]):(w.uniforms.uMouse.value[0]=.5,w.uniforms.uMouse.value[1]=.5),m.render({scene:M})}return N=requestAnimationFrame(P),()=>{cancelAnimationFrame(N),window.removeEventListener(`resize`,k),b&&(C.canvas.removeEventListener(`mousemove`,D),C.canvas.removeEventListener(`mouseleave`,O)),C.canvas.remove(),C.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c,l,f,_,v,y,b,x]),(0,m.jsx)(`div`,{ref:S,className:`line-waves-container`})}var p,m,h,g;function _(){return(_=e((()=>{a(),c(),r(),l(),p=t(),m=n(),h=`
attribute vec2 uv;
attribute vec2 position;
varying vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = vec4(position, 0, 1);
}
`,g=`
precision highp float;

uniform float uTime;
uniform vec3 uResolution;
uniform float uSpeed;
uniform float uInnerLines;
uniform float uOuterLines;
uniform float uWarpIntensity;
uniform float uRotation;
uniform float uEdgeFadeWidth;
uniform float uColorCycleSpeed;
uniform float uBrightness;
uniform vec3 uColor1;
uniform vec3 uColor2;
uniform vec3 uColor3;
uniform vec2 uMouse;
uniform float uMouseInfluence;
uniform bool uEnableMouse;

#define HALF_PI 1.5707963

float hashF(float n) {
  return fract(sin(n * 127.1) * 43758.5453123);
}

float smoothNoise(float x) {
  float i = floor(x);
  float f = fract(x);
  float u = f * f * (3.0 - 2.0 * f);
  return mix(hashF(i), hashF(i + 1.0), u);
}

float displaceA(float coord, float t) {
  float result = sin(coord * 2.123) * 0.2;
  result += sin(coord * 3.234 + t * 4.345) * 0.1;
  result += sin(coord * 0.589 + t * 0.934) * 0.5;
  return result;
}

float displaceB(float coord, float t) {
  float result = sin(coord * 1.345) * 0.3;
  result += sin(coord * 2.734 + t * 3.345) * 0.2;
  result += sin(coord * 0.189 + t * 0.934) * 0.3;
  return result;
}

vec2 rotate2D(vec2 p, float angle) {
  float c = cos(angle);
  float s = sin(angle);
  return vec2(p.x * c - p.y * s, p.x * s + p.y * c);
}

void main() {
  vec2 coords = gl_FragCoord.xy / uResolution.xy;
  coords = coords * 2.0 - 1.0;
  coords = rotate2D(coords, uRotation);

  float halfT = uTime * uSpeed * 0.5;
  float fullT = uTime * uSpeed;

  float mouseWarp = 0.0;
  if (uEnableMouse) {
    vec2 mPos = rotate2D(uMouse * 2.0 - 1.0, uRotation);
    float mDist = length(coords - mPos);
    mouseWarp = uMouseInfluence * exp(-mDist * mDist * 4.0);
  }

  float warpAx = coords.x + displaceA(coords.y, halfT) * uWarpIntensity + mouseWarp;
  float warpAy = coords.y - displaceA(coords.x * cos(fullT) * 1.235, halfT) * uWarpIntensity;
  float warpBx = coords.x + displaceB(coords.y, halfT) * uWarpIntensity + mouseWarp;
  float warpBy = coords.y - displaceB(coords.x * sin(fullT) * 1.235, halfT) * uWarpIntensity;

  vec2 fieldA = vec2(warpAx, warpAy);
  vec2 fieldB = vec2(warpBx, warpBy);
  vec2 blended = mix(fieldA, fieldB, mix(fieldA, fieldB, 0.5));

  float fadeTop = smoothstep(uEdgeFadeWidth, uEdgeFadeWidth + 0.4, blended.y);
  float fadeBottom = smoothstep(-uEdgeFadeWidth, -(uEdgeFadeWidth + 0.4), blended.y);
  float vMask = 1.0 - max(fadeTop, fadeBottom);

  float tileCount = mix(uOuterLines, uInnerLines, vMask);
  float scaledY = blended.y * tileCount;
  float nY = smoothNoise(abs(scaledY));

  float ridge = pow(
    step(abs(nY - blended.x) * 2.0, HALF_PI) * cos(2.0 * (nY - blended.x)),
    5.0
  );

  float lines = 0.0;
  for (float i = 1.0; i < 3.0; i += 1.0) {
    lines += pow(max(fract(scaledY), fract(-scaledY)), i * 2.0);
  }

  float pattern = vMask * lines;

  float cycleT = fullT * uColorCycleSpeed;
  float rChannel = (pattern + lines * ridge) * (cos(blended.y + cycleT * 0.234) * 0.5 + 1.0);
  float gChannel = (pattern + vMask * ridge) * (sin(blended.x + cycleT * 1.745) * 0.5 + 1.0);
  float bChannel = (pattern + lines * ridge) * (cos(blended.x + cycleT * 0.534) * 0.5 + 1.0);

  vec3 col = (rChannel * uColor1 + gChannel * uColor2 + bChannel * uColor3) * uBrightness;
  float alpha = clamp(length(col), 0.0, 1.0);

  gl_FragColor = vec4(col, alpha);
}
`})))()}_();export{f as default};