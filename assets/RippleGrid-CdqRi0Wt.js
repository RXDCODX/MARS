import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{c as r,l as i,n as a,s as o,t as s,u as c}from"./Mesh-TPr2zwf7.js";import{n as l,t as u}from"./Triangle-BqXXcY-2.js";var d,f,p;function m(){return(m=e((()=>{a(),c(),r(),l(),d=t(),f=n(),p=({enableRainbow:e=!1,gridColor:t=`#ffffff`,rippleIntensity:n=.05,gridSize:r=10,gridThickness:a=15,fadeDistance:c=1.5,vignetteStrength:l=2,glowIntensity:p=.1,opacity:m=1,gridRotation:h=0,mouseInteraction:g=!0,mouseInteractionRadius:_=1})=>{let v=(0,d.useRef)(null),y=(0,d.useRef)({x:.5,y:.5}),b=(0,d.useRef)({x:.5,y:.5}),x=(0,d.useRef)(0),S=(0,d.useRef)(null);return(0,d.useEffect)(()=>{if(!v.current)return;let d=e=>{let t=/^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(e);return t?[Number.parseInt(t[1],16)/255,Number.parseInt(t[2],16)/255,Number.parseInt(t[3],16)/255]:[1,1,1]},f=new o({dpr:Math.min(window.devicePixelRatio,2),alpha:!0}),C=f.gl;C.enable(C.BLEND),C.blendFunc(C.SRC_ALPHA,C.ONE_MINUS_SRC_ALPHA),C.canvas.style.width=`100%`,C.canvas.style.height=`100%`,v.current.append(C.canvas);let w={iTime:{value:0},iResolution:{value:[1,1]},enableRainbow:{value:e},gridColor:{value:d(t)},rippleIntensity:{value:n},gridSize:{value:r},gridThickness:{value:a},fadeDistance:{value:c},vignetteStrength:{value:l},glowIntensity:{value:p},opacity:{value:m},gridRotation:{value:h},mouseInteraction:{value:g},mousePosition:{value:[.5,.5]},mouseInfluence:{value:0},mouseInteractionRadius:{value:_}};S.current=w;let T=new u(C),E=new i(C,{vertex:`
attribute vec2 position;
varying vec2 vUv;
void main() {
    vUv = position * 0.5 + 0.5;
    gl_Position = vec4(position, 0.0, 1.0);
}`,fragment:`precision highp float;
uniform float iTime;
uniform vec2 iResolution;
uniform bool enableRainbow;
uniform vec3 gridColor;
uniform float rippleIntensity;
uniform float gridSize;
uniform float gridThickness;
uniform float fadeDistance;
uniform float vignetteStrength;
uniform float glowIntensity;
uniform float opacity;
uniform float gridRotation;
uniform bool mouseInteraction;
uniform vec2 mousePosition;
uniform float mouseInfluence;
uniform float mouseInteractionRadius;
varying vec2 vUv;

float pi = 3.141592;

mat2 rotate(float angle) {
    float s = sin(angle);
    float c = cos(angle);
    return mat2(c, -s, s, c);
}

void main() {
    vec2 uv = vUv * 2.0 - 1.0;
    uv.x *= iResolution.x / iResolution.y;

    if (gridRotation != 0.0) {
        uv = rotate(gridRotation * pi / 180.0) * uv;
    }

    float dist = length(uv);
    float func = sin(pi * (iTime - dist));
    vec2 rippleUv = uv + uv * func * rippleIntensity;

    if (mouseInteraction && mouseInfluence > 0.0) {
        vec2 mouseUv = (mousePosition * 2.0 - 1.0);
        mouseUv.x *= iResolution.x / iResolution.y;
        float mouseDist = length(uv - mouseUv);
        
        float influence = mouseInfluence * exp(-mouseDist * mouseDist / (mouseInteractionRadius * mouseInteractionRadius));
        
        float mouseWave = sin(pi * (iTime * 2.0 - mouseDist * 3.0)) * influence;
        rippleUv += normalize(uv - mouseUv) * mouseWave * rippleIntensity * 0.3;
    }

    vec2 a = sin(gridSize * 0.5 * pi * rippleUv - pi / 2.0);
    vec2 b = abs(a);

    float aaWidth = 0.5;
    vec2 smoothB = vec2(
        smoothstep(0.0, aaWidth, b.x),
        smoothstep(0.0, aaWidth, b.y)
    );

    vec3 color = vec3(0.0);
    color += exp(-gridThickness * smoothB.x * (0.8 + 0.5 * sin(pi * iTime)));
    color += exp(-gridThickness * smoothB.y);
    color += 0.5 * exp(-(gridThickness / 4.0) * sin(smoothB.x));
    color += 0.5 * exp(-(gridThickness / 3.0) * smoothB.y);

    if (glowIntensity > 0.0) {
        color += glowIntensity * exp(-gridThickness * 0.5 * smoothB.x);
        color += glowIntensity * exp(-gridThickness * 0.5 * smoothB.y);
    }

    float ddd = exp(-2.0 * clamp(pow(dist, fadeDistance), 0.0, 1.0));
    
    vec2 vignetteCoords = vUv - 0.5;
    float vignetteDistance = length(vignetteCoords);
    float vignette = 1.0 - pow(vignetteDistance * 2.0, vignetteStrength);
    vignette = clamp(vignette, 0.0, 1.0);
    
    vec3 t;
    if (enableRainbow) {
        t = vec3(
            uv.x * 0.5 + 0.5 * sin(iTime),
            uv.y * 0.5 + 0.5 * cos(iTime),
            pow(cos(iTime), 4.0)
        ) + 0.5;
    } else {
        t = gridColor;
    }

    float finalFade = ddd * vignette;
    float alpha = length(color) * finalFade * opacity;
    gl_FragColor = vec4(color * t * finalFade * opacity, alpha);
}`,uniforms:w}),D=new s(C,{geometry:T,program:E}),O=()=>{let{clientWidth:e,clientHeight:t}=v.current;f.setSize(e,t),w.iResolution.value=[e,t]},k=e=>{if(!g||!v.current)return;let t=v.current.getBoundingClientRect(),n=(e.clientX-t.left)/t.width,r=1-(e.clientY-t.top)/t.height;b.current={x:n,y:r}},A=()=>{g&&(x.current=1)},j=()=>{g&&(x.current=0)};window.addEventListener(`resize`,O),g&&(v.current.addEventListener(`mousemove`,k),v.current.addEventListener(`mouseenter`,A),v.current.addEventListener(`mouseleave`,j)),O();let M=e=>{w.iTime.value=e*.001;let t=.1;y.current.x+=(b.current.x-y.current.x)*t,y.current.y+=(b.current.y-y.current.y)*t;let n=w.mouseInfluence.value,r=x.current;w.mouseInfluence.value+=(r-n)*.05,w.mousePosition.value=[y.current.x,y.current.y],f.render({scene:D}),requestAnimationFrame(M)};return requestAnimationFrame(M),()=>{window.removeEventListener(`resize`,O),g&&v.current&&(v.current.removeEventListener(`mousemove`,k),v.current.removeEventListener(`mouseenter`,A),v.current.removeEventListener(`mouseleave`,j)),f.gl.getExtension(`WEBGL_lose_context`)?.loseContext(),v.current?.removeChild(C.canvas)}},[]),(0,d.useEffect)(()=>{if(!S.current)return;let i=e=>{let t=/^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(e);return t?[Number.parseInt(t[1],16)/255,Number.parseInt(t[2],16)/255,Number.parseInt(t[3],16)/255]:[1,1,1]};S.current.enableRainbow.value=e,S.current.gridColor.value=i(t),S.current.rippleIntensity.value=n,S.current.gridSize.value=r,S.current.gridThickness.value=a,S.current.fadeDistance.value=c,S.current.vignetteStrength.value=l,S.current.glowIntensity.value=p,S.current.opacity.value=m,S.current.gridRotation.value=h,S.current.mouseInteraction.value=g,S.current.mouseInteractionRadius.value=_},[e,t,n,r,a,c,l,p,m,h,g,_]),(0,f.jsx)(`div`,{ref:v,className:`ripple-grid-container`})}})))()}m();export{p as default};