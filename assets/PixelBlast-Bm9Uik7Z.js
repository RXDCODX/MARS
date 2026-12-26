import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{A as i,L as a,Q as o,T as s,V as c,X as l,_ as ee,at as u,c as te,l as ne,lt as re,q as ie,tt as d,ut as f}from"./three.module-Ds0sCxVj.js";import{a as p,f as m,i as h,l as g,o as _}from"./build-R9yAX1BM.js";var v,y,b,x,S,C,ae,w,T;function E(){return(E=e((()=>{m(),v=t(n(),1),f(),y=r(),b=()=>{let e=document.createElement(`canvas`);e.width=64,e.height=64;let t=e.getContext(`2d`);if(!t)throw Error(`2D context not available`);t.fillStyle=`black`,t.fillRect(0,0,e.width,e.height);let n=new o(e);n.minFilter=s,n.magFilter=s,n.generateMipmaps=!1;let r=[],i=null,a=6.4,c=()=>{t.fillStyle=`black`,t.fillRect(0,0,e.width,e.height)},l=e=>{let n={x:e.x*64,y:(1-e.y)*64},r=1;r=e.age<19.2?(e=>Math.sin(e*Math.PI/2))(e.age/19.2):(e=>-e*(e-2))(1-(e.age-19.2)/44.8)||0,r*=e.force;let i=`${(e.vx+1)/2*255}, ${(e.vy+1)/2*255}, ${r*255}`;t.shadowOffsetX=320,t.shadowOffsetY=320,t.shadowBlur=a,t.shadowColor=`rgba(${i},${.22*r})`,t.beginPath(),t.fillStyle=`rgba(255,0,0,1)`,t.arc(n.x-320,n.y-320,a,0,Math.PI*2),t.fill()};return{canvas:e,texture:n,addTouch:e=>{let t=0,n=0,a=0;if(i){let r=e.x-i.x,o=e.y-i.y;if(r===0&&o===0)return;let s=r*r+o*o,c=Math.sqrt(s);n=r/(c||1),a=o/(c||1),t=Math.min(s*1e4,1)}i={x:e.x,y:e.y},r.push({x:e.x,y:e.y,age:0,force:t,vx:n,vy:a})},update:()=>{c();for(let e=r.length-1;e>=0;e--){let t=r[e],n=t.force*.015625*(1-t.age/64);t.x+=t.vx*n,t.y+=t.vy*n,t.age++,t.age>64&&r.splice(e,1)}for(let e=0;e<r.length;e++)l(r[e]);n.needsUpdate=!0},set radiusScale(e){a=6.4*e},get radiusScale(){return a/6.4},size:64}},x=(e,t)=>new h(`LiquidEffect`,`
    uniform sampler2D uTexture;
    uniform float uStrength;
    uniform float uTime;
    uniform float uFreq;

    void mainUv(inout vec2 uv) {
      vec4 tex = texture2D(uTexture, uv);
      float vx = tex.r * 2.0 - 1.0;
      float vy = tex.g * 2.0 - 1.0;
      float intensity = tex.b;

      float wave = 0.5 + 0.5 * sin(uTime * uFreq + intensity * 6.2831853);

      float amt = uStrength * intensity * wave;

      uv += vec2(vx, vy) * amt;
    }
    `,{uniforms:new Map([[`uTexture`,new d(e)],[`uStrength`,new d(t?.strength??.025)],[`uTime`,new d(0)],[`uFreq`,new d(t?.freq??4.5)]])}),S={square:0,circle:1,triangle:2,diamond:3},C=`
void main() {
  gl_Position = vec4(position, 1.0);
}
`,ae=`
precision highp float;

uniform vec3  uColor;
uniform vec2  uResolution;
uniform float uTime;
uniform float uPixelSize;
uniform float uScale;
uniform float uDensity;
uniform float uPixelJitter;
uniform int   uEnableRipples;
uniform float uRippleSpeed;
uniform float uRippleThickness;
uniform float uRippleIntensity;
uniform float uEdgeFade;

uniform int   uShapeType;
const int SHAPE_SQUARE   = 0;
const int SHAPE_CIRCLE   = 1;
const int SHAPE_TRIANGLE = 2;
const int SHAPE_DIAMOND  = 3;

const int   MAX_CLICKS = 10;

uniform vec2  uClickPos  [MAX_CLICKS];
uniform float uClickTimes[MAX_CLICKS];

out vec4 fragColor;

float Bayer2(vec2 a) {
  a = floor(a);
  return fract(a.x / 2. + a.y * a.y * .75);
}
#define Bayer4(a) (Bayer2(.5*(a))*0.25 + Bayer2(a))
#define Bayer8(a) (Bayer4(.5*(a))*0.25 + Bayer2(a))

#define FBM_OCTAVES     5
#define FBM_LACUNARITY  1.25
#define FBM_GAIN        1.0

float hash11(float n){ return fract(sin(n)*43758.5453); }

float vnoise(vec3 p){
  vec3 ip = floor(p);
  vec3 fp = fract(p);
  float n000 = hash11(dot(ip + vec3(0.0,0.0,0.0), vec3(1.0,57.0,113.0)));
  float n100 = hash11(dot(ip + vec3(1.0,0.0,0.0), vec3(1.0,57.0,113.0)));
  float n010 = hash11(dot(ip + vec3(0.0,1.0,0.0), vec3(1.0,57.0,113.0)));
  float n110 = hash11(dot(ip + vec3(1.0,1.0,0.0), vec3(1.0,57.0,113.0)));
  float n001 = hash11(dot(ip + vec3(0.0,0.0,1.0), vec3(1.0,57.0,113.0)));
  float n101 = hash11(dot(ip + vec3(1.0,0.0,1.0), vec3(1.0,57.0,113.0)));
  float n011 = hash11(dot(ip + vec3(0.0,1.0,1.0), vec3(1.0,57.0,113.0)));
  float n111 = hash11(dot(ip + vec3(1.0,1.0,1.0), vec3(1.0,57.0,113.0)));
  vec3 w = fp*fp*fp*(fp*(fp*6.0-15.0)+10.0);
  float x00 = mix(n000, n100, w.x);
  float x10 = mix(n010, n110, w.x);
  float x01 = mix(n001, n101, w.x);
  float x11 = mix(n011, n111, w.x);
  float y0  = mix(x00, x10, w.y);
  float y1  = mix(x01, x11, w.y);
  return mix(y0, y1, w.z) * 2.0 - 1.0;
}

float fbm2(vec2 uv, float t){
  vec3 p = vec3(uv * uScale, t);
  float amp = 1.0;
  float freq = 1.0;
  float sum = 1.0;
  for (int i = 0; i < FBM_OCTAVES; ++i){
    sum  += amp * vnoise(p * freq);
    freq *= FBM_LACUNARITY;
    amp  *= FBM_GAIN;
  }
  return sum * 0.5 + 0.5;
}

float maskCircle(vec2 p, float cov){
  float r = sqrt(cov) * .25;
  float d = length(p - 0.5) - r;
  float aa = 0.5 * fwidth(d);
  return cov * (1.0 - smoothstep(-aa, aa, d * 2.0));
}

float maskTriangle(vec2 p, vec2 id, float cov){
  bool flip = mod(id.x + id.y, 2.0) > 0.5;
  if (flip) p.x = 1.0 - p.x;
  float r = sqrt(cov);
  float d  = p.y - r*(1.0 - p.x);
  float aa = fwidth(d);
  return cov * clamp(0.5 - d/aa, 0.0, 1.0);
}

float maskDiamond(vec2 p, float cov){
  float r = sqrt(cov) * 0.564;
  return step(abs(p.x - 0.49) + abs(p.y - 0.49), r);
}

void main(){
  float pixelSize = uPixelSize;
  vec2 fragCoord = gl_FragCoord.xy - uResolution * .5;
  float aspectRatio = uResolution.x / uResolution.y;

  vec2 pixelId = floor(fragCoord / pixelSize);
  vec2 pixelUV = fract(fragCoord / pixelSize);

  float cellPixelSize = 8.0 * pixelSize;
  vec2 cellId = floor(fragCoord / cellPixelSize);
  vec2 cellCoord = cellId * cellPixelSize;
  vec2 uv = cellCoord / uResolution * vec2(aspectRatio, 1.0);

  float base = fbm2(uv, uTime * 0.05);
  base = base * 0.5 - 0.65;

  float feed = base + (uDensity - 0.5) * 0.3;

  float speed     = uRippleSpeed;
  float thickness = uRippleThickness;
  const float dampT     = 1.0;
  const float dampR     = 10.0;

  if (uEnableRipples == 1) {
    for (int i = 0; i < MAX_CLICKS; ++i){
      vec2 pos = uClickPos[i];
      if (pos.x < 0.0) continue;
      float cellPixelSize = 8.0 * pixelSize;
      vec2 cuv = (((pos - uResolution * .5 - cellPixelSize * .5) / (uResolution))) * vec2(aspectRatio, 1.0);
      float t = max(uTime - uClickTimes[i], 0.0);
      float r = distance(uv, cuv);
      float waveR = speed * t;
      float ring  = exp(-pow((r - waveR) / thickness, 2.0));
      float atten = exp(-dampT * t) * exp(-dampR * r);
      feed = max(feed, ring * atten * uRippleIntensity);
    }
  }

  float bayer = Bayer8(fragCoord / uPixelSize) - 0.5;
  float bw = step(0.5, feed + bayer);

  float h = fract(sin(dot(floor(fragCoord / uPixelSize), vec2(127.1, 311.7))) * 43758.5453);
  float jitterScale = 1.0 + (h - 0.5) * uPixelJitter;
  float coverage = bw * jitterScale;
  float M;
  if      (uShapeType == SHAPE_CIRCLE)   M = maskCircle (pixelUV, coverage);
  else if (uShapeType == SHAPE_TRIANGLE) M = maskTriangle(pixelUV, pixelId, coverage);
  else if (uShapeType == SHAPE_DIAMOND)  M = maskDiamond(pixelUV, coverage);
  else                                   M = coverage;

  if (uEdgeFade > 0.0) {
    vec2 norm = gl_FragCoord.xy / uResolution;
    float edge = min(min(norm.x, norm.y), min(1.0 - norm.x, 1.0 - norm.y));
    float fade = smoothstep(0.0, uEdgeFade, edge);
    M *= fade;
  }

  vec3 color = uColor;

  // sRGB gamma correction - convert linear to sRGB for accurate color output
  vec3 srgbColor = mix(
    color * 12.92,
    1.055 * pow(color, vec3(1.0 / 2.4)) - 0.055,
    step(0.0031308, color)
  );

  fragColor = vec4(srgbColor, M);
}
`,w=10,T=({variant:e=`square`,pixelSize:t=3,color:n=`#B19EEF`,className:r,style:o,antialias:s=!0,patternScale:f=2,patternDensity:m=1,liquid:T=!1,liquidStrength:E=.1,liquidRadius:D=1,pixelSizeJitter:O=0,enableRipples:k=!0,rippleIntensityScale:A=1,rippleThickness:j=.1,rippleSpeed:M=.3,liquidWobbleSpeed:N=4.5,autoPauseOffscreen:P=!0,speed:F=.5,transparent:I=!0,edgeFade:L=.5,noiseAmount:R=0})=>{let z=(0,v.useRef)(null),oe=(0,v.useRef)({visible:!0}),B=(0,v.useRef)(F),V=(0,v.useRef)(null),H=(0,v.useRef)(null);return(0,v.useEffect)(()=>{let r=z.current;if(!r)return;B.current=F;let o=[`antialias`,`liquid`,`noiseAmount`],v={antialias:s,liquid:T,noiseAmount:R},y=!1;if(!V.current)y=!0;else if(H.current){for(let e of o)if(H.current[e]!==v[e]){y=!0;break}}if(y){if(V.current){let e=V.current;e.resizeObserver?.disconnect(),cancelAnimationFrame(e.raf),e.quad?.geometry.dispose(),e.material.dispose(),e.composer?.dispose(),e.renderer.dispose(),e.renderer.forceContextLoss(),e.renderer.domElement.parentElement===r&&e.renderer.domElement.remove(),V.current=null}let o=document.createElement(`canvas`),v=new re({canvas:o,antialias:s,alpha:!0,powerPreference:`high-performance`});v.domElement.style.width=`100%`,v.domElement.style.height=`100%`,v.setPixelRatio(Math.min(window.devicePixelRatio||1,2)),r.append(v.domElement),I?v.setClearAlpha(0):v.setClearColor(0,1);let y={uResolution:{value:new u(0,0)},uTime:{value:0},uColor:{value:new ne(n)},uClickPos:{value:Array.from({length:w},()=>new u(-1,-1))},uClickTimes:{value:new Float32Array(w)},uShapeType:{value:S[e]??0},uPixelSize:{value:t*v.getPixelRatio()},uScale:{value:f},uDensity:{value:m},uPixelJitter:{value:O},uEnableRipples:{value:+!!k},uRippleSpeed:{value:M},uRippleThickness:{value:j},uRippleIntensity:{value:A},uEdgeFade:{value:L}},F=new ie,z=new a(-1,1,1,-1,0,1),H=new l({vertexShader:C,fragmentShader:ae,uniforms:y,transparent:!0,depthTest:!1,depthWrite:!1,glslVersion:ee}),se=new c(2,2),U=new i(se,H);F.add(U);let W=new te,G=()=>{let e=r.clientWidth||1,n=r.clientHeight||1;v.setSize(e,n,!1),y.uResolution.value.set(v.domElement.width,v.domElement.height),V.current?.composer&&V.current.composer.setSize(v.domElement.width,v.domElement.height),y.uPixelSize.value=t*v.getPixelRatio()};G();let K=new ResizeObserver(G);K.observe(r);let q=(()=>{if(typeof window<`u`&&typeof crypto<`u`){let e=new Uint32Array(1);return crypto.getRandomValues(e),e[0]/4294967295}return Math.random()})()*1e3,J,Y,X;if(T){Y=b(),Y.radiusScale=D,J=new p(v);let e=new g(F,z);X=x(Y.texture,{strength:E,freq:N});let t=new _(z,X);t.renderToScreen=!0,J.addPass(e),J.addPass(t)}if(R>0){J||(J=new p(v),J.addPass(new g(F,z)));let e=new h(`NoiseEffect`,`uniform float uTime; uniform float uAmount; float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7))) * 43758.5453);} void mainUv(inout vec2 uv){} void mainImage(const in vec4 inputColor,const in vec2 uv,out vec4 outputColor){ float n=hash(floor(uv*vec2(1920.0,1080.0))+floor(uTime*60.0)); float g=(n-0.5)*uAmount; outputColor=inputColor+vec4(vec3(g),0.0);} `,{uniforms:new Map([[`uTime`,new d(0)],[`uAmount`,new d(R)]])}),t=new _(z,e);t.renderToScreen=!0,J&&J.passes.length>0&&J.passes.forEach(e=>{let t=e;t.renderToScreen=!1}),J.addPass(t)}J&&J.setSize(v.domElement.width,v.domElement.height);let Z=e=>{let t=v.domElement.getBoundingClientRect(),n=v.domElement.width/t.width,r=v.domElement.height/t.height;return{fx:(e.clientX-t.left)*n,fy:(t.height-(e.clientY-t.top))*r,w:v.domElement.width,h:v.domElement.height}};v.domElement.addEventListener(`pointerdown`,e=>{let{fx:t,fy:n}=Z(e),r=V.current?.clickIx??0;y.uClickPos.value[r].set(t,n),y.uClickTimes.value[r]=y.uTime.value,V.current&&(V.current.clickIx=(r+1)%w)},{passive:!0}),v.domElement.addEventListener(`pointermove`,e=>{if(!Y)return;let{fx:t,fy:n,w:r,h:i}=Z(e);Y.addTouch({x:t/r,y:n/i})},{passive:!0});let Q=0,$=()=>{if(P&&!oe.current.visible){Q=requestAnimationFrame($);return}if(y.uTime.value=q+W.getElapsedTime()*B.current,X){let e=X.uniforms.get(`uTime`);e&&(e.value=y.uTime.value)}J?(Y&&Y.update(),J.passes.forEach(e=>{let t=e;t.effects&&t.effects.forEach(e=>{let t=e.uniforms?.get(`uTime`);t&&(t.value=y.uTime.value)})}),J.render()):v.render(F,z),Q=requestAnimationFrame($)};Q=requestAnimationFrame($),V.current={renderer:v,scene:F,camera:z,material:H,clock:W,clickIx:0,uniforms:y,resizeObserver:K,raf:Q,quad:U,timeOffset:q,composer:J,touch:Y,liquidEffect:X}}else{let r=V.current;if(r.uniforms.uShapeType.value=S[e]??0,r.uniforms.uPixelSize.value=t*r.renderer.getPixelRatio(),r.uniforms.uColor.value.set(n),r.uniforms.uScale.value=f,r.uniforms.uDensity.value=m,r.uniforms.uPixelJitter.value=O,r.uniforms.uEnableRipples.value=+!!k,r.uniforms.uRippleIntensity.value=A,r.uniforms.uRippleThickness.value=j,r.uniforms.uRippleSpeed.value=M,r.uniforms.uEdgeFade.value=L,I?r.renderer.setClearAlpha(0):r.renderer.setClearColor(0,1),r.liquidEffect){let e=r.liquidEffect,t=e.uniforms.get(`uStrength`);t&&(t.value=E);let n=e.uniforms.get(`uFreq`);n&&(n.value=N)}r.touch&&(r.touch.radiusScale=D)}return H.current=v,()=>{if(V.current&&y||!V.current)return;let e=V.current;e.resizeObserver?.disconnect(),cancelAnimationFrame(e.raf),e.quad?.geometry.dispose(),e.material.dispose(),e.composer?.dispose(),e.renderer.dispose(),e.renderer.forceContextLoss(),e.renderer.domElement.parentElement===r&&e.renderer.domElement.remove(),V.current=null}},[s,T,R,t,f,m,k,A,j,M,O,L,I,E,D,N,P,e,n,F]),(0,y.jsx)(`div`,{ref:z,className:`pixel-blast-container ${r??``}`,style:o,"aria-label":`PixelBlast interactive background`})}})))()}E();export{T as default};