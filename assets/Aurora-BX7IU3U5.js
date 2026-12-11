import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Color-Cf0iwNvj.js";import{n as d,t as f}from"./Triangle-BqXXcY-2.js";function p(e){let{colorStops:t=[`#5227FF`,`#7cff67`,`#5227FF`],amplitude:n=1,blend:r=.5}=e,a=(0,m.useRef)(e);a.current=e;let c=(0,m.useRef)(null);return(0,m.useEffect)(()=>{let e=c.current;if(!e)return;let l=new o({alpha:!0,premultipliedAlpha:!0,antialias:!0}),d=l.gl;d.clearColor(0,0,0,0),d.enable(d.BLEND),d.blendFunc(d.ONE,d.ONE_MINUS_SRC_ALPHA),d.canvas.style.backgroundColor=`transparent`;let p;function m(){if(!e)return;let t=e.offsetWidth,n=e.offsetHeight;l.setSize(t,n),p&&(p.uniforms.uResolution.value=[t,n])}window.addEventListener(`resize`,m);let h=new f(d);h.attributes.uv&&delete h.attributes.uv;let v=t.map(e=>{let t=new u(e);return[t.r,t.g,t.b]});p=new i(d,{vertex:g,fragment:_,uniforms:{uTime:{value:0},uAmplitude:{value:n},uColorStops:{value:v},uResolution:{value:[e.offsetWidth,e.offsetHeight]},uBlend:{value:r}}});let y=new s(d,{geometry:h,program:p});e.append(d.canvas);let b=0,x=e=>{b=requestAnimationFrame(x);let{time:n=e*.01,speed:i=1}=a.current;if(p){p.uniforms.uTime.value=n*i*.1,p.uniforms.uAmplitude.value=a.current.amplitude??1,p.uniforms.uBlend.value=a.current.blend??r;let e=a.current.colorStops??t;p.uniforms.uColorStops.value=e.map(e=>{let t=new u(e);return[t.r,t.g,t.b]}),l.render({scene:y})}};return b=requestAnimationFrame(x),m(),()=>{cancelAnimationFrame(b),window.removeEventListener(`resize`,m),e&&d.canvas.parentNode===e&&d.canvas.remove(),d.getExtension(`WEBGL_lose_context`)?.loseContext()}},[n]),(0,h.jsx)(`div`,{ref:c,className:`aurora-container`})}var m,h,g,_;function v(){return(v=e((()=>{l(),a(),c(),r(),d(),m=t(),h=n(),g=`#version 300 es
in vec2 position;
void main() {
  gl_Position = vec4(position, 0.0, 1.0);
}
`,_=`#version 300 es
precision highp float;

uniform float uTime;
uniform float uAmplitude;
uniform vec3 uColorStops[3];
uniform vec2 uResolution;
uniform float uBlend;

out vec4 fragColor;

vec3 permute(vec3 x) {
  return mod(((x * 34.0) + 1.0) * x, 289.0);
}

float snoise(vec2 v){
  const vec4 C = vec4(
      0.211324865405187, 0.366025403784439,
      -0.577350269189626, 0.024390243902439
  );
  vec2 i  = floor(v + dot(v, C.yy));
  vec2 x0 = v - i + dot(i, C.xx);
  vec2 i1 = (x0.x > x0.y) ? vec2(1.0, 0.0) : vec2(0.0, 1.0);
  vec4 x12 = x0.xyxy + C.xxzz;
  x12.xy -= i1;
  i = mod(i, 289.0);

  vec3 p = permute(
      permute(i.y + vec3(0.0, i1.y, 1.0))
    + i.x + vec3(0.0, i1.x, 1.0)
  );

  vec3 m = max(
      0.5 - vec3(
          dot(x0, x0),
          dot(x12.xy, x12.xy),
          dot(x12.zw, x12.zw)
      ), 
      0.0
  );
  m = m * m;
  m = m * m;

  vec3 x = 2.0 * fract(p * C.www) - 1.0;
  vec3 h = abs(x) - 0.5;
  vec3 ox = floor(x + 0.5);
  vec3 a0 = x - ox;
  m *= 1.79284291400159 - 0.85373472095314 * (a0*a0 + h*h);

  vec3 g;
  g.x  = a0.x  * x0.x  + h.x  * x0.y;
  g.yz = a0.yz * x12.xz + h.yz * x12.yw;
  return 130.0 * dot(m, g);
}

struct ColorStop {
  vec3 color;
  float position;
};

#define COLOR_RAMP(colors, factor, finalColor) {                int index = 0;                                              for (int i = 0; i < 2; i++) {                                    ColorStop currentColor = colors[i];                         bool isInBetween = currentColor.position <= factor;         index = int(mix(float(index), float(i), float(isInBetween)));   }                                                           ColorStop currentColor = colors[index];                     ColorStop nextColor = colors[index + 1];                    float range = nextColor.position - currentColor.position;   float lerpFactor = (factor - currentColor.position) / range;   finalColor = mix(currentColor.color, nextColor.color, lerpFactor); }

void main() {
  vec2 uv = gl_FragCoord.xy / uResolution;
  
  ColorStop colors[3];
  colors[0] = ColorStop(uColorStops[0], 0.0);
  colors[1] = ColorStop(uColorStops[1], 0.5);
  colors[2] = ColorStop(uColorStops[2], 1.0);
  
  vec3 rampColor;
  COLOR_RAMP(colors, uv.x, rampColor);
  
  float height = snoise(vec2(uv.x * 2.0 + uTime * 0.1, uTime * 0.25)) * 0.5 * uAmplitude;
  height = exp(height);
  height = (uv.y * 2.0 - height + 0.2);
  float intensity = 0.6 * height;
  
  float midPoint = 0.20;
  float auroraAlpha = smoothstep(midPoint - uBlend * 0.5, midPoint + uBlend * 0.5, intensity);
  
  vec3 auroraColor = intensity * rampColor;
  
  fragColor = vec4(auroraColor * auroraAlpha, auroraAlpha);
}
`})))()}v();export{p as default};