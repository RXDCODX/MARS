import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{A as r,C as i,D as a,J as o,V as s,X as c,at as l,b as u,c as d,et as f,g as p,l as m,lt as h,ot as g,q as _,st as v,ut as ee,y,z as b}from"./three.module-Ds0sCxVj.js";import{a as te,d as ne,f as re,l as ie,o as x,t as ae,u as S}from"./build-R9yAX1BM.js";function C(e){return Math.sin(e)*.5+.5}function w(e){return Array.isArray(e)?Math.random()*(e[1]-e[0])+e[0]:Math.random()*e}function T(e){return Array.isArray(e)?e[Math.floor(Math.random()*e.length)]:e}function E(e,t,n=.1,r=.001){let i=(t-e)*n;return Math.abs(i)<r&&(i=t-e),i}function D(e,t){let n=e.domElement,r=n.clientWidth,i=n.clientHeight;if(r<=0||i<=0)return!1;let a=n.width!==r||n.height!==i;return a&&t(r,i,!1),a}var O,k,A,j,M,N,P,F,I,L,R,z,B,V,H,U,W,G,K,q,J,Y,X,Z,Q;function $(){return($=e((()=>{re(),O=t(),ee(),k=n(),A={onSpeedUp:()=>{},onSlowDown:()=>{},distortion:`turbulentDistortion`,length:400,roadWidth:10,islandWidth:2,lanesPerRoad:4,fov:90,fovSpeedUp:150,speedUp:2,carLightsFade:.4,totalSideLightSticks:20,lightPairsPerRoadWay:40,shoulderLinesWidthPercentage:.05,brokenLinesWidthPercentage:.1,brokenLinesLengthPercentage:.5,lightStickWidth:[.12,.5],lightStickHeight:[1.3,1.7],movingAwaySpeed:[60,80],movingCloserSpeed:[-120,-160],carLightsLength:[12,80],carLightsRadius:[.05,.14],carWidthPercentage:[.3,.5],carShiftX:[-.8,.8],carFloorSeparation:[0,5],colors:{roadColor:526344,islandColor:657930,background:0,shoulderLines:16777215,brokenLines:16777215,leftCars:[14177983,6770850,12732332],rightCars:[242627,941733,3294549],sticks:242627}},j={uFreq:{value:new g(3,6,10)},uAmp:{value:new g(30,30,20)}},M={uFreq:{value:new l(5,2)},uAmp:{value:new l(25,15)}},N={uFreq:{value:new l(2,3)},uAmp:{value:new l(35,10)}},P={uFreq:{value:new v(4,8,8,1)},uAmp:{value:new v(25,5,10,10)}},F={uFreq:{value:new l(4,8)},uAmp:{value:new l(10,20)},uPowY:{value:new l(20,2)}},I={mountainDistortion:{uniforms:j,getDistortion:`
      uniform vec3 uAmp;
      uniform vec3 uFreq;
      #define PI 3.14159265358979
      float nsin(float val){
        return sin(val) * 0.5 + 0.5;
      }
      vec3 getDistortion(float progress){
        float movementProgressFix = 0.02;
        return vec3( 
          cos(progress * PI * uFreq.x + uTime) * uAmp.x - cos(movementProgressFix * PI * uFreq.x + uTime) * uAmp.x,
          nsin(progress * PI * uFreq.y + uTime) * uAmp.y - nsin(movementProgressFix * PI * uFreq.y + uTime) * uAmp.y,
          nsin(progress * PI * uFreq.z + uTime) * uAmp.z - nsin(movementProgressFix * PI * uFreq.z + uTime) * uAmp.z
        );
      }
    `,getJS:(e,t)=>{let n=.02,r=j.uFreq.value,i=j.uAmp.value,a=new g(Math.cos(e*Math.PI*r.x+t)*i.x-Math.cos(n*Math.PI*r.x+t)*i.x,C(e*Math.PI*r.y+t)*i.y-C(n*Math.PI*r.y+t)*i.y,C(e*Math.PI*r.z+t)*i.z-C(n*Math.PI*r.z+t)*i.z),o=new g(2,2,2),s=new g(0,0,-5);return a.multiply(o).add(s)}},xyDistortion:{uniforms:M,getDistortion:`
      uniform vec2 uFreq;
      uniform vec2 uAmp;
      #define PI 3.14159265358979
      vec3 getDistortion(float progress){
        float movementProgressFix = 0.02;
        return vec3( 
          cos(progress * PI * uFreq.x + uTime) * uAmp.x - cos(movementProgressFix * PI * uFreq.x + uTime) * uAmp.x,
          sin(progress * PI * uFreq.y + PI/2. + uTime) * uAmp.y - sin(movementProgressFix * PI * uFreq.y + PI/2. + uTime) * uAmp.y,
          0.
        );
      }
    `,getJS:(e,t)=>{let n=.02,r=M.uFreq.value,i=M.uAmp.value,a=new g(Math.cos(e*Math.PI*r.x+t)*i.x-Math.cos(n*Math.PI*r.x+t)*i.x,Math.sin(e*Math.PI*r.y+t+Math.PI/2)*i.y-Math.sin(n*Math.PI*r.y+t+Math.PI/2)*i.y,0),o=new g(2,.4,1),s=new g(0,0,-3);return a.multiply(o).add(s)}},LongRaceDistortion:{uniforms:N,getDistortion:`
      uniform vec2 uFreq;
      uniform vec2 uAmp;
      #define PI 3.14159265358979
      vec3 getDistortion(float progress){
        float camProgress = 0.0125;
        return vec3( 
          sin(progress * PI * uFreq.x + uTime) * uAmp.x - sin(camProgress * PI * uFreq.x + uTime) * uAmp.x,
          sin(progress * PI * uFreq.y + uTime) * uAmp.y - sin(camProgress * PI * uFreq.y + uTime) * uAmp.y,
          0.
        );
      }
    `,getJS:(e,t)=>{let n=.0125,r=N.uFreq.value,i=N.uAmp.value,a=new g(Math.sin(e*Math.PI*r.x+t)*i.x-Math.sin(n*Math.PI*r.x+t)*i.x,Math.sin(e*Math.PI*r.y+t)*i.y-Math.sin(n*Math.PI*r.y+t)*i.y,0),o=new g(1,1,0),s=new g(0,0,-5);return a.multiply(o).add(s)}},turbulentDistortion:{uniforms:P,getDistortion:`
      uniform vec4 uFreq;
      uniform vec4 uAmp;
      float nsin(float val){
        return sin(val) * 0.5 + 0.5;
      }
      #define PI 3.14159265358979
      float getDistortionX(float progress){
        return (
          cos(PI * progress * uFreq.r + uTime) * uAmp.r +
          pow(cos(PI * progress * uFreq.g + uTime * (uFreq.g / uFreq.r)), 2. ) * uAmp.g
        );
      }
      float getDistortionY(float progress){
        return (
          -nsin(PI * progress * uFreq.b + uTime) * uAmp.b +
          -pow(nsin(PI * progress * uFreq.a + uTime / (uFreq.b / uFreq.a)), 5.) * uAmp.a
        );
      }
      vec3 getDistortion(float progress){
        return vec3(
          getDistortionX(progress) - getDistortionX(0.0125),
          getDistortionY(progress) - getDistortionY(0.0125),
          0.
        );
      }
    `,getJS:(e,t)=>{let n=P.uFreq.value,r=P.uAmp.value,i=e=>Math.cos(Math.PI*e*n.x+t)*r.x+Math.cos(Math.PI*e*n.y+t*(n.y/n.x))**2*r.y,a=e=>-C(Math.PI*e*n.z+t)*r.z-C(Math.PI*e*n.w+t/(n.z/n.w))**5*r.w,o=new g(i(e)-i(e+.007),a(e)-a(e+.007),0),s=new g(-2,-5,0),c=new g(0,0,-10);return o.multiply(s).add(c)}},turbulentDistortionStill:{uniforms:P,getDistortion:`
      uniform vec4 uFreq;
      uniform vec4 uAmp;
      float nsin(float val){
        return sin(val) * 0.5 + 0.5;
      }
      #define PI 3.14159265358979
      float getDistortionX(float progress){
        return (
          cos(PI * progress * uFreq.r) * uAmp.r +
          pow(cos(PI * progress * uFreq.g * (uFreq.g / uFreq.r)), 2. ) * uAmp.g
        );
      }
      float getDistortionY(float progress){
        return (
          -nsin(PI * progress * uFreq.b) * uAmp.b +
          -pow(nsin(PI * progress * uFreq.a / (uFreq.b / uFreq.a)), 5.) * uAmp.a
        );
      }
      vec3 getDistortion(float progress){
        return vec3(
          getDistortionX(progress) - getDistortionX(0.02),
          getDistortionY(progress) - getDistortionY(0.02),
          0.
        );
      }
    `},deepDistortionStill:{uniforms:F,getDistortion:`
      uniform vec4 uFreq;
      uniform vec4 uAmp;
      uniform vec2 uPowY;
      float nsin(float val){
        return sin(val) * 0.5 + 0.5;
      }
      #define PI 3.14159265358979
      float getDistortionX(float progress){
        return (
          sin(progress * PI * uFreq.x) * uAmp.x * 2.
        );
      }
      float getDistortionY(float progress){
        return (
          pow(abs(progress * uPowY.x), uPowY.y) + sin(progress * PI * uFreq.y) * uAmp.y
        );
      }
      vec3 getDistortion(float progress){
        return vec3(
          getDistortionX(progress) - getDistortionX(0.02),
          getDistortionY(progress) - getDistortionY(0.05),
          0.
        );
      }
    `},deepDistortion:{uniforms:F,getDistortion:`
      uniform vec4 uFreq;
      uniform vec4 uAmp;
      uniform vec2 uPowY;
      float nsin(float val){
        return sin(val) * 0.5 + 0.5;
      }
      #define PI 3.14159265358979
      float getDistortionX(float progress){
        return (
          sin(progress * PI * uFreq.x + uTime) * uAmp.x
        );
      }
      float getDistortionY(float progress){
        return (
          pow(abs(progress * uPowY.x), uPowY.y) + sin(progress * PI * uFreq.y + uTime) * uAmp.y
        );
      }
      vec3 getDistortion(float progress){
        return vec3(
          getDistortionX(progress) - getDistortionX(0.02),
          getDistortionY(progress) - getDistortionY(0.02),
          0.
        );
      }
    `,getJS:(e,t)=>{let n=F.uFreq.value,r=F.uAmp.value,i=F.uPowY.value,a=e=>Math.sin(e*Math.PI*n.x+t)*r.x,o=e=>(e*i.x)**+i.y+Math.sin(e*Math.PI*n.y+t)*r.y,s=new g(a(e)-a(e+.01),o(e)-o(e+.01),0),c=new g(-2,-4,0),l=new g(0,0,-10);return s.multiply(c).add(l)}}},L={uDistortionX:{value:new l(80,3)},uDistortionY:{value:new l(-40,2.5)}},R=`
  #define PI 3.14159265358979
  uniform vec2 uDistortionX;
  uniform vec2 uDistortionY;
  float nsin(float val){
    return sin(val) * 0.5 + 0.5;
  }
  vec3 getDistortion(float progress){
    progress = clamp(progress, 0., 1.);
    float xAmp = uDistortionX.r;
    float xFreq = uDistortionX.g;
    float yAmp = uDistortionY.r;
    float yFreq = uDistortionY.g;
    return vec3( 
      xAmp * nsin(progress * PI * xFreq - PI / 2.),
      yAmp * nsin(progress * PI * yFreq - PI / 2.),
      0.
    );
  }
`,z=class{webgl;options;colors;speed;fade;mesh;constructor(e,t,n,r,i){this.webgl=e,this.options=t,this.colors=n,this.speed=r,this.fade=i}init(){let e=this.options,t=new i(new g(0,0,0),new g(0,0,-1)),n=new f(t,40,1,8,!1),a=new u().copy(n);a.instanceCount=e.lightPairsPerRoadWay*2;let o=e.roadWidth/e.lanesPerRoad,s=[],l=[],d=[],p;p=Array.isArray(this.colors)?this.colors.map(e=>new m(e)):[new m(this.colors)];for(let t=0;t<e.lightPairsPerRoadWay;t++){let n=w(e.carLightsRadius),r=w(e.carLightsLength),i=w(this.speed),a=t%e.lanesPerRoad*o-e.roadWidth/2+o/2,c=w(e.carWidthPercentage)*o,u=w(e.carShiftX)*o;a+=u;let f=w(e.carFloorSeparation)+n*1.3,m=-w(e.length);s.push(a-c/2,f,m,a+c/2,f,m),l.push(n,r,i,n,r,i);let h=T(p);d.push(h.r,h.g,h.b,h.r,h.g,h.b)}a.setAttribute(`aOffset`,new y(new Float32Array(s),3,!1)),a.setAttribute(`aMetrics`,new y(new Float32Array(l),3,!1)),a.setAttribute(`aColor`,new y(new Float32Array(d),3,!1));let h=new c({fragmentShader:B,vertexShader:V,transparent:!0,uniforms:Object.assign({uTime:{value:0},uTravelLength:{value:e.length},uFade:{value:this.fade}},this.webgl.fogUniforms,(typeof this.options.distortion==`object`?this.options.distortion.uniforms:{})||{})});h.onBeforeCompile=e=>{e.vertexShader=e.vertexShader.replace(`#include <getDistortion_vertex>`,typeof this.options.distortion==`object`?this.options.distortion.getDistortion:``)};let _=new r(a,h);_.frustumCulled=!1,this.webgl.scene.add(_),this.mesh=_}update(e){this.mesh.material.uniforms.uTime&&(this.mesh.material.uniforms.uTime.value=e)}},B=`
  #define USE_FOG;
  ${o.fog_pars_fragment}
  varying vec3 vColor;
  varying vec2 vUv; 
  uniform vec2 uFade;
  void main() {
    vec3 color = vec3(vColor);
    float alpha = smoothstep(uFade.x, uFade.y, vUv.x);
    gl_FragColor = vec4(color, alpha);
    if (gl_FragColor.a < 0.0001) discard;
    ${o.fog_fragment}
  }
`,V=`
  #define USE_FOG;
  ${o.fog_pars_vertex}
  attribute vec3 aOffset;
  attribute vec3 aMetrics;
  attribute vec3 aColor;
  uniform float uTravelLength;
  uniform float uTime;
  varying vec2 vUv; 
  varying vec3 vColor; 
  #include <getDistortion_vertex>
  void main() {
    vec3 transformed = position.xyz;
    float radius = aMetrics.r;
    float myLength = aMetrics.g;
    float speed = aMetrics.b;

    transformed.xy *= radius;
    transformed.z *= myLength;

    transformed.z += myLength - mod(uTime * speed + aOffset.z, uTravelLength);
    transformed.xy += aOffset.xy;

    float progress = abs(transformed.z / uTravelLength);
    transformed.xyz += getDistortion(progress);

    vec4 mvPosition = modelViewMatrix * vec4(transformed, 1.);
    gl_Position = projectionMatrix * mvPosition;
    vUv = uv;
    vColor = aColor;
    ${o.fog_vertex}
  }
`,H=class{webgl;options;mesh;constructor(e,t){this.webgl=e,this.options=t}init(){let e=this.options,t=new s(1,1),n=new u().copy(t),i=e.totalSideLightSticks;n.instanceCount=i;let a=e.length/(i-1),o=[],l=[],d=[],f;f=Array.isArray(e.colors.sticks)?e.colors.sticks.map(e=>new m(e)):[new m(e.colors.sticks)];for(let t=0;t<i;t++){let n=w(e.lightStickWidth),r=w(e.lightStickHeight);o.push((t-1)*a*2+a*Math.random());let i=T(f);l.push(i.r,i.g,i.b),d.push(n,r)}n.setAttribute(`aOffset`,new y(new Float32Array(o),1,!1)),n.setAttribute(`aColor`,new y(new Float32Array(l),3,!1)),n.setAttribute(`aMetrics`,new y(new Float32Array(d),2,!1));let p=new c({fragmentShader:W,vertexShader:U,side:2,uniforms:Object.assign({uTravelLength:{value:e.length},uTime:{value:0}},this.webgl.fogUniforms,(typeof e.distortion==`object`?e.distortion.uniforms:{})||{})});p.onBeforeCompile=e=>{e.vertexShader=e.vertexShader.replace(`#include <getDistortion_vertex>`,typeof this.options.distortion==`object`?this.options.distortion.getDistortion:``)};let h=new r(n,p);h.frustumCulled=!1,this.webgl.scene.add(h),this.mesh=h}update(e){this.mesh.material.uniforms.uTime&&(this.mesh.material.uniforms.uTime.value=e)}},U=`
  #define USE_FOG;
  ${o.fog_pars_vertex}
  attribute float aOffset;
  attribute vec3 aColor;
  attribute vec2 aMetrics;
  uniform float uTravelLength;
  uniform float uTime;
  varying vec3 vColor;
  mat4 rotationY( in float angle ) {
    return mat4(
      cos(angle),		0,		sin(angle),	0,
      0,		        1.0,	0,			0,
      -sin(angle),	    0,		cos(angle),	0,
      0, 		        0,		0,			1
    );
  }
  #include <getDistortion_vertex>
  void main(){
    vec3 transformed = position.xyz;
    float width = aMetrics.x;
    float height = aMetrics.y;

    transformed.xy *= vec2(width, height);
    float time = mod(uTime * 60. * 2. + aOffset, uTravelLength);

    transformed = (rotationY(3.14/2.) * vec4(transformed,1.)).xyz;
    transformed.z += - uTravelLength + time;

    float progress = abs(transformed.z / uTravelLength);
    transformed.xyz += getDistortion(progress);

    transformed.y += height / 2.;
    transformed.x += -width / 2.;
    vec4 mvPosition = modelViewMatrix * vec4(transformed, 1.);
    gl_Position = projectionMatrix * mvPosition;
    vColor = aColor;
    ${o.fog_vertex}
  }
`,W=`
  #define USE_FOG;
  ${o.fog_pars_fragment}
  varying vec3 vColor;
  void main(){
    vec3 color = vec3(vColor);
    gl_FragColor = vec4(color,1.);
    ${o.fog_fragment}
  }
`,G=class{webgl;options;uTime;leftRoadWay;rightRoadWay;island;constructor(e,t){this.webgl=e,this.options=t,this.uTime={value:0}}createPlane(e,t){let n=this.options,i=new s(t?n.roadWidth:n.islandWidth,n.length,20,100),a={uTravelLength:{value:n.length},uColor:{value:new m(t?n.colors.roadColor:n.colors.islandColor)},uTime:this.uTime};t&&(a=Object.assign(a,{uLanes:{value:n.lanesPerRoad},uBrokenLinesColor:{value:new m(n.colors.brokenLines)},uShoulderLinesColor:{value:new m(n.colors.shoulderLines)},uShoulderLinesWidthPercentage:{value:n.shoulderLinesWidthPercentage},uBrokenLinesLengthPercentage:{value:n.brokenLinesLengthPercentage},uBrokenLinesWidthPercentage:{value:n.brokenLinesWidthPercentage}}));let o=new c({fragmentShader:t?J:q,vertexShader:Y,side:2,uniforms:Object.assign(a,this.webgl.fogUniforms,(typeof n.distortion==`object`?n.distortion.uniforms:{})||{})});o.onBeforeCompile=e=>{e.vertexShader=e.vertexShader.replace(`#include <getDistortion_vertex>`,typeof this.options.distortion==`object`?this.options.distortion.getDistortion:``)};let l=new r(i,o);return l.rotation.x=-Math.PI/2,l.position.z=-n.length/2,l.position.x+=(this.options.islandWidth/2+n.roadWidth/2)*e,this.webgl.scene.add(l),l}init(){this.leftRoadWay=this.createPlane(-1,!0),this.rightRoadWay=this.createPlane(1,!0),this.island=this.createPlane(0,!1)}update(e){this.uTime.value=e}},K=`
  #define USE_FOG;
  varying vec2 vUv; 
  uniform vec3 uColor;
  uniform float uTime;
  #include <roadMarkings_vars>
  ${o.fog_pars_fragment}
  void main() {
    vec2 uv = vUv;
    vec3 color = vec3(uColor);
    #include <roadMarkings_fragment>
    gl_FragColor = vec4(color, 1.);
    ${o.fog_fragment}
  }
`,q=K.replace(`#include <roadMarkings_fragment>`,``).replace(`#include <roadMarkings_vars>`,``),J=K.replace(`#include <roadMarkings_fragment>`,`
  uv.y = mod(uv.y + uTime * 0.05, 1.);
  float laneWidth = 1.0 / uLanes;
  float brokenLineWidth = laneWidth * uBrokenLinesWidthPercentage;
  float laneEmptySpace = 1. - uBrokenLinesLengthPercentage;

  float brokenLines = step(1.0 - brokenLineWidth, fract(uv.x * 2.0)) * step(laneEmptySpace, fract(uv.y * 10.0));
  float sideLines = step(1.0 - brokenLineWidth, fract((uv.x - laneWidth * (uLanes - 1.0)) * 2.0)) + step(brokenLineWidth, uv.x);

  brokenLines = mix(brokenLines, sideLines, uv.x);
`).replace(`#include <roadMarkings_vars>`,`
  uniform float uLanes;
  uniform vec3 uBrokenLinesColor;
  uniform vec3 uShoulderLinesColor;
  uniform float uShoulderLinesWidthPercentage;
  uniform float uBrokenLinesWidthPercentage;
  uniform float uBrokenLinesLengthPercentage;
  highp float random(vec2 co) {
    highp float a = 12.9898;
    highp float b = 78.233;
    highp float c = 43758.5453;
    highp float dt = dot(co.xy, vec2(a, b));
    highp float sn = mod(dt, 3.14);
    return fract(sin(sn) * c);
  }
`),Y=`
  #define USE_FOG;
  uniform float uTime;
  ${o.fog_pars_vertex}
  uniform float uTravelLength;
  varying vec2 vUv; 
  #include <getDistortion_vertex>
  void main() {
    vec3 transformed = position.xyz;
    vec3 distortion = getDistortion((transformed.y + uTravelLength / 2.) / uTravelLength);
    transformed.x += distortion.x;
    transformed.z += distortion.y;
    transformed.y += -1. * distortion.z;  
    
    vec4 mvPosition = modelViewMatrix * vec4(transformed, 1.);
    gl_Position = projectionMatrix * mvPosition;
    vUv = uv;
    ${o.fog_vertex}
  }
`,X=class{container;options;renderer;composer;camera;scene;renderPass;bloomPass;clock;assets;disposed;road;leftCarLights;rightCarLights;leftSticks;fogUniforms;fovTarget;speedUpTarget;speedUp;timeOffset;hasValidSize;constructor(e,t){this.options=t,this.options.distortion||(this.options.distortion={uniforms:L,getDistortion:R}),this.container=e,this.hasValidSize=!1;let n=Math.max(1,e.offsetWidth),r=Math.max(1,e.offsetHeight);this.renderer=new h({antialias:!1,alpha:!0}),this.renderer.setSize(n,r,!1),this.renderer.setPixelRatio(window.devicePixelRatio),this.composer=new te(this.renderer),e.append(this.renderer.domElement),this.camera=new b(t.fov,n/r,.1,1e4),this.camera.position.z=-5,this.camera.position.y=8,this.camera.position.x=0,this.scene=new _,this.scene.background=null;let i=new p(t.colors.background,t.length*.2,t.length*500);this.scene.fog=i,this.fogUniforms={fogColor:{value:i.color},fogNear:{value:i.near},fogFar:{value:i.far}},this.clock=new d,this.assets={},this.disposed=!1,this.road=new G(this,t),this.leftCarLights=new z(this,t,t.colors.leftCars,t.movingAwaySpeed,new l(0,1-t.carLightsFade)),this.rightCarLights=new z(this,t,t.colors.rightCars,t.movingCloserSpeed,new l(1,0+t.carLightsFade)),this.leftSticks=new H(this,t),this.fovTarget=t.fov,this.speedUpTarget=0,this.speedUp=0,this.timeOffset=0,this.tick=this.tick.bind(this),this.init=this.init.bind(this),this.setSize=this.setSize.bind(this),this.onMouseDown=this.onMouseDown.bind(this),this.onMouseUp=this.onMouseUp.bind(this),this.onTouchStart=this.onTouchStart.bind(this),this.onTouchEnd=this.onTouchEnd.bind(this),this.onContextMenu=this.onContextMenu.bind(this),this.onWindowResize=this.onWindowResize.bind(this),window.addEventListener(`resize`,this.onWindowResize),e.offsetWidth>0&&e.offsetHeight>0&&(this.hasValidSize=!0)}onWindowResize(){let e=this.container.offsetWidth,t=this.container.offsetHeight;if(e<=0||t<=0){this.hasValidSize=!1;return}this.renderer.setSize(e,t),this.camera.aspect=e/t,this.camera.updateProjectionMatrix(),this.composer.setSize(e,t),this.hasValidSize=!0}initPasses(){this.renderPass=new ie(this.scene,this.camera),this.bloomPass=new x(this.camera,new ae({luminanceThreshold:.2,luminanceSmoothing:0,resolutionScale:1}));let e=new x(this.camera,new S({preset:ne.MEDIUM}));this.renderPass.renderToScreen=!1,this.bloomPass.renderToScreen=!1,e.renderToScreen=!0,this.composer.addPass(this.renderPass),this.composer.addPass(this.bloomPass),this.composer.addPass(e)}loadAssets(){let e=this.assets;return new Promise(t=>{let n=new a(t),r=new Image,i=new Image;e.smaa={},r.addEventListener(`load`,function(){e.smaa.search=this,n.itemEnd(`smaa-search`)}),i.addEventListener(`load`,function(){e.smaa.area=this,n.itemEnd(`smaa-area`)}),n.itemStart(`smaa-search`),n.itemStart(`smaa-area`),r.src=S.searchImageDataURL,i.src=S.areaImageDataURL})}init(){this.initPasses();let e=this.options;this.road.init(),this.leftCarLights.init(),this.leftCarLights.mesh.position.setX(-e.roadWidth/2-e.islandWidth/2),this.rightCarLights.init(),this.rightCarLights.mesh.position.setX(e.roadWidth/2+e.islandWidth/2),this.leftSticks.init(),this.leftSticks.mesh.position.setX(-(e.roadWidth+e.islandWidth/2)),this.container.addEventListener(`mousedown`,this.onMouseDown),this.container.addEventListener(`mouseup`,this.onMouseUp),this.container.addEventListener(`mouseout`,this.onMouseUp),this.container.addEventListener(`touchstart`,this.onTouchStart,{passive:!0}),this.container.addEventListener(`touchend`,this.onTouchEnd,{passive:!0}),this.container.addEventListener(`touchcancel`,this.onTouchEnd,{passive:!0}),this.container.addEventListener(`contextmenu`,this.onContextMenu),this.tick()}onMouseDown(e){this.options.onSpeedUp&&this.options.onSpeedUp(e),this.fovTarget=this.options.fovSpeedUp,this.speedUpTarget=this.options.speedUp}onMouseUp(e){this.options.onSlowDown&&this.options.onSlowDown(e),this.fovTarget=this.options.fov,this.speedUpTarget=0}onTouchStart(e){this.options.onSpeedUp&&this.options.onSpeedUp(e),this.fovTarget=this.options.fovSpeedUp,this.speedUpTarget=this.options.speedUp}onTouchEnd(e){this.options.onSlowDown&&this.options.onSlowDown(e),this.fovTarget=this.options.fov,this.speedUpTarget=0}onContextMenu(e){e.preventDefault()}update(e){let t=Math.exp(-(-60*Math.log2(.9))*e);this.speedUp+=E(this.speedUp,this.speedUpTarget,t,1e-5),this.timeOffset+=this.speedUp*e;let n=this.clock.elapsedTime+this.timeOffset;this.rightCarLights.update(n),this.leftCarLights.update(n),this.leftSticks.update(n),this.road.update(n);let r=!1,i=E(this.camera.fov,this.fovTarget,t);if(i!==0&&(this.camera.fov+=i*e*6,r=!0),typeof this.options.distortion==`object`&&this.options.distortion.getJS){let e=this.options.distortion.getJS(.025,n);this.camera.lookAt(new g(this.camera.position.x+e.x,this.camera.position.y+e.y,this.camera.position.z+e.z)),r=!0}r&&this.camera.updateProjectionMatrix()}render(e){this.composer.render(e)}dispose(){this.disposed=!0,this.scene&&(this.scene.traverse(e=>{let t=e;t.isMesh&&(t.geometry&&t.geometry.dispose(),t.material&&(Array.isArray(t.material)?t.material.forEach(e=>e.dispose()):t.material.dispose()))}),this.scene.clear()),this.renderer&&(this.renderer.dispose(),this.renderer.forceContextLoss(),this.renderer.domElement&&this.renderer.domElement.parentNode&&this.renderer.domElement.remove()),this.composer&&this.composer.dispose(),window.removeEventListener(`resize`,this.onWindowResize),this.container&&(this.container.removeEventListener(`mousedown`,this.onMouseDown),this.container.removeEventListener(`mouseup`,this.onMouseUp),this.container.removeEventListener(`mouseout`,this.onMouseUp),this.container.removeEventListener(`touchstart`,this.onTouchStart),this.container.removeEventListener(`touchend`,this.onTouchEnd),this.container.removeEventListener(`touchcancel`,this.onTouchEnd),this.container.removeEventListener(`contextmenu`,this.onContextMenu))}setSize(e,t,n){this.composer.setSize(e,t,n)}tick(){if(!this.disposed){if(!this.hasValidSize){let e=this.container.offsetWidth,t=this.container.offsetHeight;if(e>0&&t>0)this.renderer.setSize(e,t,!1),this.camera.aspect=e/t,this.camera.updateProjectionMatrix(),this.composer.setSize(e,t),this.hasValidSize=!0;else{requestAnimationFrame(this.tick);return}}if(D(this.renderer,this.setSize)){let e=this.renderer.domElement;this.hasValidSize&&(this.camera.aspect=e.clientWidth/e.clientHeight,this.camera.updateProjectionMatrix())}if(this.hasValidSize){let e=this.clock.getDelta();this.render(e),this.update(e)}requestAnimationFrame(this.tick)}}},Z={},Q=({effectOptions:e=Z})=>{let t=(0,O.useRef)(null),n=(0,O.useRef)(null);return(0,O.useEffect)(()=>{if(n.current){n.current.dispose(),n.current=null;let e=t.current;e&&e.replaceChildren()}let r=t.current;if(!r)return;let i={...A,...e,colors:{...A.colors,...e.colors}};typeof i.distortion==`string`&&(i.distortion=I[i.distortion]);let a=new X(r,i);return n.current=a,a.loadAssets().then(a.init),()=>{n.current&&n.current.dispose()}},[e]),(0,k.jsx)(`div`,{id:`lights`,ref:t})}})))()}$();export{Q as default};