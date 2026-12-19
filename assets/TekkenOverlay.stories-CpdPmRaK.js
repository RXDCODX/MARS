import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{n,r,t as i}from"./http-client-D-Z85EF6.js";import{t as a}from"./jsx-runtime-CA2T8_y1.js";import{n as o,t as s}from"./createLucideIcon-MaJuDMtq.js";var c,l;function u(){return(u=e((()=>{o(),c=[[`line`,{x1:`6`,x2:`10`,y1:`11`,y2:`11`,key:`1gktln`}],[`line`,{x1:`8`,x2:`8`,y1:`9`,y2:`13`,key:`qnk9ow`}],[`line`,{x1:`15`,x2:`15.01`,y1:`12`,y2:`12`,key:`krot7o`}],[`line`,{x1:`18`,x2:`18.01`,y1:`10`,y2:`10`,key:`1lcuu1`}],[`path`,{d:`M17.32 5H6.68a4 4 0 0 0-3.978 3.59c-.006.052-.01.101-.017.152C2.604 9.416 2 14.456 2 16a3 3 0 0 0 3 3c1 0 1.5-.5 2-1l1.414-1.414A2 2 0 0 1 9.828 16h4.344a2 2 0 0 1 1.414.586L17 18c.5.5 1 1 2 1a3 3 0 0 0 3-3c0-1.545-.604-6.584-.685-7.258-.007-.05-.011-.1-.017-.151A4 4 0 0 0 17.32 5z`,key:`mfqc10`}]],l=s(`gamepad-2`,c)})))()}var d,f,p;function m(){return(m=e((()=>{u(),d=t(),f=a(),p=({avatarUrl:e,name:t,platformLabel:n,className:r})=>{let[i,a]=(0,d.useState)(null);if(e&&i!==e)return(0,f.jsx)(`img`,{className:r,src:e,alt:`Аватар ${t}`,onError:()=>a(e)});let o=n?`Аватар ${t}, ${n}`:`Аватар ${t}`;return(0,f.jsx)(`span`,{className:r,role:`img`,"aria-label":o,children:(0,f.jsx)(l,{"aria-hidden":`true`})})}})))()}function h(){return(h=e((()=>{m()})))()}var g,_;function v(){return(v=e((()=>{r(),g=e=>e.data.data,_=class extends n{getStatus=async(e={})=>g(await this.request({path:`/api/Tekken/status`,method:`GET`,format:`json`,...e}));previewTarget=async(e,t={})=>g(await this.request({path:`/api/Tekken/target/preview`,method:`POST`,body:{tekkenId:e},type:i.Json,format:`json`,...t}));confirmTarget=async(e,t={})=>g(await this.request({path:`/api/Tekken/target/confirm`,method:`POST`,body:{tekkenId:e},type:i.Json,format:`json`,...t}));clearTarget=async(e={})=>g(await this.request({path:`/api/Tekken/target`,method:`DELETE`,format:`json`,...e}));updateSettings=async(e,t={})=>g(await this.request({path:`/api/Tekken/settings`,method:`PUT`,body:{pollIntervalSeconds:e},type:i.Json,format:`json`,...t}));refresh=async(e={})=>g(await this.request({path:`/api/Tekken/refresh`,method:`POST`,format:`json`,...e}));getOverlay=async(e={})=>g(await this.request({path:`/api/Tekken/overlay`,method:`GET`,format:`json`,...e}))},new _})))()}function y(e){return e>0?`+${e}`:String(e)}function b(e){return e>0?`-${e}`:`0`}function ee(e){if(!e)return null;let t=new Date(e);return Number.isNaN(t.getTime())?null:t.toLocaleTimeString(`ru-RU`,{hour:`2-digit`,minute:`2-digit`,second:`2-digit`})}function x(){return(x=e((()=>{})))()}var S,C,w,T,E,D,O,k,A,j,M,N,P,F,I,L,R,z;function B(){return(B=e((()=>{S=`TekkenOverlay-module__card___H0y6e`,C=`TekkenOverlay-module__identity___U42zm`,w=`TekkenOverlay-module__avatar___ysTBx`,T=`TekkenOverlay-module__identityText___R-4IS`,E=`TekkenOverlay-module__name___Py7o8`,D=`TekkenOverlay-module__subline___NaPM6`,O=`TekkenOverlay-module__platform___7mT-k`,k=`TekkenOverlay-module__record___hThy-`,A=`TekkenOverlay-module__recordSide___3X2Cd`,j=`TekkenOverlay-module__recordLabel___AQuy2`,M=`TekkenOverlay-module__recordValue___sea0U`,N=`TekkenOverlay-module__recordDash___RLA5A`,P=`TekkenOverlay-module__points___YrLqA`,F=`TekkenOverlay-module__positive___o9dzo`,I=`TekkenOverlay-module__negative___gSEjH`,L=`TekkenOverlay-module__error___gZSb6`,R=`TekkenOverlay-module__updated___4jBrA`,z={card:S,identity:C,avatar:w,identityText:T,name:E,subline:D,platform:O,record:k,recordSide:A,recordLabel:j,recordValue:M,recordDash:N,points:P,positive:F,negative:I,error:L,updated:R}})))()}var V,H;function U(){return(U=e((()=>{t(),h(),v(),x(),B(),V=a(),H=({data:e})=>{let{isTracking:t,target:n,stats:r,errorMessage:i,lastSuccessAtUtc:a}=e;if(!(t&&n!==null||i))return null;let o=r?.currentRankName??n?.mainCharaRankName??null,s=r?.currentRankPoint??n?.mainCharaRankPoint??null,c=[n?.mainCharaName,o,s==null?null:`${s} очк.`].filter(Boolean).join(` · `),l=ee(a);return(0,V.jsxs)(`aside`,{className:z.card,"data-testid":`tekken-overlay`,"aria-label":`Статистика Tekken 8`,children:[n&&(0,V.jsxs)(`div`,{className:z.identity,children:[(0,V.jsx)(p,{className:z.avatar,avatarUrl:n.avatarUrl,name:n.playerName,platformLabel:n.platformLabel}),(0,V.jsxs)(`div`,{className:z.identityText,children:[(0,V.jsx)(`span`,{className:z.name,children:n.playerName}),(0,V.jsx)(`span`,{className:z.subline,children:c||n.platformLabel})]}),(0,V.jsx)(`span`,{className:z.platform,children:n.platformLabel})]}),r&&(0,V.jsxs)(V.Fragment,{children:[(0,V.jsxs)(`div`,{className:z.record,"aria-label":`Победы ${r.wins}, поражения ${r.losses}`,children:[(0,V.jsxs)(`div`,{className:z.recordSide,children:[(0,V.jsx)(`span`,{className:z.recordLabel,children:`Победы`}),(0,V.jsx)(`strong`,{className:z.recordValue,children:r.wins})]}),(0,V.jsx)(`span`,{className:z.recordDash,"aria-hidden":`true`,children:`–`}),(0,V.jsxs)(`div`,{className:z.recordSide,children:[(0,V.jsx)(`span`,{className:z.recordLabel,children:`Поражения`}),(0,V.jsx)(`strong`,{className:z.recordValue,children:r.losses})]})]}),(0,V.jsxs)(`dl`,{className:z.points,children:[(0,V.jsxs)(`div`,{children:[(0,V.jsx)(`dt`,{children:`Получено`}),(0,V.jsx)(`dd`,{className:z.positive,children:y(r.pointsGained)})]}),(0,V.jsxs)(`div`,{children:[(0,V.jsx)(`dt`,{children:`Потеряно`}),(0,V.jsx)(`dd`,{className:z.negative,children:b(r.pointsLost)})]}),(0,V.jsxs)(`div`,{children:[(0,V.jsx)(`dt`,{children:`Баланс`}),(0,V.jsx)(`dd`,{children:y(r.pointsBalance)})]})]})]}),i&&(0,V.jsx)(`p`,{className:z.error,role:`alert`,children:i}),l&&(0,V.jsxs)(`span`,{className:z.updated,children:[`Обновлено: `,l]})]})}})))()}var W,G,K,q,J,Y,X,Z,Q;function $(){return($=e((()=>{U(),W=a(),{expect:G}=__STORYBOOK_MODULE_TEST__,K={isTracking:!0,target:{tekkenId:`3S0-0001`,displayTekkenId:`3S0-0001`,playerName:`KazuyaMain`,platform:1,platformLabel:`Steam`,avatarUrl:`https://example.test/kazuya.png`,mainCharaId:`1`,mainCharaName:`Kazuya Mishima`,mainCharaRank:25,mainCharaRankName:`Tekken God`,mainCharaRankPoint:1200},stats:{wins:12,losses:4,pointsGained:150,pointsLost:40,pointsBalance:110,currentRank:25,currentRankName:`Tekken God`,currentRankPoint:1200},errorMessage:null,lastSuccessAtUtc:`2026-01-01T12:34:56Z`},q={title:`OBS Components/Tekken`,component:H,parameters:{layout:`fullscreen`,docs:{description:{component:`Компактная карточка статистики Tekken 8 для угла экрана OBS. В приложении сама опрашивает /api/Tekken/overlay и скрыта, когда слежение не ведётся.`}}},decorators:[e=>(0,W.jsx)(`div`,{style:{width:`100vw`,height:`100vh`,background:`linear-gradient(135deg, #1e293b 0%, #0f172a 100%)`,position:`relative`,overflow:`hidden`},children:(0,W.jsx)(e,{})})],tags:[`autodocs`,`overlay`]},J={args:{data:K},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),G(e.querySelector(`[data-testid="tekken-overlay"]`)).not.toBeNull(),G(e.textContent).toContain(`Победы`),G(e.textContent).toContain(`+150`),G(e.textContent).toContain(`-40`)}},Y={args:{data:{...K,errorMessage:`MARS.Steam не подключён: войдите в Steam в разделе Steam.`}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),G(e.textContent).toContain(`KazuyaMain`),G(e.textContent).toContain(`MARS.Steam не подключён`)}},X={args:{data:{...K,target:{...K.target,avatarUrl:null,platform:2,platformLabel:`PlayStation 5`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),G(e.textContent).toContain(`PlayStation 5`),G(e.querySelector(`img`)).toBeNull()}},Z={args:{data:{isTracking:!1,target:null,stats:null,errorMessage:null,lastSuccessAtUtc:null}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),G(e.querySelector(`[data-testid="tekken-overlay"]`)).toBeNull()}},J.parameters={...J.parameters,docs:{...J.parameters?.docs,source:{originalSource:`{
  args: {
    data: tracking
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.querySelector('[data-testid="tekken-overlay"]')).not.toBeNull();
    expect(canvasElement.textContent).toContain("Победы");
    expect(canvasElement.textContent).toContain("+150");
    expect(canvasElement.textContent).toContain("-40");
  }
}`,...J.parameters?.docs?.source}}},Y.parameters={...Y.parameters,docs:{...Y.parameters?.docs,source:{originalSource:`{
  args: {
    data: {
      ...tracking,
      errorMessage: "MARS.Steam не подключён: войдите в Steam в разделе Steam."
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.textContent).toContain("KazuyaMain");
    expect(canvasElement.textContent).toContain("MARS.Steam не подключён");
  }
}`,...Y.parameters?.docs?.source}}},X.parameters={...X.parameters,docs:{...X.parameters?.docs,source:{originalSource:`{
  args: {
    data: {
      ...tracking,
      target: {
        ...tracking.target!,
        avatarUrl: null,
        platform: 2,
        platformLabel: "PlayStation 5"
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.textContent).toContain("PlayStation 5");
    expect(canvasElement.querySelector("img")).toBeNull();
  }
}`,...X.parameters?.docs?.source}}},Z.parameters={...Z.parameters,docs:{...Z.parameters?.docs,source:{originalSource:`{
  args: {
    data: {
      isTracking: false,
      target: null,
      stats: null,
      errorMessage: null,
      lastSuccessAtUtc: null
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.querySelector('[data-testid="tekken-overlay"]')).toBeNull();
  }
}`,...Z.parameters?.docs?.source}}},Q=[`Default`,`ErrorWithLastStats`,`ConsoleFallback`,`Hidden`]})))()}$();export{X as ConsoleFallback,J as Default,Y as ErrorWithLastStats,Z as Hidden,Q as __namedExportsOrder,q as default};