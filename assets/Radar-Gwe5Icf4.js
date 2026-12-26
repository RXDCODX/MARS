import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";function d(e){let t=e.replace(`#`,``);return[Number.parseInt(t.slice(0,2),16)/255,Number.parseInt(t.slice(2,4),16)/255,Number.parseInt(t.slice(4,6),16)/255]}function f({speed:e=1,scale:t=.5,ringCount:n=10,spokeCount:r=10,ringThickness:a=.05,spokeThickness:c=.01,sweepSpeed:l=1,sweepWidth:f=2,sweepLobes:_=1,color:v=`#9f29ff`,backgroundColor:y=`#000000`,falloff:b=2,brightness:x=1,enableMouseInteraction:S=!0,mouseInfluence:C=.1}){let w=(0,p.useRef)(null);return(0,p.useEffect)(()=>{if(!w.current)return;let p=w.current,m=new o({alpha:!0,premultipliedAlpha:!1}),T=m.gl;T.clearColor(0,0,0,0);let E,D=[.5,.5],O=[.5,.5];function k(e){let t=T.canvas.getBoundingClientRect();O=[(e.clientX-t.left)/t.width,1-(e.clientY-t.top)/t.height]}function A(){O=[.5,.5]}function j(){m.setSize(p.offsetWidth,p.offsetHeight),E&&(E.uniforms.uResolution.value=[T.canvas.width,T.canvas.height,T.canvas.width/T.canvas.height])}window.addEventListener(`resize`,j),j();let M=new u(T);E=new i(T,{vertex:h,fragment:g,uniforms:{uTime:{value:0},uResolution:{value:[T.canvas.width,T.canvas.height,T.canvas.width/T.canvas.height]},uSpeed:{value:e},uScale:{value:t},uRingCount:{value:n},uSpokeCount:{value:r},uRingThickness:{value:a},uSpokeThickness:{value:c},uSweepSpeed:{value:l},uSweepWidth:{value:f},uSweepLobes:{value:_},uColor:{value:d(v)},uBgColor:{value:d(y)},uFalloff:{value:b},uBrightness:{value:x},uMouse:{value:new Float32Array([.5,.5])},uMouseInfluence:{value:C},uEnableMouse:{value:S}}});let N=new s(T,{geometry:M,program:E});p.append(T.canvas),S&&(T.canvas.addEventListener(`mousemove`,k),T.canvas.addEventListener(`mouseleave`,A));let P;function F(e){P=requestAnimationFrame(F),E.uniforms.uTime.value=e*.001,S?(D[0]+=.05*(O[0]-D[0]),D[1]+=.05*(O[1]-D[1]),E.uniforms.uMouse.value[0]=D[0],E.uniforms.uMouse.value[1]=D[1]):(E.uniforms.uMouse.value[0]=.5,E.uniforms.uMouse.value[1]=.5),m.render({scene:N})}return P=requestAnimationFrame(F),()=>{cancelAnimationFrame(P),window.removeEventListener(`resize`,j),S&&(T.canvas.removeEventListener(`mousemove`,k),T.canvas.removeEventListener(`mouseleave`,A)),T.canvas.remove(),T.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c,l,f,_,v,y,b,x,S,C]),(0,m.jsx)(`div`,{ref:w,className:`radar-container`})}var p,m,h,g;function _(){return(_=e((()=>{a(),c(),r(),l(),p=t(),m=n(),h=`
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
uniform float uScale;
uniform float uRingCount;
uniform float uSpokeCount;
uniform float uRingThickness;
uniform float uSpokeThickness;
uniform float uSweepSpeed;
uniform float uSweepWidth;
uniform float uSweepLobes;
uniform vec3 uColor;
uniform vec3 uBgColor;
uniform float uFalloff;
uniform float uBrightness;
uniform vec2 uMouse;
uniform float uMouseInfluence;
uniform bool uEnableMouse;

#define TAU 6.28318530718
#define PI 3.14159265359

void main() {
  vec2 st = gl_FragCoord.xy / uResolution.xy;
  st = st * 2.0 - 1.0;
  st.x *= uResolution.x / uResolution.y;

  if (uEnableMouse) {
    vec2 mShift = (uMouse * 2.0 - 1.0);
    mShift.x *= uResolution.x / uResolution.y;
    st -= mShift * uMouseInfluence;
  }

  st *= uScale;

  float dist = length(st);
  float theta = atan(st.y, st.x);
  float t = uTime * uSpeed;

  float ringPhase = dist * uRingCount - t;
  float ringDist = abs(fract(ringPhase) - 0.5);
  float ringGlow = 1.0 - smoothstep(0.0, uRingThickness, ringDist);

  float spokeAngle = abs(fract(theta * uSpokeCount / TAU + 0.5) - 0.5) * TAU / uSpokeCount;
  float arcDist = spokeAngle * dist;
  float spokeGlow = (1.0 - smoothstep(0.0, uSpokeThickness, arcDist)) * smoothstep(0.0, 0.1, dist);

  float sweepPhase = t * uSweepSpeed;
  float sweepBeam = pow(max(0.5 * sin(uSweepLobes * theta + sweepPhase) + 0.5, 0.0), uSweepWidth);

  float fade = smoothstep(1.05, 0.85, dist) * pow(max(1.0 - dist, 0.0), uFalloff);

  float intensity = max((ringGlow + spokeGlow + sweepBeam) * fade * uBrightness, 0.0);
  vec3 col = uColor * intensity + uBgColor;

  float alpha = clamp(length(col), 0.0, 1.0);
  gl_FragColor = vec4(col, alpha);
}
`})))()}_();export{f as default};