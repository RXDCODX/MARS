import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{A as r,L as i,V as a,X as o,at as s,c,lt as l,ot as u,q as d,ut as f}from"./three.module-Ds0sCxVj.js";function p(e){let t=e.trim();t.startsWith(`#`)&&(t=t.slice(1));let n=255,r=255,i=255;return t.length===3?(n=Number.parseInt(t[0]+t[0],16),r=Number.parseInt(t[1]+t[1],16),i=Number.parseInt(t[2]+t[2],16)):t.length===6&&(n=Number.parseInt(t.slice(0,2),16),r=Number.parseInt(t.slice(2,4),16),i=Number.parseInt(t.slice(4,6),16)),new u(n/255,r/255,i/255)}function m({linesGradient:e,enabledWaves:t=[`top`,`middle`,`bottom`],lineCount:n=[6],lineDistance:f=[5],topWavePosition:m,middleWavePosition:b,bottomWavePosition:x={x:2,y:-.7,rotate:-1},animationSpeed:S=1,interactive:C=!0,bendRadius:w=5,bendStrength:T=-.5,mouseDamping:E=.05,parallax:D=!0,parallaxStrength:O=.2,mixBlendMode:k=`screen`}){let A=(0,h.useRef)(null),j=(0,h.useRef)(new s(-1e3,-1e3)),M=(0,h.useRef)(new s(-1e3,-1e3)),N=(0,h.useRef)(0),P=(0,h.useRef)(0),F=(0,h.useRef)(new s(0,0)),I=(0,h.useRef)(new s(0,0)),L=e=>typeof n==`number`?n:t.includes(e)?n[t.indexOf(e)]??6:0,R=e=>typeof f==`number`?f:t.includes(e)?f[t.indexOf(e)]??.1:.1,z=t.includes(`top`)?L(`top`):0,B=t.includes(`middle`)?L(`middle`):0,V=t.includes(`bottom`)?L(`bottom`):0,H=t.includes(`top`)?R(`top`)*.01:.01,U=t.includes(`middle`)?R(`middle`)*.01:.01,W=t.includes(`bottom`)?R(`bottom`)*.01:.01;return(0,h.useEffect)(()=>{let n=A.current;if(!n)return;let f=!0,h=new d,g=new i(-1,1,1,-1,0,1);g.position.z=1;let k=new l({antialias:!0,alpha:!1});k.setPixelRatio(Math.min(window.devicePixelRatio||1,2)),k.domElement.style.width=`100%`,k.domElement.style.height=`100%`,n.append(k.domElement);let L={iTime:{value:0},iResolution:{value:new u(1,1,1)},animationSpeed:{value:S},enableTop:{value:t.includes(`top`)},enableMiddle:{value:t.includes(`middle`)},enableBottom:{value:t.includes(`bottom`)},topLineCount:{value:z},middleLineCount:{value:B},bottomLineCount:{value:V},topLineDistance:{value:H},middleLineDistance:{value:U},bottomLineDistance:{value:W},topWavePosition:{value:new u(m?.x??10,m?.y??.5,m?.rotate??-.4)},middleWavePosition:{value:new u(b?.x??5,b?.y??0,b?.rotate??.2)},bottomWavePosition:{value:new u(x?.x??2,x?.y??-.7,x?.rotate??.4)},iMouse:{value:new s(-1e3,-1e3)},interactive:{value:C},bendRadius:{value:w},bendStrength:{value:T},bendInfluence:{value:0},parallax:{value:D},parallaxStrength:{value:O},parallaxOffset:{value:new s(0,0)},lineGradient:{value:Array.from({length:y},()=>new u(1,1,1))},lineGradientCount:{value:0}};if(e&&e.length>0){let t=e.slice(0,y);L.lineGradientCount.value=t.length,t.forEach((e,t)=>{let n=p(e);L.lineGradient.value[t].set(n.x,n.y,n.z)})}let R=new o({uniforms:L,vertexShader:_,fragmentShader:v}),G=new a(2,2),K=new r(G,R);h.add(K);let q=new c,J=()=>{let e=A.current,t=e.clientWidth||1,n=e.clientHeight||1;k.setSize(t,n,!1);let r=k.domElement.width,i=k.domElement.height;L.iResolution.value.set(r,i,1)};J();let Y=typeof ResizeObserver>`u`?null:new ResizeObserver(()=>{f&&J()});Y&&Y.observe(n);let X=e=>{let t=k.domElement.getBoundingClientRect(),n=e.clientX-t.left,r=e.clientY-t.top,i=k.getPixelRatio();if(j.current.set(n*i,(t.height-r)*i),N.current=1,D){let e=t.width/2,i=t.height/2,a=(n-e)/t.width,o=-(r-i)/t.height;F.current.set(a*O,o*O)}},Z=()=>{N.current=0};C&&(k.domElement.addEventListener(`pointermove`,X),k.domElement.addEventListener(`pointerleave`,Z));let Q=0,$=()=>{f&&(L.iTime.value=q.getElapsedTime(),C&&(M.current.lerp(j.current,E),L.iMouse.value.copy(M.current),P.current+=(N.current-P.current)*E,L.bendInfluence.value=P.current),D&&(I.current.lerp(F.current,E),L.parallaxOffset.value.copy(I.current)),k.render(h,g),Q=requestAnimationFrame($))};return $(),()=>{f=!1,cancelAnimationFrame(Q),Y&&Y.disconnect(),C&&(k.domElement.removeEventListener(`pointermove`,X),k.domElement.removeEventListener(`pointerleave`,Z)),G.dispose(),R.dispose(),k.dispose(),k.forceContextLoss(),k.domElement.parentElement&&k.domElement.remove()}},[e,t,n,f,m,b,x,S,C,w,T,E,D,O]),(0,g.jsx)(`div`,{ref:A,className:`floating-lines-container`,style:{mixBlendMode:k}})}var h,g,_,v,y;function b(){return(b=e((()=>{h=t(),f(),g=n(),_=`
precision highp float;

void main() {
  gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
}
`,v=`
precision highp float;

uniform float iTime;
uniform vec3  iResolution;
uniform float animationSpeed;

uniform bool enableTop;
uniform bool enableMiddle;
uniform bool enableBottom;

uniform int topLineCount;
uniform int middleLineCount;
uniform int bottomLineCount;

uniform float topLineDistance;
uniform float middleLineDistance;
uniform float bottomLineDistance;

uniform vec3 topWavePosition;
uniform vec3 middleWavePosition;
uniform vec3 bottomWavePosition;

uniform vec2 iMouse;
uniform bool interactive;
uniform float bendRadius;
uniform float bendStrength;
uniform float bendInfluence;

uniform bool parallax;
uniform float parallaxStrength;
uniform vec2 parallaxOffset;

uniform vec3 lineGradient[8];
uniform int lineGradientCount;

const vec3 BLACK = vec3(0.0);
const vec3 PINK  = vec3(233.0, 71.0, 245.0) / 255.0;
const vec3 BLUE  = vec3(47.0,  75.0, 162.0) / 255.0;

mat2 rotate(float r) {
  return mat2(cos(r), sin(r), -sin(r), cos(r));
}

vec3 background_color(vec2 uv) {
  vec3 col = vec3(0.0);

  float y = sin(uv.x - 0.2) * 0.3 - 0.1;
  float m = uv.y - y;

  col += mix(BLUE, BLACK, smoothstep(0.0, 1.0, abs(m)));
  col += mix(PINK, BLACK, smoothstep(0.0, 1.0, abs(m - 0.8)));
  return col * 0.5;
}

vec3 getLineColor(float t, vec3 baseColor) {
  if (lineGradientCount <= 0) {
    return baseColor;
  }

  vec3 gradientColor;
  
  if (lineGradientCount == 1) {
    gradientColor = lineGradient[0];
  } else {
    float clampedT = clamp(t, 0.0, 0.9999);
    float scaled = clampedT * float(lineGradientCount - 1);
    int idx = int(floor(scaled));
    float f = fract(scaled);
    int idx2 = min(idx + 1, lineGradientCount - 1);

    vec3 c1 = lineGradient[idx];
    vec3 c2 = lineGradient[idx2];
    
    gradientColor = mix(c1, c2, f);
  }
  
  return gradientColor * 0.5;
}

  float wave(vec2 uv, float offset, vec2 screenUv, vec2 mouseUv, bool shouldBend) {
  float time = iTime * animationSpeed;

  float x_offset   = offset;
  float x_movement = time * 0.1;
  float amp        = sin(offset + time * 0.2) * 0.3;
  float y          = sin(uv.x + x_offset + x_movement) * amp;

  if (shouldBend) {
    vec2 d = screenUv - mouseUv;
    float influence = exp(-dot(d, d) * bendRadius); // radial falloff around cursor
    float bendOffset = (mouseUv.y - screenUv.y) * influence * bendStrength * bendInfluence;
    y += bendOffset;
  }

  float m = uv.y - y;
  return 0.0175 / max(abs(m) + 0.01, 1e-3) + 0.01;
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
  vec2 baseUv = (2.0 * fragCoord - iResolution.xy) / iResolution.y;
  baseUv.y *= -1.0;
  
  if (parallax) {
    baseUv += parallaxOffset;
  }

  vec3 col = vec3(0.0);

  vec3 b = lineGradientCount > 0 ? vec3(0.0) : background_color(baseUv);

  vec2 mouseUv = vec2(0.0);
  if (interactive) {
    mouseUv = (2.0 * iMouse - iResolution.xy) / iResolution.y;
    mouseUv.y *= -1.0;
  }
  
  if (enableBottom) {
    for (int i = 0; i < bottomLineCount; ++i) {
      float fi = float(i);
      float t = fi / max(float(bottomLineCount - 1), 1.0);
      vec3 lineCol = getLineColor(t, b);
      
      float angle = bottomWavePosition.z * log(length(baseUv) + 1.0);
      vec2 ruv = baseUv * rotate(angle);
      col += lineCol * wave(
        ruv + vec2(bottomLineDistance * fi + bottomWavePosition.x, bottomWavePosition.y),
        1.5 + 0.2 * fi,
        baseUv,
        mouseUv,
        interactive
      ) * 0.2;
    }
  }

  if (enableMiddle) {
    for (int i = 0; i < middleLineCount; ++i) {
      float fi = float(i);
      float t = fi / max(float(middleLineCount - 1), 1.0);
      vec3 lineCol = getLineColor(t, b);
      
      float angle = middleWavePosition.z * log(length(baseUv) + 1.0);
      vec2 ruv = baseUv * rotate(angle);
      col += lineCol * wave(
        ruv + vec2(middleLineDistance * fi + middleWavePosition.x, middleWavePosition.y),
        2.0 + 0.15 * fi,
        baseUv,
        mouseUv,
        interactive
      );
    }
  }

  if (enableTop) {
    for (int i = 0; i < topLineCount; ++i) {
      float fi = float(i);
      float t = fi / max(float(topLineCount - 1), 1.0);
      vec3 lineCol = getLineColor(t, b);
      
      float angle = topWavePosition.z * log(length(baseUv) + 1.0);
      vec2 ruv = baseUv * rotate(angle);
      ruv.x *= -1.0;
      col += lineCol * wave(
        ruv + vec2(topLineDistance * fi + topWavePosition.x, topWavePosition.y),
        1.0 + 0.2 * fi,
        baseUv,
        mouseUv,
        interactive
      ) * 0.1;
    }
  }

  fragColor = vec4(col, 1.0);
}

void main() {
  vec4 color = vec4(0.0);
  mainImage(color, gl_FragCoord.xy);
  gl_FragColor = color;
}
`,y=8})))()}b();export{m as default};