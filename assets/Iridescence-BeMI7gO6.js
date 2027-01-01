import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Color-Cf0iwNvj.js";import{n as d,t as f}from"./Triangle-BqXXcY-2.js";function p({color:e=[1,1,1],speed:t=1,amplitude:n=.1,mouseReact:r=!0,...a}){let c=(0,m.useRef)(null),l=(0,m.useRef)({x:.5,y:.5});return(0,m.useEffect)(()=>{if(!c.current)return;let a=c.current,d=new o,p=d.gl;p.clearColor(1,1,1,1);let m;function h(){d.setSize(a.offsetWidth*1,a.offsetHeight*1),m&&(m.uniforms.uResolution.value=new u(p.canvas.width,p.canvas.height,p.canvas.width/p.canvas.height))}window.addEventListener(`resize`,h,{capture:!1}),h();let v=new f(p);m=new i(p,{vertex:g,fragment:_,uniforms:{uTime:{value:0},uColor:{value:new u(...e)},uResolution:{value:new u(p.canvas.width,p.canvas.height,p.canvas.width/p.canvas.height)},uMouse:{value:new Float32Array([l.current.x,l.current.y])},uAmplitude:{value:n},uSpeed:{value:t}}});let y=new s(p,{geometry:v,program:m}),b;function x(e){b=requestAnimationFrame(x),m.uniforms.uTime.value=e*.001,d.render({scene:y})}b=requestAnimationFrame(x),a.append(p.canvas);function S(e){let t=a.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height;l.current={x:n,y:r},m.uniforms.uMouse.value[0]=n,m.uniforms.uMouse.value[1]=r}return r&&a.addEventListener(`mousemove`,S),()=>{cancelAnimationFrame(b),window.removeEventListener(`resize`,h),r&&a.removeEventListener(`mousemove`,S),p.canvas.remove(),p.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r]),(0,h.jsx)(`div`,{ref:c,className:`iridescence-container`,...a})}var m,h,g,_;function v(){return(v=e((()=>{l(),a(),c(),r(),d(),m=t(),h=n(),g=`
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
uniform vec3 uColor;
uniform vec3 uResolution;
uniform vec2 uMouse;
uniform float uAmplitude;
uniform float uSpeed;

varying vec2 vUv;

void main() {
  float mr = min(uResolution.x, uResolution.y);
  vec2 uv = (vUv.xy * 2.0 - 1.0) * uResolution.xy / mr;

  uv += (uMouse - vec2(0.5)) * uAmplitude;

  float d = -uTime * 0.5 * uSpeed;
  float a = 0.0;
  for (float i = 0.0; i < 8.0; ++i) {
    a += cos(i - d - a * uv.x);
    d += sin(uv.y * i + a);
  }
  d += uTime * 0.5 * uSpeed;
  vec3 col = vec3(cos(uv * vec2(d, a)) * 0.6 + 0.4, cos(a + d) * 0.5 + 0.5);
  col = cos(col * cos(vec3(d, a, 2.5)) * 0.5 + 0.5) * uColor;
  gl_FragColor = vec4(col, 1.0);
}
`})))()}v();export{p as default};