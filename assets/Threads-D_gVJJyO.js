import{n as e,o as t}from"./rolldown-runtime-C0FnF6B9.js";import{t as n}from"./react-IpA8Qn9U.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{c as i,l as a,n as o,s,t as c,u as l}from"./Mesh-TPr2zwf7.js";import{n as u,t as d}from"./Color-Cf0iwNvj.js";import{n as f,t as p}from"./Triangle-BqXXcY-2.js";var m,h,g,_,v;function y(){return(y=e((()=>{u(),o(),l(),i(),f(),m=t(n(),1),h=r(),g=`
attribute vec2 position;
attribute vec2 uv;
varying vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = vec4(position, 0.0, 1.0);
}
`,_=`
precision highp float;

uniform float iTime;
uniform vec3 iResolution;
uniform vec3 uColor;
uniform float uAmplitude;
uniform float uDistance;
uniform vec2 uMouse;

#define PI 3.1415926538

const int u_line_count = 40;
const float u_line_width = 7.0;
const float u_line_blur = 10.0;

float Perlin2D(vec2 P) {
    vec2 Pi = floor(P);
    vec4 Pf_Pfmin1 = P.xyxy - vec4(Pi, Pi + 1.0);
    vec4 Pt = vec4(Pi.xy, Pi.xy + 1.0);
    Pt = Pt - floor(Pt * (1.0 / 71.0)) * 71.0;
    Pt += vec2(26.0, 161.0).xyxy;
    Pt *= Pt;
    Pt = Pt.xzxz * Pt.yyww;
    vec4 hash_x = fract(Pt * (1.0 / 951.135664));
    vec4 hash_y = fract(Pt * (1.0 / 642.949883));
    vec4 grad_x = hash_x - 0.49999;
    vec4 grad_y = hash_y - 0.49999;
    vec4 grad_results = inversesqrt(grad_x * grad_x + grad_y * grad_y)
        * (grad_x * Pf_Pfmin1.xzxz + grad_y * Pf_Pfmin1.yyww);
    grad_results *= 1.4142135623730950;
    vec2 blend = Pf_Pfmin1.xy * Pf_Pfmin1.xy * Pf_Pfmin1.xy
               * (Pf_Pfmin1.xy * (Pf_Pfmin1.xy * 6.0 - 15.0) + 10.0);
    vec4 blend2 = vec4(blend, vec2(1.0 - blend));
    return dot(grad_results, blend2.zxzx * blend2.wwyy);
}

float pixel(float count, vec2 resolution) {
    return (1.0 / max(resolution.x, resolution.y)) * count;
}

float lineFn(vec2 st, float width, float perc, float offset, vec2 mouse, float time, float amplitude, float distance) {
    float split_offset = (perc * 0.4);
    float split_point = 0.1 + split_offset;

    float amplitude_normal = smoothstep(split_point, 0.7, st.x);
    float amplitude_strength = 0.5;
    float finalAmplitude = amplitude_normal * amplitude_strength
                           * amplitude * (1.0 + (mouse.y - 0.5) * 0.2);

    float time_scaled = time / 10.0 + (mouse.x - 0.5) * 1.0;
    float blur = smoothstep(split_point, split_point + 0.05, st.x) * perc;

    float xnoise = mix(
        Perlin2D(vec2(time_scaled, st.x + perc) * 2.5),
        Perlin2D(vec2(time_scaled, st.x + time_scaled) * 3.5) / 1.5,
        st.x * 0.3
    );

    float y = 0.5 + (perc - 0.5) * distance + xnoise / 2.0 * finalAmplitude;

    float line_start = smoothstep(
        y + (width / 2.0) + (u_line_blur * pixel(1.0, iResolution.xy) * blur),
        y,
        st.y
    );

    float line_end = smoothstep(
        y,
        y - (width / 2.0) - (u_line_blur * pixel(1.0, iResolution.xy) * blur),
        st.y
    );

    return clamp(
        (line_start - line_end) * (1.0 - smoothstep(0.0, 1.0, pow(perc, 0.3))),
        0.0,
        1.0
    );
}

void mainImage(out vec4 fragColor, in vec2 fragCoord) {
    vec2 uv = fragCoord / iResolution.xy;

    float line_strength = 1.0;
    for (int i = 0; i < u_line_count; i++) {
        float p = float(i) / float(u_line_count);
        line_strength *= (1.0 - lineFn(
            uv,
            u_line_width * pixel(1.0, iResolution.xy) * (1.0 - p),
            p,
            (PI * 1.0) * p,
            uMouse,
            iTime,
            uAmplitude,
            uDistance
        ));
    }

    float colorVal = 1.0 - line_strength;
    fragColor = vec4(uColor * colorVal, colorVal);
}

void main() {
    mainImage(gl_FragColor, gl_FragCoord.xy);
}
`,v=({color:e=[1,1,1],amplitude:t=1,distance:n=0,enableMouseInteraction:r=!1,...i})=>{let o=(0,m.useRef)(null),l=(0,m.useRef)(0);return(0,m.useEffect)(()=>{if(!o.current)return;let i=o.current,u=new s({alpha:!0}),f=u.gl;f.clearColor(0,0,0,0),f.enable(f.BLEND),f.blendFunc(f.SRC_ALPHA,f.ONE_MINUS_SRC_ALPHA),i.append(f.canvas);let m=new p(f),h=new a(f,{vertex:g,fragment:_,uniforms:{iTime:{value:0},iResolution:{value:new d(f.canvas.width,f.canvas.height,f.canvas.width/f.canvas.height)},uColor:{value:new d(...e)},uAmplitude:{value:t},uDistance:{value:n},uMouse:{value:new Float32Array([.5,.5])}}}),v=new c(f,{geometry:m,program:h});function y(){let{clientWidth:e,clientHeight:t}=i;u.setSize(e,t),h.uniforms.iResolution.value.r=e,h.uniforms.iResolution.value.g=t,h.uniforms.iResolution.value.b=e/t}window.addEventListener(`resize`,y),y();let b=[.5,.5],x=[.5,.5];function S(e){let t=i.getBoundingClientRect();x=[(e.clientX-t.left)/t.width,1-(e.clientY-t.top)/t.height]}function C(){x=[.5,.5]}r&&(i.addEventListener(`mousemove`,S),i.addEventListener(`mouseleave`,C));function w(e){if(r){let e=.05;b[0]+=e*(x[0]-b[0]),b[1]+=e*(x[1]-b[1]),h.uniforms.uMouse.value[0]=b[0],h.uniforms.uMouse.value[1]=b[1]}else h.uniforms.uMouse.value[0]=.5,h.uniforms.uMouse.value[1]=.5;h.uniforms.iTime.value=e*.001,u.render({scene:v}),l.current=requestAnimationFrame(w)}return l.current=requestAnimationFrame(w),()=>{l.current&&cancelAnimationFrame(l.current),window.removeEventListener(`resize`,y),r&&(i.removeEventListener(`mousemove`,S),i.removeEventListener(`mouseleave`,C)),i.contains(f.canvas)&&f.canvas.remove(),f.getExtension(`WEBGL_lose_context`)?.loseContext()}},[e,t,n,r]),(0,h.jsx)(`div`,{ref:o,className:`threads-container`,...i})}})))()}y();export{v as default};