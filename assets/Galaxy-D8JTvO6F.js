import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Color-Cf0iwNvj.js";import{n as d,t as f}from"./Triangle-BqXXcY-2.js";function p({focal:e=[.5,.5],rotation:t=[1,0],starSpeed:n=.5,density:r=1,hueShift:a=140,disableAnimation:c=!1,speed:l=1,mouseInteraction:d=!0,glowIntensity:p=.3,saturation:v=0,mouseRepulsion:y=!0,repulsionStrength:b=2,twinkleIntensity:x=.3,rotationSpeed:S=.1,autoCenterRepulsion:C=0,transparent:w=!0,...T}){let E=(0,m.useRef)(null),D=(0,m.useRef)({x:.5,y:.5}),O=(0,m.useRef)({x:.5,y:.5}),k=(0,m.useRef)(0),A=(0,m.useRef)(0);return(0,m.useEffect)(()=>{if(!E.current)return;let m=E.current,h=new o({alpha:w,premultipliedAlpha:!1}),T=h.gl;w?(T.enable(T.BLEND),T.blendFunc(T.SRC_ALPHA,T.ONE_MINUS_SRC_ALPHA),T.clearColor(0,0,0,0)):T.clearColor(0,0,0,1);let j;function M(){h.setSize(m.offsetWidth*1,m.offsetHeight*1),j&&(j.uniforms.uResolution.value=new u(T.canvas.width,T.canvas.height,T.canvas.width/T.canvas.height))}window.addEventListener(`resize`,M,{capture:!1}),M();let N=new f(T);j=new i(T,{vertex:g,fragment:_,uniforms:{uTime:{value:0},uResolution:{value:new u(T.canvas.width,T.canvas.height,T.canvas.width/T.canvas.height)},uFocal:{value:new Float32Array(e)},uRotation:{value:new Float32Array(t)},uStarSpeed:{value:n},uDensity:{value:r},uHueShift:{value:a},uSpeed:{value:l},uMouse:{value:new Float32Array([O.current.x,O.current.y])},uGlowIntensity:{value:p},uSaturation:{value:v},uMouseRepulsion:{value:y},uTwinkleIntensity:{value:x},uRotationSpeed:{value:S},uRepulsionStrength:{value:b},uMouseActiveFactor:{value:0},uAutoCenterRepulsion:{value:C},uTransparent:{value:w}}});let P=new s(T,{geometry:N,program:j}),F;function I(e){F=requestAnimationFrame(I),c||(j.uniforms.uTime.value=e*.001,j.uniforms.uStarSpeed.value=e*.001*n/10);let t=.05;O.current.x+=(D.current.x-O.current.x)*t,O.current.y+=(D.current.y-O.current.y)*t,A.current+=(k.current-A.current)*t,j.uniforms.uMouse.value[0]=O.current.x,j.uniforms.uMouse.value[1]=O.current.y,j.uniforms.uMouseActiveFactor.value=A.current,h.render({scene:P})}F=requestAnimationFrame(I),m.append(T.canvas);function L(e){let t=m.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height;D.current={x:n,y:r},k.current=1}function R(){k.current=0}return d&&(m.addEventListener(`mousemove`,L),m.addEventListener(`mouseleave`,R)),()=>{cancelAnimationFrame(F),window.removeEventListener(`resize`,M),d&&(m.removeEventListener(`mousemove`,L),m.removeEventListener(`mouseleave`,R)),T.canvas.remove(),T.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c,l,d,p,v,y,x,S,b,C,w]),(0,h.jsx)(`div`,{ref:E,className:`galaxy-container`,...T})}var m,h,g,_;function v(){return(v=e((()=>{l(),a(),c(),r(),d(),m=t(),h=n(),g=`
attribute vec2 uv;
attribute vec2 position;

varying vec2 vUv;

void main() {
  vUv = uv;
  gl_Position = vec4(position, 0, 1);
}
`,_=`
precision highp float;

uniform float uTime;
uniform vec3 uResolution;
uniform vec2 uFocal;
uniform vec2 uRotation;
uniform float uStarSpeed;
uniform float uDensity;
uniform float uHueShift;
uniform float uSpeed;
uniform vec2 uMouse;
uniform float uGlowIntensity;
uniform float uSaturation;
uniform bool uMouseRepulsion;
uniform float uTwinkleIntensity;
uniform float uRotationSpeed;
uniform float uRepulsionStrength;
uniform float uMouseActiveFactor;
uniform float uAutoCenterRepulsion;
uniform bool uTransparent;

varying vec2 vUv;

#define NUM_LAYER 4.0
#define STAR_COLOR_CUTOFF 0.2
#define MAT45 mat2(0.7071, -0.7071, 0.7071, 0.7071)
#define PERIOD 3.0

float Hash21(vec2 p) {
  p = fract(p * vec2(123.34, 456.21));
  p += dot(p, p + 45.32);
  return fract(p.x * p.y);
}

float tri(float x) {
  return abs(fract(x) * 2.0 - 1.0);
}

float tris(float x) {
  float t = fract(x);
  return 1.0 - smoothstep(0.0, 1.0, abs(2.0 * t - 1.0));
}

float trisn(float x) {
  float t = fract(x);
  return 2.0 * (1.0 - smoothstep(0.0, 1.0, abs(2.0 * t - 1.0))) - 1.0;
}

vec3 hsv2rgb(vec3 c) {
  vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
  vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
  return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

float Star(vec2 uv, float flare) {
  float d = length(uv);
  float m = (0.05 * uGlowIntensity) / d;
  float rays = smoothstep(0.0, 1.0, 1.0 - abs(uv.x * uv.y * 1000.0));
  m += rays * flare * uGlowIntensity;
  uv *= MAT45;
  rays = smoothstep(0.0, 1.0, 1.0 - abs(uv.x * uv.y * 1000.0));
  m += rays * 0.3 * flare * uGlowIntensity;
  m *= smoothstep(1.0, 0.2, d);
  return m;
}

vec3 StarLayer(vec2 uv) {
  vec3 col = vec3(0.0);

  vec2 gv = fract(uv) - 0.5; 
  vec2 id = floor(uv);

  for (int y = -1; y <= 1; y++) {
    for (int x = -1; x <= 1; x++) {
      vec2 offset = vec2(float(x), float(y));
      vec2 si = id + vec2(float(x), float(y));
      float seed = Hash21(si);
      float size = fract(seed * 345.32);
      float glossLocal = tri(uStarSpeed / (PERIOD * seed + 1.0));
      float flareSize = smoothstep(0.9, 1.0, size) * glossLocal;

      float red = smoothstep(STAR_COLOR_CUTOFF, 1.0, Hash21(si + 1.0)) + STAR_COLOR_CUTOFF;
      float blu = smoothstep(STAR_COLOR_CUTOFF, 1.0, Hash21(si + 3.0)) + STAR_COLOR_CUTOFF;
      float grn = min(red, blu) * seed;
      vec3 base = vec3(red, grn, blu);
      
      float hue = atan(base.g - base.r, base.b - base.r) / (2.0 * 3.14159) + 0.5;
      hue = fract(hue + uHueShift / 360.0);
      float sat = length(base - vec3(dot(base, vec3(0.299, 0.587, 0.114)))) * uSaturation;
      float val = max(max(base.r, base.g), base.b);
      base = hsv2rgb(vec3(hue, sat, val));

      vec2 pad = vec2(tris(seed * 34.0 + uTime * uSpeed / 10.0), tris(seed * 38.0 + uTime * uSpeed / 30.0)) - 0.5;

      float star = Star(gv - offset - pad, flareSize);
      vec3 color = base;

      float twinkle = trisn(uTime * uSpeed + seed * 6.2831) * 0.5 + 1.0;
      twinkle = mix(1.0, twinkle, uTwinkleIntensity);
      star *= twinkle;
      
      col += star * size * color;
    }
  }

  return col;
}

void main() {
  vec2 focalPx = uFocal * uResolution.xy;
  vec2 uv = (vUv * uResolution.xy - focalPx) / uResolution.y;

  vec2 mouseNorm = uMouse - vec2(0.5);
  
  if (uAutoCenterRepulsion > 0.0) {
    vec2 centerUV = vec2(0.0, 0.0);
    float centerDist = length(uv - centerUV);
    vec2 repulsion = normalize(uv - centerUV) * (uAutoCenterRepulsion / (centerDist + 0.1));
    uv += repulsion * 0.05;
  } else if (uMouseRepulsion) {
    vec2 mousePosUV = (uMouse * uResolution.xy - focalPx) / uResolution.y;
    float mouseDist = length(uv - mousePosUV);
    vec2 repulsion = normalize(uv - mousePosUV) * (uRepulsionStrength / (mouseDist + 0.1));
    uv += repulsion * 0.05 * uMouseActiveFactor;
  } else {
    vec2 mouseOffset = mouseNorm * 0.1 * uMouseActiveFactor;
    uv += mouseOffset;
  }

  float autoRotAngle = uTime * uRotationSpeed;
  mat2 autoRot = mat2(cos(autoRotAngle), -sin(autoRotAngle), sin(autoRotAngle), cos(autoRotAngle));
  uv = autoRot * uv;

  uv = mat2(uRotation.x, -uRotation.y, uRotation.y, uRotation.x) * uv;

  vec3 col = vec3(0.0);

  for (float i = 0.0; i < 1.0; i += 1.0 / NUM_LAYER) {
    float depth = fract(i + uStarSpeed * uSpeed);
    float scale = mix(20.0 * uDensity, 0.5 * uDensity, depth);
    float fade = depth * smoothstep(1.0, 0.9, depth);
    col += StarLayer(uv * scale + i * 453.32) * fade;
  }

  if (uTransparent) {
    float alpha = length(col);
    alpha = smoothstep(0.0, 0.3, alpha);
    alpha = min(alpha, 1.0);
    gl_FragColor = vec4(col, alpha);
  } else {
    gl_FragColor = vec4(col, 1.0);
  }
}
`})))()}v();export{p as default};