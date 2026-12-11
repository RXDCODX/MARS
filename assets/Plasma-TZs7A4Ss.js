import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Triangle-BqXXcY-2.js";var f,p,m,h,g,_;function v(){return(v=e((()=>{o(),l(),i(),u(),f=t(n(),1),p=r(),m=e=>{let t=/^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(e);return t?[Number.parseInt(t[1],16)/255,Number.parseInt(t[2],16)/255,Number.parseInt(t[3],16)/255]:[1,.5,.2]},h=`#version 300 es
precision highp float;
in vec2 position;
in vec2 uv;
out vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = vec4(position, 0.0, 1.0);
}
`,g=`#version 300 es
precision highp float;
uniform vec2 iResolution;
uniform float iTime;
uniform vec3 uCustomColor;
uniform float uUseCustomColor;
uniform float uSpeed;
uniform float uDirection;
uniform float uScale;
uniform float uOpacity;
uniform vec2 uMouse;
uniform float uMouseInteractive;
out vec4 fragColor;

void mainImage(out vec4 o, vec2 C) {
  vec2 center = iResolution.xy * 0.5;
  C = (C - center) / uScale + center;
  
  vec2 mouseOffset = (uMouse - center) * 0.0002;
  C += mouseOffset * length(C - center) * step(0.5, uMouseInteractive);
  
  float i, d, z, T = iTime * uSpeed * uDirection;
  vec3 O, p, S;

  for (vec2 r = iResolution.xy, Q; ++i < 60.; O += o.w/d*o.xyz) {
    p = z*normalize(vec3(C-.5*r,r.y)); 
    p.z -= 4.; 
    S = p;
    d = p.y-T;
    
    p.x += .4*(1.+p.y)*sin(d + p.x*0.1)*cos(.34*d + p.x*0.05); 
    Q = p.xz *= mat2(cos(p.y+vec4(0,11,33,0)-T)); 
    z+= d = abs(sqrt(length(Q*Q)) - .25*(5.+S.y))/3.+8e-4; 
    o = 1.+sin(S.y+p.z*.5+S.z-length(S-p)+vec4(2,1,0,8));
  }
  
  o.xyz = tanh(O/1e4);
}

bool finite1(float x){ return !(isnan(x) || isinf(x)); }
vec3 sanitize(vec3 c){
  return vec3(
    finite1(c.r) ? c.r : 0.0,
    finite1(c.g) ? c.g : 0.0,
    finite1(c.b) ? c.b : 0.0
  );
}

void main() {
  vec4 o = vec4(0.0);
  mainImage(o, gl_FragCoord.xy);
  vec3 rgb = sanitize(o.rgb);
  
  float intensity = (rgb.r + rgb.g + rgb.b) / 3.0;
  vec3 customColor = intensity * uCustomColor;
  vec3 finalColor = mix(rgb, customColor, step(0.5, uUseCustomColor));
  
  float alpha = length(rgb) * uOpacity;
  fragColor = vec4(finalColor, alpha);
}`,_=({color:e=`#ffffff`,speed:t=1,direction:n=`forward`,scale:r=1,opacity:i=1,mouseInteractive:o=!0})=>{let l=(0,f.useRef)(null),u=(0,f.useRef)({x:0,y:0});return(0,f.useEffect)(()=>{if(!l.current)return;let f=+!!e,p=e?m(e):[1,1,1],_=n===`reverse`?-1:1,v=new s({webgl:2,alpha:!0,antialias:!1,dpr:Math.min(window.devicePixelRatio||1,2)}),y=v.gl,b=y.canvas;b.style.display=`block`,b.style.width=`100%`,b.style.height=`100%`,l.current.append(b);let x=new d(y),S=new a(y,{vertex:h,fragment:g,uniforms:{iTime:{value:0},iResolution:{value:new Float32Array([1,1])},uCustomColor:{value:new Float32Array(p)},uUseCustomColor:{value:f},uSpeed:{value:t*.4},uDirection:{value:_},uScale:{value:r},uOpacity:{value:i},uMouse:{value:new Float32Array([0,0])},uMouseInteractive:{value:+!!o}}}),C=new c(y,{geometry:x,program:S}),w=e=>{if(!o)return;let t=l.current.getBoundingClientRect();u.current.x=e.clientX-t.left,u.current.y=e.clientY-t.top;let n=S.uniforms.uMouse.value;n[0]=u.current.x,n[1]=u.current.y};o&&l.current.addEventListener(`mousemove`,w);let T=()=>{let e=l.current.getBoundingClientRect(),t=Math.max(1,Math.floor(e.width)),n=Math.max(1,Math.floor(e.height));v.setSize(t,n);let r=S.uniforms.iResolution.value;r[0]=y.drawingBufferWidth,r[1]=y.drawingBufferHeight},E=new ResizeObserver(T);E.observe(l.current),T();let D=0,O=performance.now(),k=e=>{let t=(e-O)*.001;if(n===`pingpong`){let e=t%10,n=Math.floor(t/10)%2==0,r=e/10,i=r*r*(3-2*r),a=n?i*10:(1-i)*10;S.uniforms.uDirection.value=1,S.uniforms.iTime.value=a}else S.uniforms.iTime.value=t;v.render({scene:C}),D=requestAnimationFrame(k)};return D=requestAnimationFrame(k),()=>{cancelAnimationFrame(D),E.disconnect(),o&&l.current&&l.current.removeEventListener(`mousemove`,w);try{l.current?.removeChild(b)}catch{}}},[e,t,n,r,i,o]),(0,p.jsx)(`div`,{ref:l,className:`plasma-container`})}})))()}v();export{_ as Plasma,_ as default};