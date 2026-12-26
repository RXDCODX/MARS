import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{n as r,t as i}from"./OverlayStoryStage-_ii1js1J.js";import{n as a}from"./waitFor-BC0yzHK_.js";import{n as o,t as s}from"./overlayPayload-BsAcprUg.js";import{n as c,t as l}from"./useOverlayEvent-CpmNBcG2.js";import{n as u,t as d}from"./Announce-BJo8nFW7.js";var f;function p(){return(p=e((()=>{f=`/MARS/assets/2trai-D2EEP09t.mp4`})))()}var m;function h(){return(h=e((()=>{m=`1
00:00:02,419 --> 00:00:03,837
Вы все!

2
00:00:04,629 --> 00:00:06,589
Пожалуйста, послушайте!

3
00:00:10,468 --> 00:00:13,263
Я родился

4
00:00:13,596 --> 00:00:18,226
в нижнем интернете, на руках Мэддисона, на Twitch.TV...

5
00:00:21,646 --> 00:00:27,152
Я всех уже заебал на стримах и в чате, 

6
00:00:27,944 --> 00:00:33,908
но сейчас я собираюсь начать заебывать вас не только своими кринжовыми сообщениями...

7
00:00:34,617 --> 00:00:37,287
но и ебучим, розовым, некому не нужным камнем!

8
00:00:42,083 --> 00:00:43,877
Люди зовут меня

9
00:00:44,377 --> 00:00:47,130
«Главный еблан твича» {DisplayName}!

10
00:00:47,630 --> 00:00:50,341
СТАРШИЙ ЕБЛАН
{DisplayName}

11
00:00:50,884 --> 00:00:51,926
Да вы шутите?

12
00:00:52,469 --> 00:00:55,138
Он дейсвительно собирается нас
заебывать еще больше?!

13
00:00:55,513 --> 00:00:57,098
--СТАРШИЙ ЕБЛАН ТВИЧА-- {DisplayName}
НАГРАДА ЗА ПОИМКУ:
3 миски риса

14
00:00:57,098 --> 00:01:00,060
Пожалуйста, запомните этот день,

15
00:01:00,727 --> 00:01:03,855
ибо дальше будет только хуже!

16
00:01:10,987 --> 00:01:12,864
--{DisplayName}!

17
00:01:12,864 --> 00:01:14,199
Босс!

18
00:01:14,240 --> 00:01:15,700
{DisplayName}!

19
00:01:18,369 --> 00:01:21,831
Мне жаль, что вам пришлось потакать мне!

20
00:01:22,499 --> 00:01:26,086
Стример! Я и тебя заебу, как и обещал тебе!

21
00:01:26,836 --> 00:01:29,631
Я благодарен за предоставленную возможность!

22
00:01:29,631 --> 00:01:30,048
Луффи и остальные рады видеть Дзимбэя.
`})))()}function g(e,t,n,r){return(Number(e)*3600+Number(t)*60+Number(n))*1e3+Number(r.padEnd(3,`0`))}function _(e){let t=e.replace(/^\u{FEFF}/u,``).replaceAll(/\r\n?/g,`
`).split(/\n{2,}/),n=[];for(let e of t){let t=e.split(`
`),r=t.findIndex(e=>e.includes(`-->`));if(r===-1)continue;let i=x.exec(t[r].trim());if(!i)continue;let[,a,o,s,c,l,u,d,f]=i,p=t.slice(r+1).map(e=>e.trim()).filter(Boolean);p.length!==0&&n.push({startMs:g(a,o,s,c),endMs:g(l,u,d,f),lines:p})}return n}function v(e,t){for(let n of e)if(t>=n.startMs&&t<n.endMs)return n}function y(e,t){return e.replaceAll(`{DisplayName}`,()=>t)}function b(e,t){return e.lines.map(e=>y(e,t))}var x,S;function C(){return(C=e((()=>{h(),x=/^(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})\s*-->\s*(\d{1,2}):(\d{2}):(\d{2})[,.](\d{1,3})$/,S=_(m)})))()}var w,T,E,D,O,k,A;function j(){return(j=e((()=>{w=`VipAlert-module__overlay___H1g-H`,T=`VipAlert-module__active___veP3p`,E=`VipAlert-module__stage___ktv1P`,D=`VipAlert-module__video___CRewi`,O=`VipAlert-module__captions___TBsc-`,k=`VipAlert-module__captionLine___Weq-O`,A={overlay:w,active:T,stage:E,video:D,captions:O,captionLine:k}})))()}function M(e,t){switch(t.type){case`enqueue`:return e.current===void 0?{current:t.item,queue:e.queue}:{current:e.current,queue:[...e.queue,t.item]};case`finish`:return e.queue.length===0?e.current===void 0?e:{current:void 0,queue:[]}:{current:e.queue[0],queue:e.queue.slice(1)}}}function N(e,t){return e.length===t.length&&e.every((e,n)=>e===t[n])}function P(){let[e,t]=(0,F.useReducer)(M,L),[n,r]=(0,F.useState)(),[i,a]=(0,F.useState)(!1),s=(0,F.useRef)(null),l=e.current,u=(0,F.useCallback)(e=>{let n=o(e)?.displayName;typeof n==`string`&&n.trim().length!==0&&t({type:`enqueue`,item:{displayName:n}})},[]),p=(0,F.useCallback)(()=>{t({type:`finish`})},[]);c(`VipAlert`,u),(0,F.useEffect)(()=>{let e=s.current;if(!l||!e)return;let n,i=!1;e.muted=!1,e.volume=1,e.currentTime=0,(async()=>{try{await e.play()}catch{if(i)return;e.muted=!0;try{await e.play()}catch{i||t({type:`finish`})}}})();let a=()=>{let t=v(S,e.currentTime*1e3),n=t?b(t,l.displayName):[];r(e=>n.length===0?e?.item===l?void 0:e:e?.item===l&&N(e.lines,n)?e:{item:l,lines:n})},o=()=>{a(),n=requestAnimationFrame(o)};return typeof requestAnimationFrame==`function`&&(n=requestAnimationFrame(o)),e.addEventListener(`timeupdate`,a),e.addEventListener(`seeked`,a),()=>{i=!0,e.pause(),e.removeEventListener(`timeupdate`,a),e.removeEventListener(`seeked`,a),n!==void 0&&typeof cancelAnimationFrame==`function`&&cancelAnimationFrame(n)}},[l]);let m=l&&n?.item===l?n.lines:[];return(0,I.jsxs)(I.Fragment,{children:[!i&&(0,I.jsx)(d,{title:`VipAlert`,callback:()=>a(!0)}),(0,I.jsx)(`div`,{className:`${A.overlay} ${l?A.active:``}`,"data-testid":`obs-vip-alert`,"aria-hidden":l===void 0,children:(0,I.jsxs)(`div`,{className:A.stage,children:[(0,I.jsx)(`video`,{ref:s,className:A.video,src:f,preload:`auto`,playsInline:!0,onEnded:p,onError:p,"data-testid":`vip-alert-video`}),m.length>0&&(0,I.jsx)(`div`,{className:A.captions,"data-testid":`vip-alert-captions`,children:m.map((e,t)=>(0,I.jsx)(`span`,{className:A.captionLine,children:e},t))})]})})]})}var F,I,L;function R(){return(R=e((()=>{F=t(),s(),l(),u(),p(),C(),j(),I=n(),L={current:void 0,queue:[]}})))()}var z,B,V,H,U,W,G,K;function q(){return(q=e((()=>{r(),R(),z=n(),{expect:B,userEvent:V,within:H}=__STORYBOOK_MODULE_TEST__,U=[[{displayName:`PyroKxnezxz`}],[{displayName:`VeryLongViewerNickname25`}]],W={title:`OBS Components/VipAlert`,component:P,parameters:{layout:`fullscreen`,docs:{description:{component:"VIP-алерт: ролик 2trai.mp4 с субтитрами и подстановкой ника. Событие `VipAlert` приходит при выдаче VIP на канале."}}},tags:[`autodocs`,`overlay`]},G={render:()=>(0,z.jsx)(i,{event:`VipAlert`,variants:U,label:`VipAlert`,children:(0,z.jsx)(P,{})}),play:async({canvasElement:e})=>{let t=H(e);await V.click(t.getByTestId(`story-activate`)),await a(()=>{let e=t.getByTestId(`obs-vip-alert`);return e.getAttribute(`aria-hidden`)===`false`?e:void 0}),B(t.getByTestId(`vip-alert-video`)).toBeTruthy()}},G.parameters={...G.parameters,docs:{...G.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="VipAlert" variants={variants} label="VipAlert">
      <VipAlert />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitFor(() => {
      const overlay = canvas.getByTestId("obs-vip-alert");
      return overlay.getAttribute("aria-hidden") === "false" ? overlay : undefined;
    });
    expect(canvas.getByTestId("vip-alert-video")).toBeTruthy();
  }
}`,...G.parameters?.docs?.source}}},K=[`Default`]})))()}q();export{G as Default,K as __namedExportsOrder,W as default};