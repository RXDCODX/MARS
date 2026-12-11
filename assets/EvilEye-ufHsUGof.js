import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Texture-C0QfovOa.js";import{n as d,t as f}from"./Triangle-BqXXcY-2.js";function p(e){let t=e.replace(`#`,``);return[Number.parseInt(t.slice(0,2),16)/255,Number.parseInt(t.slice(2,4),16)/255,Number.parseInt(t.slice(4,6),16)/255]}function m(e=256){let t=new Uint8Array(e*e*4);function n(e,t,n){let r=e*374761393+t*668265263+n*1274126177;return r=Math.imul(r^r>>>13,1274126177),((r^r>>>16)>>>0)/4294967296}function r(t,r,i,a){let o=t/e*i,s=r/e*i,c=Math.floor(o),l=Math.floor(s),u=o-c,d=s-l,f=i|0,p=n((c%f+f)%f,(l%f+f)%f,a),m=n(((c+1)%f+f)%f,(l%f+f)%f,a),h=n((c%f+f)%f,((l+1)%f+f)%f,a),g=n(((c+1)%f+f)%f,((l+1)%f+f)%f,a);return p*(1-u)*(1-d)+m*u*(1-d)+h*(1-u)*d+g*u*d}for(let n=0;n<e;n++)for(let i=0;i<e;i++){let a=0,o=.4,s=0;for(let e=0;e<8;e++){let t=32*(1<<e);a+=o*r(i,n,t,e*31),s+=o,o*=.65}a/=s,a=(a-.5)*2.2+.5,a=Math.max(0,Math.min(1,a));let c=Math.round(a*255),l=(n*e+i)*4;t[l]=c,t[l+1]=c,t[l+2]=c,t[l+3]=255}return t}function h({eyeColor:e=`#FF6F37`,intensity:t=1.5,pupilSize:n=.6,irisWidth:r=.25,glowIntensity:a=.35,scale:c=.8,noiseScale:l=1,pupilFollow:d=1,flameSpeed:h=1,backgroundColor:b=`#000000`}){let x=(0,g.useRef)(null);return(0,g.useEffect)(()=>{if(!x.current)return;let g=x.current,_=new o({alpha:!0,premultipliedAlpha:!1}),S=_.gl;S.clearColor(0,0,0,0);let C=m(256),w=new u(S,{image:C,width:256,height:256,generateMipmaps:!1,flipY:!1});w.minFilter=S.LINEAR,w.magFilter=S.LINEAR,w.wrapS=S.REPEAT,w.wrapT=S.REPEAT;let T={x:0,y:0,tx:0,ty:0};function E(e){let t=g.getBoundingClientRect();T.tx=(e.clientX-t.left)/t.width*2-1,T.ty=-((e.clientY-t.top)/t.height*2-1)}function D(){T.tx=0,T.ty=0}g.addEventListener(`mousemove`,E),g.addEventListener(`mouseleave`,D);let O;function k(){_.setSize(g.offsetWidth,g.offsetHeight),O&&(O.uniforms.uResolution.value=[S.canvas.width,S.canvas.height,S.canvas.width/S.canvas.height])}window.addEventListener(`resize`,k),k();let A=new f(S);O=new i(S,{vertex:v,fragment:y,uniforms:{uTime:{value:0},uResolution:{value:[S.canvas.width,S.canvas.height,S.canvas.width/S.canvas.height]},uNoiseTexture:{value:w},uPupilSize:{value:n},uIrisWidth:{value:r},uGlowIntensity:{value:a},uIntensity:{value:t},uScale:{value:c},uNoiseScale:{value:l},uMouse:{value:[0,0]},uPupilFollow:{value:d},uFlameSpeed:{value:h},uEyeColor:{value:p(e)},uBgColor:{value:p(b)}}});let j=new s(S,{geometry:A,program:O});g.append(S.canvas);let M;function N(e){M=requestAnimationFrame(N),T.x+=(T.tx-T.x)*.05,T.y+=(T.ty-T.y)*.05,O.uniforms.uMouse.value=[T.x,T.y],O.uniforms.uTime.value=e*.001,_.render({scene:j})}return M=requestAnimationFrame(N),()=>{cancelAnimationFrame(M),window.removeEventListener(`resize`,k),g.removeEventListener(`mousemove`,E),g.removeEventListener(`mouseleave`,D),S.canvas.remove(),S.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c,l,d,h,b]),(0,_.jsx)(`div`,{ref:x,className:`evil-eye-container`})}var g,_,v,y;function b(){return(b=e((()=>{a(),c(),r(),l(),d(),g=t(),_=n(),v=`
attribute vec2 uv;
attribute vec2 position;
varying vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = vec4(position, 0, 1);
}
`,y=`
precision highp float;

uniform float uTime;
uniform vec3 uResolution;
uniform sampler2D uNoiseTexture;
uniform float uPupilSize;
uniform float uIrisWidth;
uniform float uGlowIntensity;
uniform float uIntensity;
uniform float uScale;
uniform float uNoiseScale;
uniform vec2 uMouse;
uniform float uPupilFollow;
uniform float uFlameSpeed;
uniform vec3 uEyeColor;
uniform vec3 uBgColor;

void main() {
  vec2 uv = (gl_FragCoord.xy * 2.0 - uResolution.xy) / uResolution.y;
  uv /= uScale;
  float ft = uTime * uFlameSpeed;

  float polarRadius = length(uv) * 2.0;
  float polarAngle = (2.0 * atan(uv.x, uv.y)) / 6.28 * 0.3;
  vec2 polarUv = vec2(polarRadius, polarAngle);

  vec4 noiseA = texture2D(uNoiseTexture, polarUv * vec2(0.2, 7.0) * uNoiseScale + vec2(-ft * 0.1, 0.0));
  vec4 noiseB = texture2D(uNoiseTexture, polarUv * vec2(0.3, 4.0) * uNoiseScale + vec2(-ft * 0.2, 0.0));
  vec4 noiseC = texture2D(uNoiseTexture, polarUv * vec2(0.1, 5.0) * uNoiseScale + vec2(-ft * 0.1, 0.0));

  float distanceMask = 1.0 - length(uv);

  // Inner ring
  float innerRing = clamp(-1.0 * ((distanceMask - 0.7) / uIrisWidth), 0.0, 1.0);
  innerRing = (innerRing * distanceMask - 0.2) / 0.28;
  innerRing += noiseA.r - 0.5;
  innerRing *= 1.3;
  innerRing = clamp(innerRing, 0.0, 1.0);

  float outerRing = clamp(-1.0 * ((distanceMask - 0.5) / 0.2), 0.0, 1.0);
  outerRing = (outerRing * distanceMask - 0.1) / 0.38;
  outerRing += noiseC.r - 0.5;
  outerRing *= 1.3;
  outerRing = clamp(outerRing, 0.0, 1.0);

  innerRing += outerRing;

  // Inner eye
  float innerEye = distanceMask - 0.1 * 2.0;
  innerEye *= noiseB.r * 2.0;

  // Pupil with cursor tracking
  vec2 pupilOffset = uMouse * uPupilFollow * 0.12;
  vec2 pupilUv = uv - pupilOffset;
  float pupil = 1.0 - length(pupilUv * vec2(9.0, 2.3));
  pupil *= uPupilSize;
  pupil = clamp(pupil, 0.0, 1.0);
  pupil /= 0.35;

  // Outer eye
  float outerEyeGlow = 1.0 - length(uv * vec2(0.5, 1.5));
  outerEyeGlow = clamp(outerEyeGlow + 0.5, 0.0, 1.0);
  outerEyeGlow += noiseC.r - 0.5;
  float outerBgGlow = outerEyeGlow;
  outerEyeGlow = pow(outerEyeGlow, 2.0);
  outerEyeGlow += distanceMask;
  outerEyeGlow *= uGlowIntensity;
  outerEyeGlow = clamp(outerEyeGlow, 0.0, 1.0);
  outerEyeGlow *= pow(1.0 - distanceMask, 2.0) * 2.5;

  // Outer eye bg glow
  outerBgGlow += distanceMask;
  outerBgGlow = pow(outerBgGlow, 0.5);
  outerBgGlow *= 0.15;

  vec3 color = uEyeColor * uIntensity * clamp(max(innerRing + innerEye, outerEyeGlow + outerBgGlow) - pupil, 0.0, 3.0);
  color += uBgColor;

  gl_FragColor = vec4(color, 1.0);
}
`})))()}b();export{h as default};