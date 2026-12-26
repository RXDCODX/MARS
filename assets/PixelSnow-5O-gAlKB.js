import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{A as r,L as i,V as a,X as o,at as s,l as c,lt as l,ot as u,q as d,ut as f}from"./three.module-Ds0sCxVj.js";function p({color:e=`#ffffff`,flakeSize:t=.01,minFlakeSize:n=1.25,pixelResolution:f=200,speed:p=1.25,depthFade:v=8,farPlane:y=20,brightness:b=1,gamma:x=.4545,density:S=.3,variant:C=`square`,direction:w=125,className:T=``,style:E={}}){let D=(0,m.useRef)(null),O=(0,m.useRef)(0),k=(0,m.useRef)(!0),A=(0,m.useRef)(null),j=(0,m.useRef)(null),M=(0,m.useRef)(null),N=(0,m.useMemo)(()=>C===`round`?1:C===`snowflake`?2:0,[C]),P=(0,m.useMemo)(()=>{let t=new c(e);return new u(t.r,t.g,t.b)},[e]),F=(0,m.useCallback)(()=>{M.current&&clearTimeout(M.current),M.current=globalThis.setTimeout(()=>{let e=D.current,t=A.current,n=j.current;if(!e||!t||!n)return;let r=e.offsetWidth,i=e.offsetHeight;t.setSize(r,i),n.uniforms.uResolution.value.set(r,i)},100)},[]);return(0,m.useEffect)(()=>{let e=D.current;if(!e)return;let t=new IntersectionObserver(([e])=>{k.current=e.isIntersecting},{threshold:0});return t.observe(e),()=>t.disconnect()},[]),(0,m.useEffect)(()=>{let e=D.current;if(!e)return;let c=new d,u=new i(-1,1,1,-1,0,1),m=new l({antialias:!1,alpha:!0,premultipliedAlpha:!1,powerPreference:`high-performance`,stencil:!1,depth:!1});m.setPixelRatio(Math.min(window.devicePixelRatio,2)),m.setSize(e.offsetWidth,e.offsetHeight),m.setClearColor(0,0),e.append(m.domElement),A.current=m;let h=new o({vertexShader:g,fragmentShader:_,uniforms:{uTime:{value:0},uResolution:{value:new s(e.offsetWidth,e.offsetHeight)},uFlakeSize:{value:t},uMinFlakeSize:{value:n},uPixelResolution:{value:f},uSpeed:{value:p},uDepthFade:{value:v},uFarPlane:{value:y},uColor:{value:P.clone()},uBrightness:{value:b},uGamma:{value:x},uDensity:{value:S},uVariant:{value:N},uDirection:{value:w*Math.PI/180}},transparent:!0});j.current=h;let C=new a(2,2);c.add(new r(C,h)),window.addEventListener(`resize`,F);let T=performance.now(),E=()=>{O.current=requestAnimationFrame(E),k.current&&(h.uniforms.uTime.value=(performance.now()-T)*.001,m.render(c,u))};return E(),()=>{cancelAnimationFrame(O.current),window.removeEventListener(`resize`,F),M.current&&clearTimeout(M.current),e.contains(m.domElement)&&m.domElement.remove(),m.dispose(),m.forceContextLoss(),C.dispose(),h.dispose(),A.current=null,j.current=null}},[b,P,S,v,w,y,t,x,F,n,f,p,N]),(0,m.useEffect)(()=>{let e=j.current;e&&(e.uniforms.uFlakeSize.value=t,e.uniforms.uMinFlakeSize.value=n,e.uniforms.uPixelResolution.value=f,e.uniforms.uSpeed.value=p,e.uniforms.uDepthFade.value=v,e.uniforms.uFarPlane.value=y,e.uniforms.uBrightness.value=b,e.uniforms.uGamma.value=x,e.uniforms.uDensity.value=S,e.uniforms.uVariant.value=N,e.uniforms.uDirection.value=w*Math.PI/180,e.uniforms.uColor.value.copy(P))},[t,n,f,p,v,y,b,x,S,N,w,P]),(0,h.jsx)(`div`,{ref:D,className:`pixel-snow-container ${T}`,style:E})}var m,h,g,_;function v(){return(v=e((()=>{m=t(),f(),h=n(),g=`
void main() {
  gl_Position = vec4(position, 1.0);
}
`,_=`
precision mediump float;

uniform float uTime;
uniform vec2 uResolution;
uniform float uFlakeSize;
uniform float uMinFlakeSize;
uniform float uPixelResolution;
uniform float uSpeed;
uniform float uDepthFade;
uniform float uFarPlane;
uniform vec3 uColor;
uniform float uBrightness;
uniform float uGamma;
uniform float uDensity;
uniform float uVariant;
uniform float uDirection;

// Precomputed constants
#define PI 3.14159265
#define PI_OVER_6 0.5235988
#define PI_OVER_3 1.0471976
#define INV_SQRT3 0.57735027
#define M1 1597334677U
#define M2 3812015801U
#define M3 3299493293U
#define F0 2.3283064e-10

// Optimized hash - inline multiplication
#define hash(n) (n * (n ^ (n >> 15)))
#define coord3(p) (uvec3(p).x * M1 ^ uvec3(p).y * M2 ^ uvec3(p).z * M3)

// Precomputed camera basis vectors (normalized vec3(1,1,1), vec3(1,0,-1))
const vec3 camK = vec3(0.57735027, 0.57735027, 0.57735027);
const vec3 camI = vec3(0.70710678, 0.0, -0.70710678);
const vec3 camJ = vec3(-0.40824829, 0.81649658, -0.40824829);

// Precomputed branch direction
const vec2 b1d = vec2(0.574, 0.819);

vec3 hash3(uint n) {
  uvec3 hashed = hash(n) * uvec3(1U, 511U, 262143U);
  return vec3(hashed) * F0;
}

float snowflakeDist(vec2 p) {
  float r = length(p);
  float a = atan(p.y, p.x);
  a = abs(mod(a + PI_OVER_6, PI_OVER_3) - PI_OVER_6);
  vec2 q = r * vec2(cos(a), sin(a));
  float dMain = max(abs(q.y), max(-q.x, q.x - 1.0));
  float b1t = clamp(dot(q - vec2(0.4, 0.0), b1d), 0.0, 0.4);
  float dB1 = length(q - vec2(0.4, 0.0) - b1t * b1d);
  float b2t = clamp(dot(q - vec2(0.7, 0.0), b1d), 0.0, 0.25);
  float dB2 = length(q - vec2(0.7, 0.0) - b2t * b1d);
  return min(dMain, min(dB1, dB2)) * 10.0;
}

void main() {
  // Precompute reciprocals to avoid division
  float invPixelRes = 1.0 / uPixelResolution;
  float pixelSize = max(1.0, floor(0.5 + uResolution.x * invPixelRes));
  float invPixelSize = 1.0 / pixelSize;
  
  vec2 fragCoord = floor(gl_FragCoord.xy * invPixelSize);
  vec2 res = uResolution * invPixelSize;
  float invResX = 1.0 / res.x;

  vec3 ray = normalize(vec3((fragCoord - res * 0.5) * invResX, 1.0));
  ray = ray.x * camI + ray.y * camJ + ray.z * camK;

  // Precompute time-based values
  float timeSpeed = uTime * uSpeed;
  float windX = cos(uDirection) * 0.4;
  float windY = sin(uDirection) * 0.4;
  vec3 camPos = (windX * camI + windY * camJ + 0.1 * camK) * timeSpeed;
  vec3 pos = camPos;

  // Precompute ray reciprocal for strides
  vec3 absRay = max(abs(ray), vec3(0.001));
  vec3 strides = 1.0 / absRay;
  vec3 raySign = step(ray, vec3(0.0));
  vec3 phase = fract(pos) * strides;
  phase = mix(strides - phase, phase, raySign);

  // Precompute for intersection test
  float rayDotCamK = dot(ray, camK);
  float invRayDotCamK = 1.0 / rayDotCamK;
  float invDepthFade = 1.0 / uDepthFade;
  float halfInvResX = 0.5 * invResX;
  vec3 timeAnim = timeSpeed * 0.1 * vec3(7.0, 8.0, 5.0);

  float t = 0.0;
  for (int i = 0; i < 128; i++) {
    if (t >= uFarPlane) break;
    
    vec3 fpos = floor(pos);
    uint cellCoord = coord3(fpos);
    float cellHash = hash3(cellCoord).x;

    if (cellHash < uDensity) {
      vec3 h = hash3(cellCoord);
      
      // Optimized flake position calculation
      vec3 sinArg1 = fpos.yzx * 0.073;
      vec3 sinArg2 = fpos.zxy * 0.27;
      vec3 flakePos = 0.5 - 0.5 * cos(4.0 * sin(sinArg1) + 4.0 * sin(sinArg2) + 2.0 * h + timeAnim);
      flakePos = flakePos * 0.8 + 0.1 + fpos;

      float toIntersection = dot(flakePos - pos, camK) * invRayDotCamK;
      
      if (toIntersection > 0.0) {
        vec3 testPos = pos + ray * toIntersection - flakePos;
        float testX = dot(testPos, camI);
        float testY = dot(testPos, camJ);
        vec2 testUV = abs(vec2(testX, testY));
        
        float depth = dot(flakePos - camPos, camK);
        float flakeSize = max(uFlakeSize, uMinFlakeSize * depth * halfInvResX);
        
        // Avoid branching with step functions where possible
        float dist;
        if (uVariant < 0.5) {
          dist = max(testUV.x, testUV.y);
        } else if (uVariant < 1.5) {
          dist = length(testUV);
        } else {
          float invFlakeSize = 1.0 / flakeSize;
          dist = snowflakeDist(vec2(testX, testY) * invFlakeSize) * flakeSize;
        }

        if (dist < flakeSize) {
          float flakeSizeRatio = uFlakeSize / flakeSize;
          float intensity = exp2(-(t + toIntersection) * invDepthFade) *
                           min(1.0, flakeSizeRatio * flakeSizeRatio) * uBrightness;
          gl_FragColor = vec4(uColor * pow(vec3(intensity), vec3(uGamma)), 1.0);
          return;
        }
      }
    }

    float nextStep = min(min(phase.x, phase.y), phase.z);
    vec3 sel = step(phase, vec3(nextStep));
    phase = phase - nextStep + strides * sel;
    t += nextStep;
    pos = mix(pos + ray * nextStep, floor(pos + ray * nextStep + 0.5), sel);
  }

  gl_FragColor = vec4(0.0);
}
`})))()}v();export{p as default};