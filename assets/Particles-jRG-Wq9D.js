import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{a as i,c as a,d as o,f as s,i as c,l,m as u,n as d,o as f,p,r as m,s as h,t as g,u as _}from"./Mesh-TPr2zwf7.js";var v,y,b,x;function S(){return(S=e((()=>{c(),f(),u(),v=new i,y=new p,b=new p,x=class extends m{constructor(e,{near:t=.1,far:n=100,fov:r=45,aspect:a=1,left:o,right:s,bottom:c,top:l,zoom:u=1}={}){super(),Object.assign(this,{near:t,far:n,fov:r,aspect:a,left:o,right:s,bottom:c,top:l,zoom:u}),this.projectionMatrix=new i,this.viewMatrix=new i,this.projectionViewMatrix=new i,this.worldPosition=new p,this.type=o||s?`orthographic`:`perspective`,this.type===`orthographic`?this.orthographic():this.perspective()}perspective({near:e=this.near,far:t=this.far,fov:n=this.fov,aspect:r=this.aspect}={}){return Object.assign(this,{near:e,far:t,fov:n,aspect:r}),this.projectionMatrix.fromPerspective({fov:Math.PI/180*n,aspect:r,near:e,far:t}),this.type=`perspective`,this}orthographic({near:e=this.near,far:t=this.far,left:n=this.left||-1,right:r=this.right||1,bottom:i=this.bottom||-1,top:a=this.top||1,zoom:o=this.zoom}={}){return Object.assign(this,{near:e,far:t,left:n,right:r,bottom:i,top:a,zoom:o}),n/=o,r/=o,i/=o,a/=o,this.projectionMatrix.fromOrthogonal({left:n,right:r,bottom:i,top:a,near:e,far:t}),this.type=`orthographic`,this}updateMatrixWorld(){return super.updateMatrixWorld(),this.viewMatrix.inverse(this.worldMatrix),this.worldMatrix.getTranslation(this.worldPosition),this.projectionViewMatrix.multiply(this.projectionMatrix,this.viewMatrix),this}updateProjectionMatrix(){return this.type===`perspective`?this.perspective():this.orthographic()}lookAt(e){return super.lookAt(e,!0),this}project(e){return e.applyMatrix4(this.viewMatrix),e.applyMatrix4(this.projectionMatrix),this}unproject(e){return e.applyMatrix4(v.inverse(this.projectionMatrix)),e.applyMatrix4(this.worldMatrix),this}updateFrustum(){this.frustum||=[new p,new p,new p,new p,new p,new p];let e=this.projectionViewMatrix;this.frustum[0].set(e[3]-e[0],e[7]-e[4],e[11]-e[8]).constant=e[15]-e[12],this.frustum[1].set(e[3]+e[0],e[7]+e[4],e[11]+e[8]).constant=e[15]+e[12],this.frustum[2].set(e[3]+e[1],e[7]+e[5],e[11]+e[9]).constant=e[15]+e[13],this.frustum[3].set(e[3]-e[1],e[7]-e[5],e[11]-e[9]).constant=e[15]-e[13],this.frustum[4].set(e[3]-e[2],e[7]-e[6],e[11]-e[10]).constant=e[15]-e[14],this.frustum[5].set(e[3]+e[2],e[7]+e[6],e[11]+e[10]).constant=e[15]+e[14];for(let e=0;e<6;e++){let t=1/this.frustum[e].distance();this.frustum[e].multiply(t),this.frustum[e].constant*=t}}frustumIntersectsMesh(e,t=e.worldMatrix){if(!e.geometry.attributes.position||((!e.geometry.bounds||e.geometry.bounds.radius===1/0)&&e.geometry.computeBoundingSphere(),!e.geometry.bounds))return!0;let n=y;n.copy(e.geometry.bounds.center),n.applyMatrix4(t);let r=e.geometry.bounds.radius*t.getMaxScaleOnAxis();return this.frustumIntersectsSphere(n,r)}frustumIntersectsSphere(e,t){let n=b;for(let r=0;r<6;r++){let i=this.frustum[r];if(n.copy(i).dot(e)+i.constant<-t)return!1}return!0}}})))()}var C,w,T,E,D,O,k;function A(){return(A=e((()=>{S(),s(),d(),_(),a(),C=t(n(),1),w=r(),T=[`#ffffff`,`#ffffff`,`#ffffff`],E=e=>{e=e.replace(/^#/,``),e.length===3&&(e=e.split(``).map(e=>e+e).join(``));let t=Number.parseInt(e,16);return[(t>>16&255)/255,(t>>8&255)/255,(t&255)/255]},D=`
  attribute vec3 position;
  attribute vec4 random;
  attribute vec3 color;
  
  uniform mat4 modelMatrix;
  uniform mat4 viewMatrix;
  uniform mat4 projectionMatrix;
  uniform float uTime;
  uniform float uSpread;
  uniform float uBaseSize;
  uniform float uSizeRandomness;
  
  varying vec4 vRandom;
  varying vec3 vColor;
  
  void main() {
    vRandom = random;
    vColor = color;
    
    vec3 pos = position * uSpread;
    pos.z *= 10.0;
    
    vec4 mPos = modelMatrix * vec4(pos, 1.0);
    float t = uTime;
    mPos.x += sin(t * random.z + 6.28 * random.w) * mix(0.1, 1.5, random.x);
    mPos.y += sin(t * random.y + 6.28 * random.x) * mix(0.1, 1.5, random.w);
    mPos.z += sin(t * random.w + 6.28 * random.y) * mix(0.1, 1.5, random.z);
    
    vec4 mvPos = viewMatrix * mPos;
    if (uSizeRandomness == 0.0) {
      gl_PointSize = uBaseSize;
    } else {
      gl_PointSize = (uBaseSize * (1.0 + uSizeRandomness * (random.x - 0.5))) / length(mvPos.xyz);
    }
    
    gl_Position = projectionMatrix * mvPos;
  }
`,O=`
  precision highp float;
  
  uniform float uTime;
  uniform float uAlphaParticles;
  varying vec4 vRandom;
  varying vec3 vColor;
  
  void main() {
    vec2 uv = gl_PointCoord.xy;
    float d = length(uv - vec2(0.5));
    
    if(uAlphaParticles < 0.5) {
      if(d > 0.5) {
        discard;
      }
      gl_FragColor = vec4(vColor + 0.2 * sin(uv.yxx + uTime + vRandom.y * 6.28), 1.0);
    } else {
      float circle = smoothstep(0.5, 0.4, d) * 0.8;
      gl_FragColor = vec4(vColor + 0.2 * sin(uv.yxx + uTime + vRandom.y * 6.28), circle);
    }
  }
`,k=({particleCount:e=200,particleSpread:t=10,speed:n=.1,particleColors:r,moveParticlesOnHover:i=!1,particleHoverFactor:a=1,alphaParticles:s=!1,particleBaseSize:c=100,sizeRandomness:u=1,cameraDistance:d=20,disableRotation:f=!1,pixelRatio:p=1,className:m})=>{let _=(0,C.useRef)(null),v=(0,C.useRef)({x:0,y:0});return(0,C.useEffect)(()=>{let m=_.current;if(!m)return;let y=new h({dpr:p,depth:!1,alpha:!0}),b=y.gl;m.append(b.canvas),b.clearColor(0,0,0,0);let S=new x(b,{fov:15});S.position.set(0,0,d);let C=()=>{let e=m.clientWidth,t=m.clientHeight;y.setSize(e,t),S.perspective({aspect:b.canvas.width/b.canvas.height})};window.addEventListener(`resize`,C,{capture:!1}),C();let w=e=>{let t=m.getBoundingClientRect(),n=(e.clientX-t.left)/t.width*2-1,r=-((e.clientY-t.top)/t.height*2-1);v.current={x:n,y:r}};i&&m.addEventListener(`mousemove`,w);let k=e,A=new Float32Array(k*3),j=new Float32Array(k*4),M=new Float32Array(k*3),N=r&&r.length>0?r:T;for(let e=0;e<k;e++){let t,n,r,i;do t=Math.random()*2-1,n=Math.random()*2-1,r=Math.random()*2-1,i=t*t+n*n+r*r;while(i>1||i===0);let a=Math.cbrt(Math.random());A.set([t*a,n*a,r*a],e*3),j.set([Math.random(),Math.random(),Math.random(),Math.random()],e*4);let o=E(N[Math.floor(Math.random()*N.length)]);M.set(o,e*3)}let P=new o(b,{position:{size:3,data:A},random:{size:4,data:j},color:{size:3,data:M}}),F=new l(b,{vertex:D,fragment:O,uniforms:{uTime:{value:0},uSpread:{value:t},uBaseSize:{value:c*p},uSizeRandomness:{value:u},uAlphaParticles:{value:+!!s}},transparent:!0,depthTest:!1}),I=new g(b,{mode:b.POINTS,geometry:P,program:F}),L,R=performance.now(),z=0,B=e=>{L=requestAnimationFrame(B);let t=e-R;R=e,z+=t*n,F.uniforms.uTime.value=z*.001,i?(I.position.x=-v.current.x*a,I.position.y=-v.current.y*a):(I.position.x=0,I.position.y=0),f||(I.rotation.x=Math.sin(z*2e-4)*.1,I.rotation.y=Math.cos(z*5e-4)*.15,I.rotation.z+=.01*n),y.render({scene:I,camera:S})};return L=requestAnimationFrame(B),()=>{window.removeEventListener(`resize`,C),i&&m.removeEventListener(`mousemove`,w),cancelAnimationFrame(L),m.contains(b.canvas)&&b.canvas.remove()}},[e,t,n,i,a,s,c,u,d,f,p]),(0,w.jsx)(`div`,{ref:_,className:`particles-container ${m}`})}})))()}A();export{k as default};