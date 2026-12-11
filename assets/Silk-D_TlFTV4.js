import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{l as i,ut as a}from"./three.module-Ds0sCxVj.js";import{a as o,n as s,o as c,t as l}from"./react-three-fiber.esm-BBeAVX3b.js";var u,d,f,p,m,h,g;function _(){return(_=e((()=>{s(),u=t(n(),1),a(),d=r(),f=e=>{let t=e.replace(`#`,``);return[Number.parseInt(t.slice(0,2),16)/255,Number.parseInt(t.slice(2,4),16)/255,Number.parseInt(t.slice(4,6),16)/255]},p=`
varying vec2 vUv;
varying vec3 vPosition;

void main() {
  vPosition = position;
  vUv = uv;
  gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
}
`,m=`
varying vec2 vUv;
varying vec3 vPosition;

uniform float uTime;
uniform vec3  uColor;
uniform float uSpeed;
uniform float uScale;
uniform float uRotation;
uniform float uNoiseIntensity;

const float e = 2.71828182845904523536;

float noise(vec2 texCoord) {
  float G = e;
  vec2  r = (G * sin(G * texCoord));
  return fract(r.x * r.y * (1.0 + texCoord.x));
}

vec2 rotateUvs(vec2 uv, float angle) {
  float c = cos(angle);
  float s = sin(angle);
  mat2  rot = mat2(c, -s, s, c);
  return rot * uv;
}

void main() {
  float rnd        = noise(gl_FragCoord.xy);
  vec2  uv         = rotateUvs(vUv * uScale, uRotation);
  vec2  tex        = uv * uScale;
  float tOffset    = uSpeed * uTime;

  tex.y += 0.03 * sin(8.0 * tex.x - tOffset);

  float pattern = 0.6 +
                  0.4 * sin(5.0 * (tex.x + tex.y +
                                   cos(3.0 * tex.x + 5.0 * tex.y) +
                                   0.02 * tOffset) +
                           sin(20.0 * (tex.x + tex.y - 0.1 * tOffset)));

  vec4 col = vec4(uColor, 1.0) * vec4(pattern) - rnd / 15.0 * uNoiseIntensity;
  col.a = 1.0;
  gl_FragColor = col;
}
`,h=(0,u.forwardRef)(({uniforms:e},t)=>{let{viewport:n}=c();return(0,u.useLayoutEffect)(()=>{let e=t;e.current&&e.current.scale.set(n.width,n.height,1)},[t,n]),o((e,n)=>{let r=t;if(r.current){let e=r.current.material;e.uniforms.uTime.value+=.1*n}}),(0,d.jsxs)(`mesh`,{ref:t,children:[(0,d.jsx)(`planeGeometry`,{args:[1,1,1,1]}),(0,d.jsx)(`shaderMaterial`,{uniforms:e,vertexShader:p,fragmentShader:m})]})}),h.displayName=`SilkPlane`,g=({speed:e=5,scale:t=1,color:n=`#7B7481`,noiseIntensity:r=1.5,rotation:a=0})=>{let o=(0,u.useRef)(null),s=(0,u.useMemo)(()=>({uSpeed:{value:e},uScale:{value:t},uNoiseIntensity:{value:r},uColor:{value:new i(...f(n))},uRotation:{value:a},uTime:{value:0}}),[e,t,r,n,a]);return(0,d.jsx)(l,{dpr:[1,2],frameloop:`always`,children:(0,d.jsx)(h,{ref:o,uniforms:s})})}})))()}_();export{g as default};