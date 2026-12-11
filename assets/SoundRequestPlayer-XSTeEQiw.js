import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";import{n as d,t as f}from"./useMediaQuery-da1htzak.js";import{i as p,n as m,s as h,t as g,u as _}from"./SoundRequestLayoutHost-BxkOtALS.js";import{n as v,t as y}from"./SoundRequestPlayerMobile-C0oKAxbc.js";import{_ as b,t as x}from"./hooks-B9yXRDeK.js";var S,C,w;function T(){return(T=e((()=>{a(),c(),r(),l(),S=t(),C=n(),w=()=>{let{baseColor:e,speed:t,amplitude:n,frequencyX:r,frequencyY:a,interactive:c}={baseColor:[.1,.05,.2],speed:.2,amplitude:.3,frequencyX:3,frequencyY:3,interactive:!1},l=(0,S.useRef)(null);return(0,S.useEffect)(()=>{if(!l.current)return;let d=l.current,f=new o({antialias:!0}),p=f.gl;p.clearColor(0,0,0,0);let m=new u(p),h=new i(p,{vertex:`
      attribute vec2 position;
      attribute vec2 uv;
      varying vec2 vUv;
      void main() {
        vUv = uv;
        gl_Position = vec4(position, 0.0, 1.0);
      }
    `,fragment:`
      precision highp float;
      uniform float uTime;
      uniform vec3 uResolution;
      uniform vec3 uBaseColor;
      uniform float uAmplitude;
      uniform float uFrequencyX;
      uniform float uFrequencyY;
      uniform vec2 uMouse;
      varying vec2 vUv;

      vec4 renderImage(vec2 uvCoord) {
          vec2 fragCoord = uvCoord * uResolution.xy;
          vec2 uv = (2.0 * fragCoord - uResolution.xy) / min(uResolution.x, uResolution.y);

          for (float i = 1.0; i < 10.0; i++){
              uv.x += uAmplitude / i * cos(i * uFrequencyX * uv.y + uTime + uMouse.x * 3.14159);
              uv.y += uAmplitude / i * cos(i * uFrequencyY * uv.x + uTime + uMouse.y * 3.14159);
          }

          vec2 diff = (uvCoord - uMouse);
          float dist = length(diff);
          float falloff = exp(-dist * 20.0);
          float ripple = sin(10.0 * dist - uTime * 2.0) * 0.03;
          uv += (diff / (dist + 0.0001)) * ripple * falloff;

          vec3 color = uBaseColor / abs(sin(uTime - uv.y - uv.x));
          return vec4(color, 1.0);
      }

      void main() {
          vec4 col = vec4(0.0);
          int samples = 0;
          for (int i = -1; i <= 1; i++){
              for (int j = -1; j <= 1; j++){
                  vec2 offset = vec2(float(i), float(j)) * (1.0 / min(uResolution.x, uResolution.y));
                  col += renderImage(vUv + offset);
                  samples++;
              }
          }
          gl_FragColor = col / float(samples);
      }
    `,uniforms:{uTime:{value:0},uResolution:{value:new Float32Array([p.canvas.width,p.canvas.height,p.canvas.width/p.canvas.height])},uBaseColor:{value:new Float32Array(e)},uAmplitude:{value:n},uFrequencyX:{value:r},uFrequencyY:{value:a},uMouse:{value:new Float32Array([0,0])}}}),g=new s(p,{geometry:m,program:h});function _(){f.setSize(d.offsetWidth*1,d.offsetHeight*1);let e=h.uniforms.uResolution.value;e[0]=p.canvas.width,e[1]=p.canvas.height,e[2]=p.canvas.width/p.canvas.height}window.addEventListener(`resize`,_),_();function v(e){let t=d.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height,i=h.uniforms.uMouse.value;i[0]=n,i[1]=r}function y(e){if(e.touches.length===0)return;let t=e.touches[0],n=d.getBoundingClientRect(),r=(t.clientX-n.left)/n.width,i=1-(t.clientY-n.top)/n.height,a=h.uniforms.uMouse.value;a[0]=r,a[1]=i}c&&(d.addEventListener(`mousemove`,v),d.addEventListener(`touchmove`,y));let b;function x(e){b=requestAnimationFrame(x),h.uniforms.uTime.value=e*.001*t,f.render({scene:g})}return b=requestAnimationFrame(x),d.append(p.canvas),()=>{cancelAnimationFrame(b),window.removeEventListener(`resize`,_),c&&(d.removeEventListener(`mousemove`,v),d.removeEventListener(`touchmove`,y)),p.canvas.parentElement&&p.canvas.remove(),p.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c]),(0,C.jsx)(`div`,{ref:l,className:`liquidChrome-container`})}})))()}function E(){return(E=e((()=>{T()})))()}function D(){return(D=e((()=>{_(),h(),m(),p()})))()}function O(){return b(),null}function k({children:e}){return(0,j.jsxs)(j.Fragment,{children:[(0,j.jsx)(O,{}),e]})}var A,j,M;function N(){return(N=e((()=>{A=t(),x(),j=n(),M=(0,A.memo)(k)})))()}function P(){let e=d();return(0,F.jsxs)(F.Fragment,{children:[(0,F.jsx)(M,{children:e?(0,F.jsx)(y,{}):(0,F.jsx)(g,{})}),(0,F.jsx)(w,{},1)]})}var F;function I(){return(I=e((()=>{f(),E(),D(),v(),N(),F=n()})))()}export{I as n,D as r,P as t};