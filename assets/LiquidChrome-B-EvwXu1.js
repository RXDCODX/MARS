import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Triangle-BqXXcY-2.js";var f,p,m;function h(){return(h=e((()=>{o(),l(),i(),u(),f=t(n(),1),p=r(),m=({baseColor:e=[.1,.1,.1],speed:t=.2,amplitude:n=.5,frequencyX:r=3,frequencyY:i=2,interactive:o=!0,...l})=>{let u=(0,f.useRef)(null);return(0,f.useEffect)(()=>{if(!u.current)return;let l=u.current,f=new s({antialias:!0}),p=f.gl;p.clearColor(1,1,1,1);let m=new d(p),h=new a(p,{vertex:`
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
    `,uniforms:{uTime:{value:0},uResolution:{value:new Float32Array([p.canvas.width,p.canvas.height,p.canvas.width/p.canvas.height])},uBaseColor:{value:new Float32Array(e)},uAmplitude:{value:n},uFrequencyX:{value:r},uFrequencyY:{value:i},uMouse:{value:new Float32Array([0,0])}}}),g=new c(p,{geometry:m,program:h});function _(){f.setSize(l.offsetWidth*1,l.offsetHeight*1);let e=h.uniforms.uResolution.value;e[0]=p.canvas.width,e[1]=p.canvas.height,e[2]=p.canvas.width/p.canvas.height}window.addEventListener(`resize`,_),_();function v(e){let t=l.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height,i=h.uniforms.uMouse.value;i[0]=n,i[1]=r}function y(e){if(e.touches.length===0)return;let t=e.touches[0],n=l.getBoundingClientRect(),r=(t.clientX-n.left)/n.width,i=1-(t.clientY-n.top)/n.height,a=h.uniforms.uMouse.value;a[0]=r,a[1]=i}o&&(l.addEventListener(`mousemove`,v),l.addEventListener(`touchmove`,y));let b;function x(e){b=requestAnimationFrame(x),h.uniforms.uTime.value=e*.001*t,f.render({scene:g})}return b=requestAnimationFrame(x),l.append(p.canvas),()=>{cancelAnimationFrame(b),window.removeEventListener(`resize`,_),o&&(l.removeEventListener(`mousemove`,v),l.removeEventListener(`touchmove`,y)),p.canvas.parentElement&&p.canvas.remove(),p.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r,i,o]),(0,p.jsx)(`div`,{ref:u,className:`liquidChrome-container`,...l})}})))()}h();export{m as LiquidChrome,m as default};