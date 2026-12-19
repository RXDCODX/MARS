import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{A as i,L as a,V as o,X as s,at as c,l,lt as ee,ot as u,q as te,ut as d}from"./three.module-Ds0sCxVj.js";var f,p,m;function h(){return(h=e((()=>{f=t(n(),1),d(),p=r(),m=({topColor:e=`#5227FF`,bottomColor:t=`#FF9FFC`,intensity:n=1,rotationSpeed:r=.3,interactive:d=!1,className:m=``,glowAmount:h=.005,pillarWidth:g=3,pillarHeight:_=.4,noiseIntensity:v=.5,mixBlendMode:y=`screen`,pillarRotation:b=0,quality:x=`high`})=>{let S=(0,f.useRef)(null),C=(0,f.useRef)(null),w=(0,f.useRef)(null),T=(0,f.useRef)(null),E=(0,f.useRef)(null),D=(0,f.useRef)(null),O=(0,f.useRef)(null),k=(0,f.useRef)(new c(0,0)),A=(0,f.useRef)(0),j=(0,f.useRef)(r),[M,N]=(0,f.useState)(!0);return(0,f.useEffect)(()=>{let e=document.createElement(`canvas`);e.getContext(`webgl`)||e.getContext(`experimental-webgl`)||N(!1)},[]),(0,f.useEffect)(()=>{if(!S.current||!M)return;let r=S.current,f=r.clientWidth,p=r.clientHeight,m=/Android|webOS|iPhone|iPad|iPod|BlackBerry|IEMobile|Opera Mini/i.test(navigator.userAgent),y=m||navigator.hardwareConcurrency&&navigator.hardwareConcurrency<=4,P=x;y&&x===`high`&&(P=`medium`),m&&x!==`low`&&(P=`low`);let F={low:{iterations:24,waveIterations:1,pixelRatio:.5,precision:`mediump`,stepMultiplier:1.5},medium:{iterations:40,waveIterations:2,pixelRatio:.65,precision:`mediump`,stepMultiplier:1.2},high:{iterations:80,waveIterations:4,pixelRatio:Math.min(window.devicePixelRatio,2),precision:`highp`,stepMultiplier:1}},I=F[P]||F.medium,L=new te;E.current=L;let R=new a(-1,1,1,-1,0,1);D.current=R;let z;try{z=new ee({antialias:!1,alpha:!0,powerPreference:P===`high`?`high-performance`:`low-power`,precision:I.precision,stencil:!1,depth:!1})}catch{N(!1);return}z.setSize(f,p),z.setPixelRatio(I.pixelRatio),r.append(z.domElement),w.current=z;let B=e=>{let t=new l(e);return new u(t.r,t.g,t.b)},V=`
      precision ${I.precision} float;

      uniform float uTime;
      uniform vec2 uResolution;
      uniform vec2 uMouse;
      uniform vec3 uTopColor;
      uniform vec3 uBottomColor;
      uniform float uIntensity;
      uniform bool uInteractive;
      uniform float uGlowAmount;
      uniform float uPillarWidth;
      uniform float uPillarHeight;
      uniform float uNoiseIntensity;
      uniform float uRotCos;
      uniform float uRotSin;
      uniform float uPillarRotCos;
      uniform float uPillarRotSin;
      uniform float uWaveSin;
      uniform float uWaveCos;
      varying vec2 vUv;

      const float STEP_MULT = ${I.stepMultiplier.toFixed(1)};
      const int MAX_ITER = ${I.iterations};
      const int WAVE_ITER = ${I.waveIterations};

      void main() {
        vec2 uv = (vUv * 2.0 - 1.0) * vec2(uResolution.x / uResolution.y, 1.0);
        uv = vec2(uPillarRotCos * uv.x - uPillarRotSin * uv.y, uPillarRotSin * uv.x + uPillarRotCos * uv.y);

        vec3 ro = vec3(0.0, 0.0, -10.0);
        vec3 rd = normalize(vec3(uv, 1.0));

        float rotC = uRotCos;
        float rotS = uRotSin;
        if(uInteractive && (uMouse.x != 0.0 || uMouse.y != 0.0)) {
          float a = uMouse.x * 6.283185;
          rotC = cos(a);
          rotS = sin(a);
        }

        vec3 col = vec3(0.0);
        float t = 0.1;
        
        for(int i = 0; i < MAX_ITER; i++) {
          vec3 p = ro + rd * t;
          p.xz = vec2(rotC * p.x - rotS * p.z, rotS * p.x + rotC * p.z);

          vec3 q = p;
          q.y = p.y * uPillarHeight + uTime;
          
          float freq = 1.0;
          float amp = 1.0;
          for(int j = 0; j < WAVE_ITER; j++) {
            q.xz = vec2(uWaveCos * q.x - uWaveSin * q.z, uWaveSin * q.x + uWaveCos * q.z);
            q += cos(q.zxy * freq - uTime * float(j) * 2.0) * amp;
            freq *= 2.0;
            amp *= 0.5;
          }
          
          float d = length(cos(q.xz)) - 0.2;
          float bound = length(p.xz) - uPillarWidth;
          float k = 4.0;
          float h = max(k - abs(d - bound), 0.0);
          d = max(d, bound) + h * h * 0.0625 / k;
          d = abs(d) * 0.15 + 0.01;

          float grad = clamp((15.0 - p.y) / 30.0, 0.0, 1.0);
          col += mix(uBottomColor, uTopColor, grad) / d;

          t += d * STEP_MULT;
          if(t > 50.0) break;
        }

        float widthNorm = uPillarWidth / 3.0;
        col = tanh(col * uGlowAmount / widthNorm);
        
        col -= fract(sin(dot(gl_FragCoord.xy, vec2(12.9898, 78.233))) * 43758.5453) / 15.0 * uNoiseIntensity;
        
        gl_FragColor = vec4(col * uIntensity, 1.0);
      }
    `,H=b*Math.PI/180,U=Math.sin(.4),W=Math.cos(.4),G=new s({vertexShader:`
      varying vec2 vUv;
      void main() {
        vUv = uv;
        gl_Position = vec4(position, 1.0);
      }
    `,fragmentShader:V,uniforms:{uTime:{value:0},uResolution:{value:new c(f,p)},uMouse:{value:k.current},uTopColor:{value:B(e)},uBottomColor:{value:B(t)},uIntensity:{value:n},uInteractive:{value:d},uGlowAmount:{value:h},uPillarWidth:{value:g},uPillarHeight:{value:_},uNoiseIntensity:{value:v},uRotCos:{value:1},uRotSin:{value:0},uPillarRotCos:{value:Math.cos(H)},uPillarRotSin:{value:Math.sin(H)},uWaveSin:{value:U},uWaveCos:{value:W}},transparent:!0,depthWrite:!1,depthTest:!1});T.current=G;let K=new o(2,2);O.current=K;let ne=new i(K,G);L.add(ne);let q=null,J=e=>{if(!d||q)return;q=globalThis.setTimeout(()=>{q=null},16);let t=r.getBoundingClientRect(),n=(e.clientX-t.left)/t.width*2-1,i=-((e.clientY-t.top)/t.height)*2+1;k.current.set(n,i)};d&&r.addEventListener(`mousemove`,J,{passive:!0});let Y=performance.now(),X=1e3/(P===`low`?30:60),Z=e=>{if(!T.current||!w.current||!E.current||!D.current)return;let t=e-Y;if(t>=X){A.current+=.016*j.current;let n=A.current;T.current.uniforms.uTime.value=n,T.current.uniforms.uRotCos.value=Math.cos(n*.3),T.current.uniforms.uRotSin.value=Math.sin(n*.3),w.current.render(E.current,D.current),Y=e-t%X}C.current=requestAnimationFrame(Z)};C.current=requestAnimationFrame(Z);let Q=null,$=()=>{Q&&clearTimeout(Q),Q=globalThis.setTimeout(()=>{if(!w.current||!T.current||!S.current)return;let e=S.current.clientWidth,t=S.current.clientHeight;w.current.setSize(e,t),T.current.uniforms.uResolution.value.set(e,t)},150)};return window.addEventListener(`resize`,$,{passive:!0}),()=>{window.removeEventListener(`resize`,$),d&&r.removeEventListener(`mousemove`,J),C.current&&cancelAnimationFrame(C.current),w.current&&(w.current.dispose(),w.current.forceContextLoss(),r.contains(w.current.domElement)&&w.current.domElement.remove()),T.current&&T.current.dispose(),O.current&&O.current.dispose(),w.current=null,T.current=null,E.current=null,D.current=null,O.current=null,C.current=null}},[M,x]),(0,f.useEffect)(()=>{j.current=r},[r]),(0,f.useEffect)(()=>{if(!T.current)return;let t=e=>{let t=new l(e);return new u(t.r,t.g,t.b)};T.current.uniforms.uTopColor.value=t(e)},[e]),(0,f.useEffect)(()=>{if(!T.current)return;let e=e=>{let t=new l(e);return new u(t.r,t.g,t.b)};T.current.uniforms.uBottomColor.value=e(t)},[t]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uIntensity.value=n)},[n]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uInteractive.value=d)},[d]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uGlowAmount.value=h)},[h]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uPillarWidth.value=g)},[g]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uPillarHeight.value=_)},[_]),(0,f.useEffect)(()=>{T.current&&(T.current.uniforms.uNoiseIntensity.value=v)},[v]),(0,f.useEffect)(()=>{if(!T.current)return;let e=b*Math.PI/180;T.current.uniforms.uPillarRotCos.value=Math.cos(e),T.current.uniforms.uPillarRotSin.value=Math.sin(e)},[b]),M?(0,p.jsx)(`div`,{ref:S,className:`light-pillar-container ${m}`,style:{mixBlendMode:y}}):(0,p.jsx)(`div`,{className:`light-pillar-fallback ${m}`,style:{mixBlendMode:y},children:`WebGL not supported`})}})))()}h();export{m as default};