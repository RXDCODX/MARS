import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{P as i,T as a,X as o,Y as s,a as c,ct as l,h as u,i as d,l as f,nt as p,p as m,ut as h,v as g}from"./three.module-Ds0sCxVj.js";import{a as _,n as v,o as y,t as b}from"./react-three-fiber.esm-BBeAVX3b.js";function x(){return x=Object.assign?Object.assign.bind():function(e){for(var t=1;t<arguments.length;t++){var n=arguments[t];for(var r in n)({}).hasOwnProperty.call(n,r)&&(e[r]=n[r])}return e},x.apply(null,arguments)}function S(e,t,n){let r=y(e=>e.size),i=y(e=>e.viewport),o=typeof e==`number`?e:r.width*i.dpr,s=typeof t==`number`?t:r.height*i.dpr,c=(typeof e==`number`?n:e)||{},{samples:d=0,depth:f,...p}=c,h=f??c.depthBuffer,_=C.useMemo(()=>{let e=new l(o,s,{minFilter:a,magFilter:a,type:g,...p});return h&&(e.depthTexture=new m(o,s,u)),e.samples=d,e},[]);return C.useLayoutEffect(()=>{_.setSize(o,s),d&&(_.samples=d)},[d,_,o,s]),C.useEffect(()=>()=>_.dispose(),[]),_}var C;function w(){return(w=e((()=>{C=t(n()),n(),h(),v()})))()}var T,E,D;function O(){return(O=e((()=>{T=t(n()),v(),w(),E=e=>typeof e==`function`,D=T.forwardRef(({envMap:e,resolution:t=256,frames:n=1/0,makeDefault:r,children:i,...a},o)=>{let s=y(({set:e})=>e),c=y(({camera:e})=>e),l=y(({size:e})=>e),u=T.useRef(null);T.useImperativeHandle(o,()=>u.current,[]);let d=T.useRef(null),f=S(t);T.useLayoutEffect(()=>{a.manual||(u.current.aspect=l.width/l.height)},[l,a]),T.useLayoutEffect(()=>{u.current.updateProjectionMatrix()});let p=0,m=null,h=E(i);return _(t=>{h&&(n===1/0||p<n)&&(d.current.visible=!1,t.gl.setRenderTarget(f),m=t.scene.background,e&&(t.scene.background=e),t.gl.render(t.scene,u.current),t.scene.background=m,t.gl.setRenderTarget(null),d.current.visible=!0,p++)}),T.useLayoutEffect(()=>{if(r){let e=c;return s(()=>({camera:u.current})),()=>s(()=>({camera:e}))}},[u,r,s]),T.createElement(T.Fragment,null,T.createElement(`perspectiveCamera`,x({ref:u},a),!h&&i),T.createElement(`group`,{ref:d},h&&i(f.texture)))})})))()}function k(e){return e*A}var A;function j(){return(j=e((()=>{A=Math.PI/180,180/Math.PI})))()}function M(e,t){let n=s.physical,{vertexShader:r,fragmentShader:i,uniforms:a}=n,c=n.defines??{},l=p.clone(a),u=new e(t.material||{});u.color&&(l.diffuse.value=u.color),`roughness`in u&&(l.roughness.value=u.roughness),`metalness`in u&&(l.metalness.value=u.metalness),`envMap`in u&&(l.envMap.value=u.envMap),`envMapIntensity`in u&&(l.envMapIntensity.value=u.envMapIntensity),Object.entries(t.uniforms??{}).forEach(([e,t])=>{l[e]=typeof t==`object`&&t&&`value`in t?t:{value:t}});let d=`${t.header}\n${t.vertexHeader??``}\n${r}`,f=`${t.header}\n${t.fragmentHeader??``}\n${i}`;for(let[e,n]of Object.entries(t.vertex??{}))d=d.replace(e,`${e}\n${n}`);for(let[e,n]of Object.entries(t.fragment??{}))f=f.replace(e,`${e}\n${n}`);return new o({defines:{...c},uniforms:l,vertexShader:d,fragmentShader:f,lights:!0,fog:!!t.material?.fog})}function N(e,t,n,r,i){let a=new c,o=e*(i+1)*2,s=e*i*2,l=new Float32Array(o*3),u=new Uint32Array(s*3),f=new Float32Array(o*2),p=0,m=0,h=0,g=-(e*t+(e-1)*r)/2;for(let a=0;a<e;a++){let e=g+a*(t+r),o=Math.random()*300,s=Math.random()*300;for(let r=0;r<=i;r++){let a=n*(r/i-.5),c=[e,a,0],d=[e+t,a,0];l.set([...c,...d],p*3);let g=r/i;if(f.set([o,g+s,o+1,g+s],h),r<i){let e=p,t=p+1,n=p+2,r=p+3;u.set([e,t,n,n,t,r],m),m+=6}p+=2,h+=4}}return a.setAttribute(`position`,new d(l,3)),a.setAttribute(`uv`,new d(f,2)),a.setIndex(new d(u,1)),a.computeVertexNormals(),a}var P,F,I,L,R,z,B,V,H;function U(){return(U=e((()=>{O(),v(),P=n(),h(),j(),F=r(),I=({children:e})=>(0,F.jsx)(b,{dpr:[1,2],frameloop:`always`,className:`beams-container`,children:e}),L=e=>{let t=e.replace(`#`,``),n=Number.parseInt(t.slice(0,2),16),r=Number.parseInt(t.slice(2,4),16),i=Number.parseInt(t.slice(4,6),16);return[n/255,r/255,i/255]},R=`
float random (in vec2 st) {
    return fract(sin(dot(st.xy,
                         vec2(12.9898,78.233)))*
        43758.5453123);
}
float noise (in vec2 st) {
    vec2 i = floor(st);
    vec2 f = fract(st);
    float a = random(i);
    float b = random(i + vec2(1.0, 0.0));
    float c = random(i + vec2(0.0, 1.0));
    float d = random(i + vec2(1.0, 1.0));
    vec2 u = f * f * (3.0 - 2.0 * f);
    return mix(a, b, u.x) +
           (c - a)* u.y * (1.0 - u.x) +
           (d - b) * u.x * u.y;
}
vec4 permute(vec4 x){return mod(((x*34.0)+1.0)*x, 289.0);}
vec4 taylorInvSqrt(vec4 r){return 1.79284291400159 - 0.85373472095314 * r;}
vec3 fade(vec3 t) {return t*t*t*(t*(t*6.0-15.0)+10.0);}
float cnoise(vec3 P){
  vec3 Pi0 = floor(P);
  vec3 Pi1 = Pi0 + vec3(1.0);
  Pi0 = mod(Pi0, 289.0);
  Pi1 = mod(Pi1, 289.0);
  vec3 Pf0 = fract(P);
  vec3 Pf1 = Pf0 - vec3(1.0);
  vec4 ix = vec4(Pi0.x, Pi1.x, Pi0.x, Pi1.x);
  vec4 iy = vec4(Pi0.yy, Pi1.yy);
  vec4 iz0 = Pi0.zzzz;
  vec4 iz1 = Pi1.zzzz;
  vec4 ixy = permute(permute(ix) + iy);
  vec4 ixy0 = permute(ixy + iz0);
  vec4 ixy1 = permute(ixy + iz1);
  vec4 gx0 = ixy0 / 7.0;
  vec4 gy0 = fract(floor(gx0) / 7.0) - 0.5;
  gx0 = fract(gx0);
  vec4 gz0 = vec4(0.5) - abs(gx0) - abs(gy0);
  vec4 sz0 = step(gz0, vec4(0.0));
  gx0 -= sz0 * (step(0.0, gx0) - 0.5);
  gy0 -= sz0 * (step(0.0, gy0) - 0.5);
  vec4 gx1 = ixy1 / 7.0;
  vec4 gy1 = fract(floor(gx1) / 7.0) - 0.5;
  gx1 = fract(gx1);
  vec4 gz1 = vec4(0.5) - abs(gx1) - abs(gy1);
  vec4 sz1 = step(gz1, vec4(0.0));
  gx1 -= sz1 * (step(0.0, gx1) - 0.5);
  gy1 -= sz1 * (step(0.0, gy1) - 0.5);
  vec3 g000 = vec3(gx0.x,gy0.x,gz0.x);
  vec3 g100 = vec3(gx0.y,gy0.y,gz0.y);
  vec3 g010 = vec3(gx0.z,gy0.z,gz0.z);
  vec3 g110 = vec3(gx0.w,gy0.w,gz0.w);
  vec3 g001 = vec3(gx1.x,gy1.x,gz1.x);
  vec3 g101 = vec3(gx1.y,gy1.y,gz1.y);
  vec3 g011 = vec3(gx1.z,gy1.z,gz1.z);
  vec3 g111 = vec3(gx1.w,gy1.w,gz1.w);
  vec4 norm0 = taylorInvSqrt(vec4(dot(g000,g000),dot(g010,g010),dot(g100,g100),dot(g110,g110)));
  g000 *= norm0.x; g010 *= norm0.y; g100 *= norm0.z; g110 *= norm0.w;
  vec4 norm1 = taylorInvSqrt(vec4(dot(g001,g001),dot(g011,g011),dot(g101,g101),dot(g111,g111)));
  g001 *= norm1.x; g011 *= norm1.y; g101 *= norm1.z; g111 *= norm1.w;
  float n000 = dot(g000, Pf0);
  float n100 = dot(g100, vec3(Pf1.x,Pf0.yz));
  float n010 = dot(g010, vec3(Pf0.x,Pf1.y,Pf0.z));
  float n110 = dot(g110, vec3(Pf1.xy,Pf0.z));
  float n001 = dot(g001, vec3(Pf0.xy,Pf1.z));
  float n101 = dot(g101, vec3(Pf1.x,Pf0.y,Pf1.z));
  float n011 = dot(g011, vec3(Pf0.x,Pf1.yz));
  float n111 = dot(g111, Pf1);
  vec3 fade_xyz = fade(Pf0);
  vec4 n_z = mix(vec4(n000,n100,n010,n110),vec4(n001,n101,n011,n111),fade_xyz.z);
  vec2 n_yz = mix(n_z.xy,n_z.zw,fade_xyz.y);
  float n_xyz = mix(n_yz.x,n_yz.y,fade_xyz.x);
  return 2.2 * n_xyz;
}
`,z=({beamWidth:e=2,beamHeight:t=15,beamNumber:n=12,lightColor:r=`#ffffff`,speed:a=2,noiseIntensity:o=1.75,scale:s=.2,rotation:c=0})=>{let l=(0,P.useRef)(null),u=(0,P.useMemo)(()=>M(i,{header:`
  varying vec3 vEye;
  varying float vNoise;
  varying vec2 vUv;
  varying vec3 vPosition;
  uniform float time;
  uniform float uSpeed;
  uniform float uNoiseIntensity;
  uniform float uScale;
  ${R}`,vertexHeader:`
  float getPos(vec3 pos) {
    vec3 noisePos =
      vec3(pos.x * 0., pos.y - uv.y, pos.z + time * uSpeed * 3.) * uScale;
    return cnoise(noisePos);
  }
  vec3 getCurrentPos(vec3 pos) {
    vec3 newpos = pos;
    newpos.z += getPos(pos);
    return newpos;
  }
  vec3 getNormal(vec3 pos) {
    vec3 curpos = getCurrentPos(pos);
    vec3 nextposX = getCurrentPos(pos + vec3(0.01, 0.0, 0.0));
    vec3 nextposZ = getCurrentPos(pos + vec3(0.0, -0.01, 0.0));
    vec3 tangentX = normalize(nextposX - curpos);
    vec3 tangentZ = normalize(nextposZ - curpos);
    return normalize(cross(tangentZ, tangentX));
  }`,fragmentHeader:``,vertex:{"#include <begin_vertex>":`transformed.z += getPos(transformed.xyz);`,"#include <beginnormal_vertex>":`objectNormal = getNormal(position.xyz);`},fragment:{"#include <dithering_fragment>":`
    float randomNoise = noise(gl_FragCoord.xy);
    gl_FragColor.rgb -= randomNoise / 15. * uNoiseIntensity;`},material:{fog:!0},uniforms:{diffuse:new f(...L(`#000000`)),time:{shared:!0,mixed:!0,linked:!0,value:0},roughness:.3,metalness:.3,uSpeed:{shared:!0,mixed:!0,linked:!0,value:a},envMapIntensity:10,uNoiseIntensity:o,uScale:s}}),[a,o,s]);return(0,F.jsxs)(I,{children:[(0,F.jsxs)(`group`,{rotation:[0,0,k(c)],children:[(0,F.jsx)(V,{ref:l,material:u,count:n,width:e,height:t}),(0,F.jsx)(H,{color:r,position:[0,3,10]})]}),(0,F.jsx)(`ambientLight`,{intensity:1}),(0,F.jsx)(`color`,{attach:`background`,args:[`#000000`]}),(0,F.jsx)(D,{makeDefault:!0,position:[0,0,20],fov:30})]})},B=(0,P.forwardRef)(({material:e,width:t,count:n,height:r},i)=>{let a=(0,P.useRef)(null);(0,P.useImperativeHandle)(i,()=>a.current);let o=(0,P.useMemo)(()=>N(n,t,r,0,100),[n,t,r]);return _((e,t)=>{a.current.material.uniforms.time.value+=.1*t}),(0,F.jsx)(`mesh`,{ref:a,geometry:o,material:e})}),B.displayName=`MergedPlanes`,V=(0,P.forwardRef)((e,t)=>(0,F.jsx)(B,{ref:t,material:e.material,width:e.width,count:e.count,height:e.height})),V.displayName=`PlaneNoise`,H=({position:e,color:t})=>{let n=(0,P.useRef)(null);return(0,P.useEffect)(()=>{if(!n.current)return;let e=n.current.shadow.camera;e.top=24,e.bottom=-24,e.left=-24,e.right=24,e.far=64,n.current.shadow.bias=-.004},[]),(0,F.jsx)(`directionalLight`,{ref:n,color:t,intensity:1,position:e})}})))()}U();export{z as default};