import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{$ as i,A as a,L as o,T as s,U as c,V as l,X as u,d,h as f,lt as p,q as m,s as h,st as g,ut as _}from"./three.module-Ds0sCxVj.js";var v,y,b,x,S;function C(){return(C=e((()=>{v=t(n(),1),_(),y=r(),b=`
uniform float time;
varying vec2 vUv;
varying vec3 vPosition;

void main() {
  vUv = uv;
  vPosition = position;
  gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
}
`,x=`
uniform sampler2D uDataTexture;
uniform sampler2D uTexture;
uniform vec4 resolution;
varying vec2 vUv;

void main() {
  vec2 uv = vUv;
  vec4 offset = texture2D(uDataTexture, vUv);
  gl_FragColor = texture2D(uTexture, uv - 0.02 * offset.rg);
}
`,S=({grid:e=15,mouse:t=.1,strength:n=.15,relaxation:r=.9,imageSrc:_,className:S=``})=>{let C=(0,v.useRef)(null),w=(0,v.useRef)(null),T=(0,v.useRef)(null),E=(0,v.useRef)(null),D=(0,v.useRef)(null),O=(0,v.useRef)(1),k=(0,v.useRef)(null),A=(0,v.useRef)(null);return(0,v.useEffect)(()=>{if(!C.current)return;let v=C.current,y=new m;w.current=y;let S=new p({antialias:!0,alpha:!0,powerPreference:`high-performance`});S.setPixelRatio(Math.min(window.devicePixelRatio,2)),S.setClearColor(0,0),T.current=S,v.replaceChildren(),v.append(S.domElement);let j=new o(0,0,0,0,-1e3,1e3);j.position.z=2,E.current=j;let M={time:{value:0},resolution:{value:new g},uTexture:{value:null},uDataTexture:{value:null}};new i().load(_,e=>{e.minFilter=s,e.magFilter=s,e.wrapS=h,e.wrapT=h,O.current=e.image.width/e.image.height,M.uTexture.value=e,z()});let N=e,P=new Float32Array(4*N*N);for(let e=0;e<N*N;e++)P[e*4]=Math.random()*255-125,P[e*4+1]=Math.random()*255-125;let F=new d(P,N,N,c,f);F.needsUpdate=!0,M.uDataTexture.value=F;let I=new u({side:2,uniforms:M,vertexShader:b,fragmentShader:x,transparent:!0}),L=new l(1,1,N-1,N-1),R=new a(L,I);D.current=R,y.add(R);let z=()=>{if(!v||!S||!j)return;let e=v.getBoundingClientRect(),t=e.width,n=e.height;if(t===0||n===0)return;let r=t/n;S.setSize(t,n),R&&R.scale.set(r,1,1);let i=1*r;j.left=-i/2,j.right=i/2,j.top=1/2,j.bottom=-1/2,j.updateProjectionMatrix(),M.resolution.value.set(t,n,1,1)};if(globalThis.ResizeObserver){let e=new ResizeObserver(()=>{z()});e.observe(v),A.current=e}else window.addEventListener(`resize`,z);let B={x:0,y:0,prevX:0,prevY:0,vX:0,vY:0},V=e=>{let t=v.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height;B.vX=n-B.prevX,B.vY=r-B.prevY,Object.assign(B,{x:n,y:r,prevX:n,prevY:r})},H=()=>{F&&(F.needsUpdate=!0),Object.assign(B,{x:0,y:0,prevX:0,prevY:0,vX:0,vY:0})};v.addEventListener(`mousemove`,V),v.addEventListener(`mouseleave`,H),z();let U=()=>{if(k.current=requestAnimationFrame(U),!S||!y||!j)return;if(M.time.value+=.05,!(F.image.data instanceof Float32Array)){console.error(`dataTexture.image.data is not a Float32Array`);return}let e=F.image.data;for(let t=0;t<N*N;t++)e[t*4]*=r,e[t*4+1]*=r;let i=N*B.x,a=N*B.y,o=N*t;for(let t=0;t<N;t++)for(let r=0;r<N;r++){let s=(i-t)**2+(a-r)**2;if(s<o*o){let i=4*(t+N*r),a=Math.min(o/Math.sqrt(s),10);e[i]+=n*100*B.vX*a,e[i+1]-=n*100*B.vY*a}}F.needsUpdate=!0,S.render(y,j)};return U(),()=>{k.current&&cancelAnimationFrame(k.current),A.current?A.current.disconnect():window.removeEventListener(`resize`,z),v.removeEventListener(`mousemove`,V),v.removeEventListener(`mouseleave`,H),S&&(S.dispose(),S.forceContextLoss(),v.contains(S.domElement)&&S.domElement.remove()),L&&L.dispose(),I&&I.dispose(),F&&F.dispose(),M.uTexture.value&&M.uTexture.value.dispose(),w.current=null,T.current=null,E.current=null,D.current=null}},[e,t,n,r,_]),(0,y.jsx)(`div`,{ref:C,className:`distortion-container ${S}`,style:{width:`100%`,height:`100%`,minWidth:`0`,minHeight:`0`}})}})))()}C();export{S as default};