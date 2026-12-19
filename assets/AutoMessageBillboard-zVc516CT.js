import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{n as r,t as i}from"./Announce-C_3lFzxQ.js";import{n as a,t as o}from"./proxy-ZDUxAOJV.js";import{n as s,t as c}from"./AnimatePresence-9G6I3RCt.js";import{n as l,t as u}from"./v4-DAmM9DKz.js";import{n as d,t as f}from"./EmoteText-CJTPh11a.js";import{n as p,t as m}from"./OBSCommon.module-tJ6Z3Ir4.js";function h({message:e,onComplete:t}){let n=(0,g.useRef)(null),r=(0,g.useMemo)(()=>{let e=Math.floor(Math.random()*v.length),[t,n]=v[e];return`linear-gradient(135deg, ${t} 0%, ${n} 100%)`},[]);return(0,g.useEffect)(()=>(n.current=setTimeout(()=>{t()},8e3),()=>{n.current&&clearTimeout(n.current)}),[t]),(0,_.jsx)(a.div,{initial:{x:400,opacity:0},animate:{x:0,opacity:1,boxShadow:[`0 10px 30px rgba(0, 0, 0, 0.3)`,`0 15px 40px rgba(255, 255, 255, 0.4)`,`0 20px 50px rgba(0, 0, 0, 0.2)`,`0 15px 40px rgba(255, 255, 255, 0.4)`,`0 10px 30px rgba(0, 0, 0, 0.3)`]},exit:{x:400,opacity:0,scale:.8},transition:{type:`spring`,stiffness:100,damping:20,duration:.5,boxShadow:{duration:1.5,repeat:1/0,ease:`easeInOut`}},style:{position:`absolute`,top:`50%`,right:`20px`,transform:`translateY(-50%)`,width:`350px`,background:r,borderRadius:`15px`,padding:`20px`,color:`white`,fontFamily:`"Segoe UI", Tahoma, Geneva, Verdana, sans-serif`,fontWeight:600,fontSize:`16px`,lineHeight:1.4,textAlign:`center`,border:`2px solid rgba(255, 255, 255, 0.2)`,overflow:`visible`,whiteSpace:`break-spaces`,zIndex:1e3},children:(0,_.jsxs)(`div`,{className:m.textStrokeShadow,style:{wordWrap:`break-word`,hyphens:`auto`,textShadow:`2px 2px 4px rgba(0, 0, 0, 0.5), 0 0 10px rgba(0, 0, 0, 0.3), 0 0 20px rgba(0, 0, 0, 0.2)`,margin:0,padding:0,fontWeight:700},children:[(0,_.jsx)(d,{text:e}),(0,_.jsx)(`style`,{children:`
          .emote {
            display: inline-block !important;
            vertical-align: middle !important;
            height: 1.2em !important;
            width: auto !important;
            margin: 0 2px !important;
            border-radius: 4px !important;
            transition: all 0.3s ease !important;
            filter: drop-shadow(0 2px 4px rgba(0, 0, 0, 0.3)) !important;
            animation: emoteFloat 2s ease-in-out infinite !important;
          }
          
          .emote:hover {
            transform: scale(1.1) rotate(5deg) !important;
            filter: drop-shadow(0 4px 8px rgba(0, 0, 0, 0.4)) brightness(1.1) !important;
          }
          
          @keyframes emoteFloat {
            0%, 100% {
              transform: translateY(0px);
            }
            50% {
              transform: translateY(-2px);
            }
          }
        `})]})})}var g,_,v;function y(){return(y=e((()=>{o(),g=t(),f(),p(),_=n(),v=[[`#667eea`,`#764ba2`],[`#f093fb`,`#f5576c`],[`#4facfe`,`#00f2fe`],[`#43e97b`,`#38f9d7`],[`#fa709a`,`#fee140`],[`#a8edea`,`#fed6e3`],[`#ff9a9e`,`#fecfef`],[`#ffecd2`,`#fcb69f`],[`#ff9a9e`,`#fad0c4`],[`#a18cd1`,`#fbc2eb`],[`#fad0c4`,`#ffd1ff`],[`#ffecd2`,`#fcb69f`],[`#ff9a9e`,`#fecfef`],[`#a8edea`,`#fed6e3`],[`#d299c2`,`#fef9d7`]]})))()}function b({messages:e}){let[t,n]=(0,x.useState)([]),[r,a]=(0,x.useState)(null),[o,s]=(0,x.useState)(!1),u=(0,x.useRef)(null),d=(0,x.useRef)(!1);(0,x.useEffect)(()=>{if(!(e&&e.length>0))return;let t=e.map(e=>({id:l(),message:e,timestamp:Date.now()}));n(t)},[e]);let f=(0,x.useCallback)(()=>{d.current||n(e=>{if(e.length===0)return e;d.current=!0;let t=e[0];return a(t),u.current=setTimeout(()=>{a(null),d.current=!1,setTimeout(()=>{f()},2e3)},8e3),e.slice(1)})},[]);(0,x.useEffect)(()=>{t.length>0&&!r&&!d.current&&f()},[t.length,r,f]);let p=(0,x.useCallback)(()=>{a(null),d.current=!1,u.current&&=(clearTimeout(u.current),null),setTimeout(()=>{f()},2e3)},[f]);return(0,x.useEffect)(()=>()=>{u.current&&clearTimeout(u.current)},[]),(0,S.jsxs)(S.Fragment,{children:[!o&&(0,S.jsx)(i,{title:`AutoMessage`,callback:()=>s(!0)}),(0,S.jsx)(`div`,{style:{position:`fixed`,top:0,left:0,width:`100vw`,height:`100vh`,pointerEvents:`none`,zIndex:1e3,overflow:`hidden`,display:`flex`,alignItems:`center`,justifyContent:`center`},"data-testid":`obs-auto-message`,children:(0,S.jsx)(c,{mode:`wait`,children:r&&(0,S.jsx)(h,{message:r.message,onComplete:p},r.id)})})]})}var x,S;function C(){return(C=e((()=>{s(),x=t(),u(),r(),y(),S=n()})))()}export{C as n,b as t};