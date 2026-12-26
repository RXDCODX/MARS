import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";import{n as d,t as f}from"./useMediaQuery-da1htzak.js";import{i as p,n as m,s as h,t as g,u as _}from"./SoundRequestLayoutHost-BMHilZfM.js";import{n as v,t as y}from"./SoundRequestPlayerMobile-CPXb0yNz.js";import{l as b,t as x}from"./hooks-CGapmH9D.js";var S,C,w,T,E,D,O,k;function A(){return(A=e((()=>{a(),c(),r(),l(),S=t(),C=n(),w=960,T=1920,E=2,D=1e3/30,O=/swiftshader|llvmpipe|software|basic render|warp/i,k=()=>{let{baseColor:e,speed:t,amplitude:n,frequencyX:r,frequencyY:a,interactive:c}={baseColor:[.1,.05,.2],speed:.2,amplitude:.3,frequencyX:3,frequencyY:3,interactive:!1},l=(0,S.useRef)(null);return(0,S.useEffect)(()=>{if(!l.current)return;let d=l.current,f=document.documentElement,p=e=>{e?f.dataset.softwareRendering=`true`:f.dataset.softwareRendering===`true`&&delete f.dataset.softwareRendering},m=globalThis.matchMedia?.(`(prefers-reduced-motion: reduce)`).matches??!1,h;try{h=new o({antialias:!1,dpr:1})}catch{return p(!0),()=>p(!1)}let g=h.gl;if(!g)return p(!0),()=>p(!1);g.clearColor(0,0,0,0);let _=``;try{let e=g;if(typeof e.getParameter==`function`){let t=g.getExtension(`WEBGL_debug_renderer_info`)?.UNMASKED_RENDERER_WEBGL??e.RENDERER??0;_=String(e.getParameter(t)??``)}}catch{_=``}let v=O.test(_),y=!m&&!v,b=Math.min(Math.max(globalThis.devicePixelRatio||1,1),E);v&&p(!0);let x=new u(g),S=new i(g,{vertex:`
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
          gl_FragColor = renderImage(vUv);
      }
    `,uniforms:{uTime:{value:0},uResolution:{value:new Float32Array([g.canvas.width,g.canvas.height,g.canvas.width/Math.max(g.canvas.height,1)])},uBaseColor:{value:new Float32Array(e)},uAmplitude:{value:n},uFrequencyX:{value:r},uFrequencyY:{value:a},uMouse:{value:new Float32Array([0,0])}}}),C=new s(g,{geometry:x,program:S});function k(){let e=Math.max(d.offsetWidth,1),t=Math.max(d.offsetHeight,1),n=Math.max(e,t,1),r=y?Math.min(1,w/n):Math.min(b,T/n);h.setSize(e*r,t*r);let i=g.canvas;i.style&&(i.style.width=`100%`,i.style.height=`100%`,i.style.display=`block`);let a=S.uniforms.uResolution.value;a[0]=g.canvas.width,a[1]=g.canvas.height,a[2]=g.canvas.width/Math.max(g.canvas.height,1)}function A(e){S.uniforms.uTime.value=e*.001*t,h.render({scene:C})}function j(){k(),y||A(performance.now())}d.append(g.canvas),window.addEventListener(`resize`,j),k(),y||A(performance.now());function M(e){let t=d.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height,i=S.uniforms.uMouse.value;i[0]=n,i[1]=r}function N(e){if(e.touches.length===0)return;let t=e.touches[0],n=d.getBoundingClientRect(),r=(t.clientX-n.left)/n.width,i=1-(t.clientY-n.top)/n.height,a=S.uniforms.uMouse.value;a[0]=r,a[1]=i}c&&(d.addEventListener(`mousemove`,M),d.addEventListener(`touchmove`,N));let P=null,F=-1/0;function I(e){if(P=requestAnimationFrame(I),document.visibilityState!==`visible`){F=-1/0;return}e-F<D||(F=e,A(e))}return y&&(P=requestAnimationFrame(I)),()=>{P!==null&&cancelAnimationFrame(P),v&&p(!1),window.removeEventListener(`resize`,j),c&&(d.removeEventListener(`mousemove`,M),d.removeEventListener(`touchmove`,N)),g.canvas.parentElement&&g.canvas.remove(),g.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,a,c]),(0,C.jsx)(`div`,{ref:l,className:`liquidChrome-container`})}})))()}function j(){return(j=e((()=>{A()})))()}function M(){return(M=e((()=>{_(),h(),m(),p()})))()}function N(){return b(),null}function P({children:e}){return(0,I.jsxs)(I.Fragment,{children:[(0,I.jsx)(N,{}),e]})}var F,I,L;function R(){return(R=e((()=>{F=t(),x(),I=n(),L=(0,F.memo)(P)})))()}function z(){let e=d();return(0,B.jsxs)(B.Fragment,{children:[(0,B.jsx)(L,{children:e?(0,B.jsx)(y,{}):(0,B.jsx)(g,{})}),(0,B.jsx)(k,{},1)]})}var B;function V(){return(V=e((()=>{f(),j(),M(),v(),R(),B=n()})))()}export{V as n,M as r,z as t};