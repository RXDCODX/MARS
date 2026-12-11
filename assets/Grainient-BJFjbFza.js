import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Triangle-BqXXcY-2.js";var f,p,m,h,g,_;function v(){return(v=e((()=>{o(),l(),i(),u(),f=t(n(),1),p=r(),m=e=>{let t=/^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(e);return t?[Number.parseInt(t[1],16)/255,Number.parseInt(t[2],16)/255,Number.parseInt(t[3],16)/255]:[1,1,1]},h=`#version 300 es
in vec2 position;
void main() {
  gl_Position = vec4(position, 0.0, 1.0);
}
`,g=`#version 300 es
precision highp float;
uniform vec2 iResolution;
uniform float iTime;
uniform float uTimeSpeed;
uniform float uColorBalance;
uniform float uWarpStrength;
uniform float uWarpFrequency;
uniform float uWarpSpeed;
uniform float uWarpAmplitude;
uniform float uBlendAngle;
uniform float uBlendSoftness;
uniform float uRotationAmount;
uniform float uNoiseScale;
uniform float uGrainAmount;
uniform float uGrainScale;
uniform float uGrainAnimated;
uniform float uContrast;
uniform float uGamma;
uniform float uSaturation;
uniform vec2 uCenterOffset;
uniform float uZoom;
uniform vec3 uColor1;
uniform vec3 uColor2;
uniform vec3 uColor3;
out vec4 fragColor;
#define S(a,b,t) smoothstep(a,b,t)
mat2 Rot(float a){float s=sin(a),c=cos(a);return mat2(c,-s,s,c);} 
vec2 hash(vec2 p){p=vec2(dot(p,vec2(2127.1,81.17)),dot(p,vec2(1269.5,283.37)));return fract(sin(p)*43758.5453);} 
float noise(vec2 p){vec2 i=floor(p),f=fract(p),u=f*f*(3.0-2.0*f);float n=mix(mix(dot(-1.0+2.0*hash(i+vec2(0.0,0.0)),f-vec2(0.0,0.0)),dot(-1.0+2.0*hash(i+vec2(1.0,0.0)),f-vec2(1.0,0.0)),u.x),mix(dot(-1.0+2.0*hash(i+vec2(0.0,1.0)),f-vec2(0.0,1.0)),dot(-1.0+2.0*hash(i+vec2(1.0,1.0)),f-vec2(1.0,1.0)),u.x),u.y);return 0.5+0.5*n;}
void mainImage(out vec4 o, vec2 C){
  float t=iTime*uTimeSpeed;
  vec2 uv=C/iResolution.xy;
  float ratio=iResolution.x/iResolution.y;
  vec2 tuv=uv-0.5+uCenterOffset;
  tuv/=max(uZoom,0.001);

  float degree=noise(vec2(t*0.1,tuv.x*tuv.y)*uNoiseScale);
  tuv.y*=1.0/ratio;
  tuv*=Rot(radians((degree-0.5)*uRotationAmount+180.0));
  tuv.y*=ratio;

  float frequency=uWarpFrequency;
  float ws=max(uWarpStrength,0.001);
  float amplitude=uWarpAmplitude/ws;
  float warpTime=t*uWarpSpeed;
  tuv.x+=sin(tuv.y*frequency+warpTime)/amplitude;
  tuv.y+=sin(tuv.x*(frequency*1.5)+warpTime)/(amplitude*0.5);

  vec3 colLav=uColor1;
  vec3 colOrg=uColor2;
  vec3 colDark=uColor3;
  float b=uColorBalance;
  float s=max(uBlendSoftness,0.0);
  mat2 blendRot=Rot(radians(uBlendAngle));
  float blendX=(tuv*blendRot).x;
  float edge0=-0.3-b-s;
  float edge1=0.2-b+s;
  float v0=0.5-b+s;
  float v1=-0.3-b-s;
  vec3 layer1=mix(colDark,colOrg,S(edge0,edge1,blendX));
  vec3 layer2=mix(colOrg,colLav,S(edge0,edge1,blendX));
  vec3 col=mix(layer1,layer2,S(v0,v1,tuv.y));

  vec2 grainUv=uv*max(uGrainScale,0.001);
  if(uGrainAnimated>0.5){grainUv+=vec2(iTime*0.05);} 
  float grain=fract(sin(dot(grainUv,vec2(12.9898,78.233)))*43758.5453);
  col+=(grain-0.5)*uGrainAmount;

  col=(col-0.5)*uContrast+0.5;
  float luma=dot(col,vec3(0.2126,0.7152,0.0722));
  col=mix(vec3(luma),col,uSaturation);
  col=pow(max(col,0.0),vec3(1.0/max(uGamma,0.001)));
  col=clamp(col,0.0,1.0);

  o=vec4(col,1.0);
}
void main(){
  vec4 o=vec4(0.0);
  mainImage(o,gl_FragCoord.xy);
  fragColor=o;
}
`,_=({timeSpeed:e=.25,colorBalance:t=0,warpStrength:n=1,warpFrequency:r=5,warpSpeed:i=2,warpAmplitude:o=50,blendAngle:l=0,blendSoftness:u=.05,rotationAmount:_=500,noiseScale:v=2,grainAmount:y=.1,grainScale:b=2,grainAnimated:x=!1,contrast:S=1.5,gamma:C=1,saturation:w=1,centerX:T=0,centerY:E=0,zoom:D=.9,color1:O=`#FF9FFC`,color2:k=`#5227FF`,color3:A=`#B19EEF`,className:j=``})=>{let M=(0,f.useRef)(null);return(0,f.useEffect)(()=>{if(!M.current)return;let f=new s({webgl:2,alpha:!0,antialias:!1,dpr:Math.min(window.devicePixelRatio||1,2)}),p=f.gl,j=p.canvas;j.style.width=`100%`,j.style.height=`100%`,j.style.display=`block`;let N=M.current;N.append(j);let P=new d(p),F=new a(p,{vertex:h,fragment:g,uniforms:{iTime:{value:0},iResolution:{value:new Float32Array([1,1])},uTimeSpeed:{value:e},uColorBalance:{value:t},uWarpStrength:{value:n},uWarpFrequency:{value:r},uWarpSpeed:{value:i},uWarpAmplitude:{value:o},uBlendAngle:{value:l},uBlendSoftness:{value:u},uRotationAmount:{value:_},uNoiseScale:{value:v},uGrainAmount:{value:y},uGrainScale:{value:b},uGrainAnimated:{value:+!!x},uContrast:{value:S},uGamma:{value:C},uSaturation:{value:w},uCenterOffset:{value:new Float32Array([T,E])},uZoom:{value:D},uColor1:{value:new Float32Array(m(O))},uColor2:{value:new Float32Array(m(k))},uColor3:{value:new Float32Array(m(A))}}}),I=new c(p,{geometry:P,program:F}),L=()=>{let e=N.getBoundingClientRect(),t=Math.max(1,Math.floor(e.width)),n=Math.max(1,Math.floor(e.height));f.setSize(t,n);let r=F.uniforms.iResolution.value;r[0]=p.drawingBufferWidth,r[1]=p.drawingBufferHeight},R=new ResizeObserver(L);R.observe(N),L();let z=0,B=performance.now(),V=e=>{F.uniforms.iTime.value=(e-B)*.001,f.render({scene:I}),z=requestAnimationFrame(V)};return z=requestAnimationFrame(V),()=>{cancelAnimationFrame(z),R.disconnect();try{j.remove()}catch{}}},[e,t,n,r,i,o,l,u,_,v,y,b,x,S,C,w,T,E,D,O,k,A]),(0,p.jsx)(`div`,{ref:M,className:`grainient-container ${j}`.trim()})}})))()}v();export{_ as default};