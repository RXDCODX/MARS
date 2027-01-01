import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{at as i,l as a,tt as o,ut as s,v as c}from"./three.module-Ds0sCxVj.js";import{a as l,n as u,o as d,r as f,t as p}from"./react-three-fiber.esm-BBeAVX3b.js";import{a as m,c as h,f as g,i as _,l as v,o as y,r as b,s as ee}from"./build-R9yAX1BM.js";function x(e,t,n){return t in e?Object.defineProperty(e,t,{value:n,enumerable:!0,configurable:!0,writable:!0}):e[t]=n,e}function S(){return(S=e((()=>{s(),new i,new i})))()}function C(){return(C=e((()=>{S()})))()}function w(){return(w=e((()=>{S(),C()})))()}function T(e,t){if(!(e instanceof t))throw TypeError(`Cannot call a class as a function`)}function E(e){if(typeof e==`number`)e=Math.abs(e);else if(typeof e==`string`){var t=e;e=0;for(var n=0;n<t.length;n++)e=(e+(n+1)*(t.charCodeAt(n)%96))%2147483647}return e===0&&(e=311),e}function D(e){var t=E(e);return function(){var e=t*48271%2147483647;return t=e,e/2147483647}}var O,k,A,j,M,N,P;function F(){return(F=e((()=>{C(),O=function e(t,n,r){var i=this;T(this,e),x(this,`dot2`,function(e,t){return i.x*e+i.y*t}),x(this,`dot3`,function(e,t,n){return i.x*e+i.y*t+i.z*n}),this.x=t,this.y=n,this.z=r},k=[new O(1,1,0),new O(-1,1,0),new O(1,-1,0),new O(-1,-1,0),new O(1,0,1),new O(-1,0,1),new O(1,0,-1),new O(-1,0,-1),new O(0,1,1),new O(0,-1,1),new O(0,1,-1),new O(0,-1,-1)],A=[151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180],j=Array(512),M=Array(512),N=function(e){e>0&&e<1&&(e*=65536),e=Math.floor(e),e<256&&(e|=e<<8);for(var t=0;t<256;t++){var n=t&1?A[t]^e&255:A[t]^e>>8&255;j[t]=j[t+256]=n,M[t]=M[t+256]=k[n%12]}},N(0),.5*(Math.sqrt(3)-1),(3-Math.sqrt(3))/6,Math.PI*2,P=function e(t){var n=this;T(this,e),x(this,`seed`,0),x(this,`init`,function(e){n.seed=e,n.value=D(e)}),x(this,`value`,D(this.seed)),this.init(t)},new P(Math.random())})))()}function I(){return(I=e((()=>{S(),C()})))()}function L(){return(L=e((()=>{w(),F(),I(),C(),S()})))()}var R,z,B,V,H,U,W,G;function K(){return(K=e((()=>{R=r(),z=t(n(),1),s(),u(),g(),L(),B=(0,z.createContext)(null),V=e=>(e.getAttributes()&2)==2,H=(0,z.memo)((0,z.forwardRef)(({children:e,camera:t,scene:n,resolutionScale:r,enabled:i=!0,renderPriority:a=1,autoClear:o=!0,depthBuffer:s,enableNormalPass:u,stencilBuffer:f,multisampling:p=8,frameBufferType:g=c},x)=>{let{gl:S,scene:C,camera:w,size:T}=d(),E=n||C,D=t||w,[O,k,A]=(0,z.useMemo)(()=>{let e=new m(S,{depthBuffer:s,stencilBuffer:f,multisampling:p,frameBufferType:g});e.addPass(new v(E,D));let t=null,n=null;return u&&(n=new ee(E,D),n.enabled=!1,e.addPass(n),r!==void 0&&(t=new b({normalBuffer:n.texture,resolutionScale:r}),t.enabled=!1,e.addPass(t))),[e,n,t]},[D,S,s,f,p,g,E,u,r]);(0,z.useEffect)(()=>O?.setSize(T.width,T.height),[O,T]),l((e,t)=>{if(i){let e=S.autoClear;S.autoClear=o,f&&!o&&S.clearStencil(),O.render(t),S.autoClear=e}},i?a:0);let j=(0,z.useRef)(null);(0,z.useLayoutEffect)(()=>{let e=[],t=j.current.__r3f;if(t&&O){let n=t.children;for(let t=0;t<n.length;t++){let r=n[t].object;if(r instanceof _){let i=[r];if(!V(r)){let e=null;for(;(e=n[t+1]?.object)instanceof _&&!V(e);)i.push(e),t++}let a=new y(D,...i);e.push(a)}else r instanceof h&&e.push(r)}for(let t of e)O?.addPass(t);k&&(k.enabled=!0),A&&(A.enabled=!0)}return()=>{for(let t of e)O?.removePass(t);k&&(k.enabled=!1),A&&(A.enabled=!1)}},[O,e,D,k,A]),(0,z.useEffect)(()=>{let e=S.toneMapping;return S.toneMapping=0,()=>{S.toneMapping=e}},[S]);let M=(0,z.useMemo)(()=>({composer:O,normalPass:k,downSamplingPass:A,resolutionScale:r,camera:D,scene:E}),[O,k,A,r,D,E]);return(0,z.useImperativeHandle)(x,()=>O,[O]),(0,R.jsx)(B.Provider,{value:M,children:(0,R.jsx)(`group`,{ref:j,children:e})})})),U=0,W=new WeakMap,G=(e,t)=>function({blendFunction:n=t?.blendFunction,opacity:r=t?.opacity,...i}){let a=W.get(e);if(!a){let t=`@react-three/postprocessing/${e.name}-${U++}`;f({[t]:e}),W.set(e,a=t)}let o=d(e=>e.camera),s=z.useMemo(()=>[...t?.args??[],...i.args??[{...t,...i}]],[JSON.stringify(i)]);return(0,R.jsx)(a,{camera:o,"blendMode-blendFunction":n,"blendMode-opacity-value":r,...i,args:s})}})))()}function te({waveSpeed:e,waveFrequency:t,waveAmplitude:n,waveColor:r,colorNum:s,pixelSize:c,disableAnimation:u,enableMouseInteraction:f,mouseRadius:p}){let m=(0,q.useRef)(null),h=(0,q.useRef)(new i),{viewport:g,size:_,gl:v}=d(),y=(0,q.useRef)({time:new o(0),resolution:new o(new i(0,0)),waveSpeed:new o(e),waveFrequency:new o(t),waveAmplitude:new o(n),waveColor:new o(new a(...r)),mousePos:new o(new i(0,0)),enableMouseInteraction:new o(+!!f),mouseRadius:new o(p)});(0,q.useEffect)(()=>{let e=v.getPixelRatio(),t=Math.floor(_.width*e),n=Math.floor(_.height*e),r=y.current.resolution.value;(r.x!==t||r.y!==n)&&r.set(t,n)},[_,v]);let b=(0,q.useRef)([...r]);return l(({clock:i})=>{let a=y.current;u||(a.time.value=i.getElapsedTime()),a.waveSpeed.value!==e&&(a.waveSpeed.value=e),a.waveFrequency.value!==t&&(a.waveFrequency.value=t),a.waveAmplitude.value!==n&&(a.waveAmplitude.value=n),b.current.some((e,t)=>e!==r[t])&&(a.waveColor.value.set(...r),b.current=[...r]),a.enableMouseInteraction.value=+!!f,a.mouseRadius.value=p,f&&a.mousePos.value.copy(h.current)}),(0,J.jsxs)(J.Fragment,{children:[(0,J.jsxs)(`mesh`,{ref:m,scale:[g.width,g.height,1],children:[(0,J.jsx)(`planeGeometry`,{args:[1,1]}),(0,J.jsx)(`shaderMaterial`,{vertexShader:Y,fragmentShader:X,uniforms:y.current})]}),(0,J.jsx)(H,{children:(0,J.jsx)($,{colorNum:s,pixelSize:c})}),(0,J.jsxs)(`mesh`,{onPointerMove:e=>{if(!f)return;let t=v.domElement.getBoundingClientRect(),n=v.getPixelRatio();h.current.set((e.clientX-t.left)*n,(e.clientY-t.top)*n)},position:[0,0,.01],scale:[g.width,g.height,1],visible:!1,children:[(0,J.jsx)(`planeGeometry`,{args:[1,1]}),(0,J.jsx)(`meshBasicMaterial`,{transparent:!0,opacity:0})]})]})}function ne({waveSpeed:e=.05,waveFrequency:t=3,waveAmplitude:n=.3,waveColor:r=[.5,.5,.5],colorNum:i=4,pixelSize:a=2,disableAnimation:o=!1,enableMouseInteraction:s=!0,mouseRadius:c=1}){return(0,J.jsx)(p,{className:`dither-container`,camera:{position:[0,0,6]},dpr:1,gl:{antialias:!0,preserveDrawingBuffer:!0},children:(0,J.jsx)(te,{waveSpeed:e,waveFrequency:t,waveAmplitude:n,waveColor:r,colorNum:i,pixelSize:a,disableAnimation:o,enableMouseInteraction:s,mouseRadius:c})})}var q,J,Y,X,Z,Q,$;function re(){return(re=e((()=>{u(),K(),g(),q=n(),s(),J=r(),Y=`
precision highp float;
varying vec2 vUv;
void main() {
  vUv = uv;
  vec4 modelPosition = modelMatrix * vec4(position, 1.0);
  vec4 viewPosition = viewMatrix * modelPosition;
  gl_Position = projectionMatrix * viewPosition;
}
`,X=`
precision highp float;
uniform vec2 resolution;
uniform float time;
uniform float waveSpeed;
uniform float waveFrequency;
uniform float waveAmplitude;
uniform vec3 waveColor;
uniform vec2 mousePos;
uniform int enableMouseInteraction;
uniform float mouseRadius;

vec4 mod289(vec4 x) { return x - floor(x * (1.0/289.0)) * 289.0; }
vec4 permute(vec4 x) { return mod289(((x * 34.0) + 1.0) * x); }
vec4 taylorInvSqrt(vec4 r) { return 1.79284291400159 - 0.85373472095314 * r; }
vec2 fade(vec2 t) { return t*t*t*(t*(t*6.0-15.0)+10.0); }

float cnoise(vec2 P) {
  vec4 Pi = floor(P.xyxy) + vec4(0.0,0.0,1.0,1.0);
  vec4 Pf = fract(P.xyxy) - vec4(0.0,0.0,1.0,1.0);
  Pi = mod289(Pi);
  vec4 ix = Pi.xzxz;
  vec4 iy = Pi.yyww;
  vec4 fx = Pf.xzxz;
  vec4 fy = Pf.yyww;
  vec4 i = permute(permute(ix) + iy);
  vec4 gx = fract(i * (1.0/41.0)) * 2.0 - 1.0;
  vec4 gy = abs(gx) - 0.5;
  vec4 tx = floor(gx + 0.5);
  gx = gx - tx;
  vec2 g00 = vec2(gx.x, gy.x);
  vec2 g10 = vec2(gx.y, gy.y);
  vec2 g01 = vec2(gx.z, gy.z);
  vec2 g11 = vec2(gx.w, gy.w);
  vec4 norm = taylorInvSqrt(vec4(dot(g00,g00), dot(g01,g01), dot(g10,g10), dot(g11,g11)));
  g00 *= norm.x; g01 *= norm.y; g10 *= norm.z; g11 *= norm.w;
  float n00 = dot(g00, vec2(fx.x, fy.x));
  float n10 = dot(g10, vec2(fx.y, fy.y));
  float n01 = dot(g01, vec2(fx.z, fy.z));
  float n11 = dot(g11, vec2(fx.w, fy.w));
  vec2 fade_xy = fade(Pf.xy);
  vec2 n_x = mix(vec2(n00, n01), vec2(n10, n11), fade_xy.x);
  return 2.3 * mix(n_x.x, n_x.y, fade_xy.y);
}

const int OCTAVES = 4;
float fbm(vec2 p) {
  float value = 0.0;
  float amp = 1.0;
  float freq = waveFrequency;
  for (int i = 0; i < OCTAVES; i++) {
    value += amp * abs(cnoise(p));
    p *= freq;
    amp *= waveAmplitude;
  }
  return value;
}

float pattern(vec2 p) {
  vec2 p2 = p - time * waveSpeed;
  return fbm(p + fbm(p2)); 
}

void main() {
  vec2 uv = gl_FragCoord.xy / resolution.xy;
  uv -= 0.5;
  uv.x *= resolution.x / resolution.y;
  float f = pattern(uv);
  if (enableMouseInteraction == 1) {
    vec2 mouseNDC = (mousePos / resolution - 0.5) * vec2(1.0, -1.0);
    mouseNDC.x *= resolution.x / resolution.y;
    float dist = length(uv - mouseNDC);
    float effect = 1.0 - smoothstep(0.0, mouseRadius, dist);
    f -= 0.5 * effect;
  }
  vec3 col = mix(vec3(0.0), waveColor, f);
  gl_FragColor = vec4(col, 1.0);
}
`,Z=`
precision highp float;
uniform float colorNum;
uniform float pixelSize;
const float bayerMatrix8x8[64] = float[64](
  0.0/64.0, 48.0/64.0, 12.0/64.0, 60.0/64.0,  3.0/64.0, 51.0/64.0, 15.0/64.0, 63.0/64.0,
  32.0/64.0,16.0/64.0, 44.0/64.0, 28.0/64.0, 35.0/64.0,19.0/64.0, 47.0/64.0, 31.0/64.0,
  8.0/64.0, 56.0/64.0,  4.0/64.0, 52.0/64.0, 11.0/64.0,59.0/64.0,  7.0/64.0, 55.0/64.0,
  40.0/64.0,24.0/64.0, 36.0/64.0, 20.0/64.0, 43.0/64.0,27.0/64.0, 39.0/64.0, 23.0/64.0,
  2.0/64.0, 50.0/64.0, 14.0/64.0, 62.0/64.0,  1.0/64.0,49.0/64.0, 13.0/64.0, 61.0/64.0,
  34.0/64.0,18.0/64.0, 46.0/64.0, 30.0/64.0, 33.0/64.0,17.0/64.0, 45.0/64.0, 29.0/64.0,
  10.0/64.0,58.0/64.0,  6.0/64.0, 54.0/64.0,  9.0/64.0,57.0/64.0,  5.0/64.0, 53.0/64.0,
  42.0/64.0,26.0/64.0, 38.0/64.0, 22.0/64.0, 41.0/64.0,25.0/64.0, 37.0/64.0, 21.0/64.0
);

vec3 dither(vec2 uv, vec3 color) {
  vec2 scaledCoord = floor(uv * resolution / pixelSize);
  int x = int(mod(scaledCoord.x, 8.0));
  int y = int(mod(scaledCoord.y, 8.0));
  float threshold = bayerMatrix8x8[y * 8 + x] - 0.25;
  float step = 1.0 / (colorNum - 1.0);
  color += threshold * step;
  float bias = 0.2;
  color = clamp(color - bias, 0.0, 1.0);
  return floor(color * (colorNum - 1.0) + 0.5) / (colorNum - 1.0);
}

void mainImage(in vec4 inputColor, in vec2 uv, out vec4 outputColor) {
  vec2 normalizedPixelSize = pixelSize / resolution;
  vec2 uvPixel = normalizedPixelSize * floor(uv / normalizedPixelSize);
  vec4 color = texture2D(inputBuffer, uvPixel);
  color.rgb = dither(uv, color.rgb);
  outputColor = color;
}
`,Q=class extends _{uniforms;constructor(){let e=new Map([[`colorNum`,new o(4)],[`pixelSize`,new o(2)]]);super(`RetroEffect`,Z,{uniforms:e}),this.uniforms=e}set colorNum(e){this.uniforms.get(`colorNum`).value=e}get colorNum(){return this.uniforms.get(`colorNum`).value}set pixelSize(e){this.uniforms.get(`pixelSize`).value=e}get pixelSize(){return this.uniforms.get(`pixelSize`).value}},$=(0,q.forwardRef)((e,t)=>{let{colorNum:n,pixelSize:r}=e,i=G(Q);return(0,J.jsx)(i,{ref:t,colorNum:n,pixelSize:r})}),$.displayName=`RetroEffect`})))()}re();export{ne as default};