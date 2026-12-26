import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{r as n}from"./api-config-TDdlUJC4.js";import{t as r}from"./jsx-runtime-CA2T8_y1.js";import{t as i}from"./overlayHubStore-BgbpCbBp.js";import{n as a}from"./waitFor-BC0yzHK_.js";import{t as o}from"./useOverlayEvent-CpmNBcG2.js";function s(e){return Number.isFinite(e)?Math.abs(e)<1e3?String(e):re.format(e):`0`}function c(e){if(!Number.isFinite(e))return`00:00`;let t=Math.max(0,Math.floor(e)),n=Math.floor(t/60),r=t%60;return`${String(n).padStart(2,`0`)}:${String(r).padStart(2,`0`)}`}function l(e){return Number.isFinite(e)&&e>0?e:0}function ee(e,t){let n=e.map(e=>e/t*100),r=n.map(e=>Math.floor(e)),i=100-r.reduce((e,t)=>e+t,0),a=n.map((e,t)=>({index:t,remainder:e-Math.floor(e)})).sort((e,t)=>t.remainder-e.remainder||e.index-t.index);for(let e=0;e<i;e+=1){let t=a[e];t!==void 0&&(r[t.index]+=1)}return r}function te(e){if(e===0)return[];let t=Math.floor(100/e),n=100-t*e;return Array.from({length:e},(r,i)=>i>=e-n?t+1:t)}function ne(e){let t=e.map(e=>l(e.channelPoints)),n=t.reduce((e,t)=>e+t,0);if(n===0){let t=te(e.length),n=e.length>0?100/e.length:0;return e.map((e,r)=>{let i=t[r]??0;return{outcomeId:e.id,title:e.title,color:e.color,points:0,pointsLabel:s(0),percentage:i,percentageLabel:`${i}%`,widthPercent:n}})}let r=ee(t,n);return e.map((e,i)=>{let a=t[i]??0,o=r[i]??0,c=a===0?`0%`:o===0?`<1%`:`${o}%`;return{outcomeId:e.id,title:e.title,color:e.color,points:a,pointsLabel:s(a),percentage:o,percentageLabel:c,widthPercent:a/n*100}})}var re;function u(){return(u=e((()=>{re=new Intl.NumberFormat(`en-US`,{notation:`compact`,maximumFractionDigits:1})})))()}var ie,ae,oe,se,ce,le,ue,de,fe,pe,me,he,ge,_e,ve,ye,be,xe,Se,Ce,we,Te,Ee,De,Oe,ke,Ae,je,Me,Ne,Pe,Fe,Ie,Le,Re,d,f,p,m,h,ze,Be,Ve,He,Ue,We,Ge,Ke,qe,Je,Ye,Xe,g;function Ze(){return(Ze=e((()=>{ie=`Predictions-module__overlay___8579L`,ae=`Predictions-module__stage___XtXRs`,oe=`Predictions-module__stage-in___R-snD`,se=`Predictions-module__title___buCgS`,ce=`Predictions-module__title-in___LudFX`,le=`Predictions-module__pair___-jVKr`,ue=`Predictions-module__multi___5wTeA`,de=`Predictions-module__pairHeader___a2Pvn`,fe=`Predictions-module__pairOutcome___QVgsC`,pe=`Predictions-module__outcome-in___w5LKF`,me=`Predictions-module__pairOutcomeLeft___sxyzF`,he=`Predictions-module__pairOutcomeRight___TZCTV`,ge=`Predictions-module__pairName___VGY6W`,_e=`Predictions-module__pairMeta___FOKKV`,ve=`Predictions-module__pointsPill___UWGhS`,ye=`Predictions-module__pairOutcomeWinner___It6O-`,be=`Predictions-module__fallbackPercent___nvDJI`,xe=`Predictions-module__status___eB9-Q`,Se=`Predictions-module__timer___t--Ms`,Ce=`Predictions-module__timerValue___y6Y-h`,we=`Predictions-module__locked___9IH3p`,Te=`Predictions-module__result___PpQIo`,Ee=`Predictions-module__winnerLine___P4hcd`,De=`Predictions-module__winner-in___nh4pK`,Oe=`Predictions-module__winnerLead___fObmV`,ke=`Predictions-module__winnerDash___26uXy`,Ae=`Predictions-module__winnerPercent___tmZ4c`,je=`Predictions-module__winnerName___QMIDB`,Me=`Predictions-module__legend___H5dAy`,Ne=`Predictions-module__legendWrapped___SffUh`,Pe=`Predictions-module__legendItem___DgaPZ`,Fe=`Predictions-module__legendDot___3Mu1-`,Ie=`Predictions-module__legendWinner___Rdy1e`,Le=`Predictions-module__legendTitle___hgIMc`,Re=`Predictions-module__legendPoints___YwWyQ`,d=`Predictions-module__legendPercent___M9vjO`,f=`Predictions-module__strip___-px9T`,p=`Predictions-module__stripMulti___jbu--`,m=`Predictions-module__segment___2FWqo`,h=`Predictions-module__segment-in___HKoDs`,ze=`Predictions-module__segmentSurface___-0D-U`,Be=`Predictions-module__segmentMulti___GU5eq`,Ve=`Predictions-module__segmentLeft___Dwuu3`,He=`Predictions-module__segmentRight___n14gJ`,Ue=`Predictions-module__segmentCenter___ldla-`,We=`Predictions-module__segmentPercent___mi9qR`,Ge=`Predictions-module__segmentLoser___xgF2d`,Ke=`Predictions-module__dimmed___r6eHo`,qe=`Predictions-module__segmentWinner___tXgqy`,Je=`Predictions-module__winner-pulse___nnI5S`,Ye=`Predictions-module__popValue___Ia-yh`,Xe=`Predictions-module__value-pop___iWIA1`,g={overlay:ie,stage:ae,"stage-in":`Predictions-module__stage-in___R-snD`,stageIn:oe,title:se,"title-in":`Predictions-module__title-in___LudFX`,titleIn:ce,pair:le,multi:ue,pairHeader:de,pairOutcome:fe,"outcome-in":`Predictions-module__outcome-in___w5LKF`,outcomeIn:pe,pairOutcomeLeft:me,pairOutcomeRight:he,pairName:ge,pairMeta:_e,pointsPill:ve,pairOutcomeWinner:ye,fallbackPercent:be,status:xe,timer:Se,timerValue:Ce,locked:we,result:Te,winnerLine:Ee,"winner-in":`Predictions-module__winner-in___nh4pK`,winnerIn:De,winnerLead:Oe,winnerDash:ke,winnerPercent:Ae,winnerName:je,legend:Me,legendWrapped:Ne,legendItem:Pe,legendDot:Fe,legendWinner:Ie,legendTitle:Le,legendPoints:Re,legendPercent:d,strip:f,stripMulti:p,segment:m,"segment-in":`Predictions-module__segment-in___HKoDs`,segmentIn:h,segmentSurface:ze,segmentMulti:Be,segmentLeft:Ve,segmentRight:He,segmentCenter:Ue,segmentPercent:We,segmentLoser:Ge,dimmed:Ke,segmentWinner:qe,"winner-pulse":`Predictions-module__winner-pulse___nnI5S`,winnerPulse:Je,popValue:Ye,"value-pop":`Predictions-module__value-pop___iWIA1`,valuePop:Xe}})))()}var Qe;function $e(){return($e=e((()=>{Qe=`/MARS/assets/cancel-DA9R2BUz.ogg`})))()}var et;function tt(){return(tt=e((()=>{et=`/MARS/assets/lock-C6vIFQji.ogg`})))()}var nt;function rt(){return(rt=e((()=>{nt=`/MARS/assets/start-WWZZgCZQ.ogg`})))()}var it;function at(){return(at=e((()=>{it=`/MARS/assets/win-RXAVg05X.ogg`})))()}function ot(e){if(typeof Audio>`u`)return null;let t=_.get(e);if(t!==void 0)return t;let n=new Audio(lt[e]);return _.set(e,n),n}function st(){if(v===null)return;let e=v;v=null;try{e.pause(),e.currentTime=0}catch{}}function ct(e){st();let t=ot(e);if(t!==null){v=t;try{t.currentTime=0;let e=t.play();e!==void 0&&typeof e.catch==`function`&&e.catch(()=>{v===t&&(v=null)})}catch{v===t&&(v=null)}}}var lt,_,v;function ut(){return(ut=e((()=>{$e(),tt(),rt(),at(),lt={start:nt,lock:et,win:it,cancel:Qe},_=new Map,v=null})))()}function dt(){return(dt=e((()=>{u()})))()}function ft(){return(ft=e((()=>{n()})))()}function pt(){return(pt=e((()=>{t(),o(),i(),dt(),ft()})))()}function mt(e){let t=e.trim().replace(/^#/,``);if(t.length===3){let e=Number.parseInt(t[0]+t[0],16),n=Number.parseInt(t[1]+t[1],16),r=Number.parseInt(t[2]+t[2],16);return[e,n,r].every(Number.isFinite)?[e,n,r]:null}if(t.length===6){let e=Number.parseInt(t.slice(0,2),16),n=Number.parseInt(t.slice(2,4),16),r=Number.parseInt(t.slice(4,6),16);return[e,n,r].every(Number.isFinite)?[e,n,r]:null}return null}function y(e){let t=e/255;return t<=.04045?t/12.92:((t+.055)/1.055)**2.4}function ht([e,t,n]){return .2126*y(e)+.7152*y(t)+.0722*y(n)}function gt(e){let t=mt(e);if(t===null)return D;let n=ht(t);return 1.05/(n+.05)>=(n+.05)/(wt+.05)?D:E}function _t(e){if(e.length===2){let t=e.map(e=>{let t=e.color.trim().toLowerCase();return t===`blue`?S:t===`pink`?C:null}),n=new Set;for(let e of t)e!==null&&n.add(e);let r=0;return t.map((e,t)=>{if(e!==null)return e;for(;r<w.length&&n.has(w[r]);)r+=1;let i=w[r]??w[t%w.length]??`#3b6ff5`;return n.add(i),i})}return e.map((e,t)=>T[t%T.length]??`#3b6ff5`)}function b(e,t,n){if(t<=0)return!1;let r=Tt[n];return t>=(e.length*r.fontPx*.62+r.paddingPx)/r.stripPx*100}function vt(e){return e<=0?1:e<=5?e:Math.ceil(e/2)}function yt(e){let t=e.prediction.outcomes,n=t.length===2?`pair`:`multi`,r=_t(t);return{layout:n,shares:ne(t).map((e,t)=>{let n=r[t]??T[t%T.length]??`#3b6ff5`;return{...e,color:n,textColor:gt(n)}})}}function bt({display:e,secondsRemaining:t,winner:n}){if(e===`result`)return(0,x.jsx)(`div`,{className:`${g.status} ${g.result}`,"data-testid":`predictions-result`,children:n===null?`Прогноз завершён`:(0,x.jsxs)(`span`,{className:g.winnerLine,children:[(0,x.jsx)(`span`,{className:g.winnerLead,children:`Победил:`}),` `,(0,x.jsx)(`span`,{className:g.winnerName,children:n.title}),` `,(0,x.jsx)(`span`,{className:g.winnerDash,children:`—`}),` `,(0,x.jsx)(`span`,{className:g.winnerPercent,children:n.percentageLabel})]})});if(e===`locked`)return(0,x.jsx)(`div`,{className:`${g.status} ${g.locked}`,"data-testid":`predictions-timer`,children:`Закрыто`});let r=t===null?`--:--`:c(t);return(0,x.jsx)(`div`,{className:`${g.status} ${g.timer}`,"data-testid":`predictions-timer`,children:(0,x.jsx)(`span`,{className:`${g.timerValue} ${g.popValue}`,children:r},r)})}function xt({share:e,index:t,layout:n,isWinner:r,isLoser:i,alignClass:a,showLabel:o}){let s={flexGrow:e.widthPercent,color:e.textColor,"--seg-color":e.color,"--seg-index":t},c={backgroundColor:e.color};return(0,x.jsx)(`div`,{className:[g.segment,n===`multi`?g.segmentMulti:``,a,r?g.segmentWinner:``,i?g.segmentLoser:``].filter(Boolean).join(` `),"data-testid":`prediction-segment-${e.outcomeId}`,"data-winner":r?`true`:void 0,"data-dimmed":i?`true`:void 0,style:s,children:(0,x.jsx)(`div`,{className:g.segmentSurface,style:c,children:o?(0,x.jsx)(`span`,{className:`${g.segmentPercent} ${g.popValue}`,"data-testid":`prediction-bar-percent-${e.outcomeId}`,children:e.percentageLabel},e.percentageLabel):null})})}function St({share:e,side:t,showInBar:n,isWinner:r,isLoser:i}){let a={backgroundColor:e.color,color:e.textColor,"--seg-color":e.color};return(0,x.jsxs)(`div`,{className:[g.pairOutcome,t===`left`?g.pairOutcomeLeft:g.pairOutcomeRight,i?g.dimmed:``,r?g.pairOutcomeWinner:``].filter(Boolean).join(` `),"data-testid":`prediction-legend-${e.outcomeId}`,"data-winner":r?`true`:void 0,"data-dimmed":i?`true`:void 0,children:[(0,x.jsx)(`span`,{className:g.pairName,children:e.title}),(0,x.jsxs)(`span`,{className:g.pairMeta,children:[(0,x.jsx)(`span`,{className:g.pointsPill,"data-testid":`prediction-points-${e.outcomeId}`,style:a,children:(0,x.jsx)(`span`,{className:g.popValue,children:e.pointsLabel},e.pointsLabel)}),n?null:(0,x.jsx)(`span`,{className:g.fallbackPercent,"data-testid":`prediction-fallback-percent-${e.outcomeId}`,children:(0,x.jsx)(`span`,{className:g.popValue,children:e.percentageLabel},e.percentageLabel)})]})]})}function Ct({view:e}){let{prediction:t,display:n,secondsRemaining:r}=e,{layout:i,shares:a}=yt(e),o=n===`result`?a.find(t=>t.outcomeId===e.winnerOutcomeId)??null:null,s=e=>o!==null&&e.outcomeId===o.outcomeId,c=e=>o!==null&&e.outcomeId!==o.outcomeId,l=a.filter(e=>e.widthPercent>0);return(0,x.jsx)(`div`,{className:g.overlay,"data-testid":`obs-predictions`,"data-display":n,"data-layout":i,"data-outcome-count":a.length,children:(0,x.jsxs)(`div`,{className:g.stage,children:[(0,x.jsx)(`h1`,{className:g.title,"data-testid":`predictions-title`,title:t.title,children:t.title}),i===`pair`?(0,x.jsxs)(`div`,{className:g.pair,children:[(0,x.jsxs)(`div`,{className:g.pairHeader,children:[(0,x.jsx)(St,{share:a[0],side:`left`,showInBar:b(a[0].percentageLabel,a[0].widthPercent,i),isWinner:s(a[0]),isLoser:c(a[0])}),(0,x.jsx)(bt,{display:n,secondsRemaining:r,winner:o}),(0,x.jsx)(St,{share:a[1],side:`right`,showInBar:b(a[1].percentageLabel,a[1].widthPercent,i),isWinner:s(a[1]),isLoser:c(a[1])})]}),(0,x.jsx)(`div`,{className:g.strip,"data-testid":`predictions-strip`,children:l.map(e=>{let t=a.findIndex(t=>t.outcomeId===e.outcomeId),n=t===0?g.segmentLeft:g.segmentRight;return(0,x.jsx)(xt,{share:e,index:t,layout:i,isWinner:s(e),isLoser:c(e),alignClass:n,showLabel:b(e.percentageLabel,e.widthPercent,i)},e.outcomeId)})})]}):(0,x.jsxs)(`div`,{className:g.multi,children:[(0,x.jsx)(`div`,{className:`${g.legend} ${a.length>5?g.legendWrapped:``}`,"data-testid":`predictions-legend`,style:{gridTemplateColumns:`repeat(${vt(a.length)}, minmax(0, 1fr))`},children:a.map(e=>{let t=b(e.percentageLabel,e.widthPercent,i),n={"--dot-color":e.color};return(0,x.jsxs)(`div`,{className:[g.legendItem,c(e)?g.dimmed:``,s(e)?g.legendWinner:``].filter(Boolean).join(` `),"data-testid":`prediction-legend-${e.outcomeId}`,"data-winner":s(e)?`true`:void 0,"data-dimmed":c(e)?`true`:void 0,style:n,children:[(0,x.jsx)(`span`,{className:g.legendDot,style:{backgroundColor:e.color},"aria-hidden":`true`}),(0,x.jsx)(`span`,{className:g.legendTitle,children:e.title}),(0,x.jsx)(`span`,{className:g.legendPoints,"data-testid":`prediction-points-${e.outcomeId}`,children:(0,x.jsx)(`span`,{className:g.popValue,children:e.pointsLabel},e.pointsLabel)}),t?null:(0,x.jsx)(`span`,{className:g.legendPercent,"data-testid":`prediction-fallback-percent-${e.outcomeId}`,children:(0,x.jsx)(`span`,{className:g.popValue,children:e.percentageLabel},e.percentageLabel)})]},e.outcomeId)})}),(0,x.jsx)(bt,{display:n,secondsRemaining:r,winner:o}),(0,x.jsx)(`div`,{className:`${g.strip} ${g.stripMulti}`,"data-testid":`predictions-strip`,children:l.map((e,t)=>(0,x.jsx)(xt,{share:e,index:t,layout:i,isWinner:s(e),isLoser:c(e),alignClass:g.segmentCenter,showLabel:b(e.percentageLabel,e.widthPercent,i)},e.outcomeId))})]})]})})}var x,S,C,w,T,E,D,wt,Tt;function Et(){return(Et=e((()=>{t(),u(),Ze(),pt(),x=r(),S=`#3b6ff5`,C=`#e0218a`,w=[S,C],T=[`#2563eb`,`#db2777`,`#7c3aed`,`#dc2626`,`#d97706`,`#059669`,`#0891b2`,`#65a30d`,`#ea580c`,`#c026d3`],E=`#10121f`,D=`#ffffff`,wt=ht(mt(E)??[16,18,31]),Tt={pair:{fontPx:34,paddingPx:38,stripPx:920},multi:{fontPx:27,paddingPx:24,stripPx:920}}})))()}function Dt(){let[e,t]=(0,Ot.useState)(null),n=e=>{ct(e),t(e)};return(0,O.jsxs)(`div`,{"data-testid":`prediction-sound-demo`,style:{boxSizing:`border-box`,padding:24,color:`#fff`,fontFamily:`system-ui, sans-serif`},children:[(0,O.jsx)(`h2`,{style:{margin:`0 0 8px`,fontSize:20},children:`Звуки предсказаний`}),(0,O.jsx)(`p`,{style:{margin:`0 0 16px`,opacity:.8},children:`Автозапуска нет: звук проигрывается только после нажатия на кнопку.`}),(0,O.jsx)(`div`,{style:{display:`flex`,flexWrap:`wrap`,gap:8},children:k.map(({cue:e,label:t})=>(0,O.jsx)(`button`,{type:`button`,"data-testid":`prediction-sound-${e}`,onClick:()=>n(e),style:{padding:`8px 14px`,border:`1px solid rgb(255 255 255 / 35%)`,borderRadius:8,background:`rgb(17 24 39 / 90%)`,color:`#fff`,fontSize:14,cursor:`pointer`},children:t},e))}),(0,O.jsx)(`p`,{"data-testid":`prediction-sound-status`,style:{margin:`16px 0 0`,opacity:.9},children:e===null?`Звук ещё не запускался`:`Последний сигнал: ${kt(e)}`})]})}var Ot,O,k,kt;function At(){return(At=e((()=>{Ot=t(),ut(),O=r(),k=[{cue:`start`,label:`Старт`},{cue:`lock`,label:`Закрыто`},{cue:`win`,label:`Победитель`},{cue:`cancel`,label:`Отмена`}],kt=e=>k.find(t=>t.cue===e)?.label??e})))()}function A(e,t,n,r=`blue`){return{id:e,title:t,channelPoints:n,color:r}}function j(e){let{title:t=`Кто победит?`,display:n=`active`,secondsRemaining:r=42,winnerOutcomeId:i=null,outcomes:a}=e;return{prediction:{id:`story-prediction`,title:t,phase:n===`result`?`resolved`:n===`locked`?`locked`:`active`,startedAt:`2026-12-26T12:00:00.000Z`,locksAt:n===`active`?`2026-12-26T12:01:00.000Z`:null,endedAt:n===`result`?`2026-12-26T12:02:00.000Z`:null,winningOutcomeId:n===`result`?i:null,outcomes:a},display:n,secondsRemaining:n===`active`?r:null,winnerOutcomeId:n===`result`?i:null}}function M(e,t){return n=>(0,F.jsx)(`div`,{style:{...Rt,position:`relative`,width:e,height:t,overflow:`hidden`,transform:`translateZ(0)`},children:(0,F.jsx)(n,{})})}function N(e,t){return e.querySelector(`[data-testid="${t}"]`)?.textContent??``}function P(e,t){let n=e.querySelector(`[data-testid="${t}"]`);if(!(n instanceof HTMLElement))throw Error(`Не найден элемент ${t}`);return n}async function jt(e,t){await new Promise(e=>setTimeout(e,1400));let n=P(e,`predictions-strip`).getBoundingClientRect().width;I(n).toBeGreaterThan(0);for(let r of ne(t)){let t=e.querySelector(`[data-testid="prediction-segment-${r.outcomeId}"]`);if(r.widthPercent<=0){I(t).toBeNull();continue}if(I(t).not.toBeNull(),!(t instanceof HTMLElement))throw Error(`Сегмент ${r.outcomeId} не найден`);let i=t.getBoundingClientRect().width/n*100;I(Math.abs(i-r.widthPercent)).toBeLessThan(.15)}}var F,I,L,Mt,R,Nt,z,B,Pt,Ft,It,Lt,Rt,V,H,U,W,G,K,q,J,Y,X,Z,Q,$,zt;function Bt(){return(Bt=e((()=>{u(),Et(),At(),F=r(),{expect:I,within:L}=__STORYBOOK_MODULE_TEST__,Mt=j({title:`Кто победит в матче?`,secondsRemaining:42,outcomes:[A(`yes`,`Да`,500,`blue`),A(`no`,`Нет`,500,`pink`)]}),R=j({title:`Успеет ли стример закончить марафон?`,secondsRemaining:128,outcomes:[A(`yes`,`Да, стрим пройдёт по плану`,1200,`blue`),A(`no`,`Нет, всё сломается`,300,`pink`)]}),Nt=j({title:`Нулевые ставки: делим поровну`,secondsRemaining:60,outcomes:[A(`yes`,`Да`,0,`blue`),A(`no`,`Нет`,0,`pink`)]}),z=j({title:`Какой фильм смотрим в пятницу?`,secondsRemaining:95,outcomes:[A(`a`,`Интерстеллар`,600,`blue`),A(`b`,`Дюна`,250,`pink`),A(`c`,`Марсианин`,100,`blue`),A(`d`,`Гравитация`,45,`pink`),A(`e`,`Солярис`,0,`blue`)]}),B=j({title:`Десять вариантов развития стрима`,secondsRemaining:75,outcomes:Array.from({length:10},(e,t)=>A(`o${t+1}`,t===1?`Очень длинное название варианта, которое должно обрезаться в легенде`:`Вариант ${t+1}`,[1200,900,700,500,350,200,120,60,10,0][t]??0,t%2==0?`blue`:`pink`))}),Pt=j({title:`Ставки закрыты: кто победит?`,display:`locked`,outcomes:R.prediction.outcomes}),Ft=j({title:`Кто победит в матче?`,display:`result`,winnerOutcomeId:`yes`,outcomes:[A(`yes`,`Да`,800,`blue`),A(`no`,`Нет`,200,`pink`)]}),It=j({title:`Какой фильм смотрим в пятницу?`,display:`result`,winnerOutcomeId:`b`,outcomes:z.prediction.outcomes}),Lt=j({title:`Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться ровно после второй`,secondsRemaining:17,outcomes:[A(`yes`,`Очень длинное название первого исхода, которое не помещается в строку`,700,`blue`),A(`no`,`Ещё одно очень длинное название второго исхода, которое тоже обрезается`,300,`pink`)]}),Rt={backgroundColor:`#111827`,backgroundImage:`linear-gradient(45deg, #1f2937 25%, transparent 25%, transparent 75%, #1f2937 75%), linear-gradient(45deg, #1f2937 25%, transparent 25%, transparent 75%, #1f2937 75%)`,backgroundPosition:`0 0, 20px 20px`,backgroundSize:`40px 40px`},V={title:`OBS Components/Predictions`,component:Ct,parameters:{layout:`fullscreen`,docs:{description:{component:`Оверлей предсказаний Twitch поверх прозрачного фона: заголовок, исходы, баллы, таймер/закрытие/победитель и полоса долей. Масштабируется через container queries от базовой ширины 960 px; в приложении данные приходят из usePredictionOverlay.`}}},decorators:[M(960,420)],tags:[`autodocs`,`overlay`]},H={args:{view:Mt},play:async({canvasElement:e})=>{let t=P(e,`obs-predictions`);I(t.getAttribute(`data-layout`)).toBe(`pair`),I(N(e,`predictions-title`)).toBe(`Кто победит в матче?`),I(N(e,`predictions-timer`)).toBe(`00:42`),I(N(e,`prediction-points-yes`)).toBe(`500`),I(N(e,`prediction-points-no`)).toBe(`500`),I(N(e,`prediction-bar-percent-yes`)).toBe(`50%`),I(N(e,`prediction-bar-percent-no`)).toBe(`50%`),I(t.scrollWidth).toBeLessThanOrEqual(t.clientWidth+1)}},U={args:{view:R},play:async({canvasElement:e})=>{I(N(e,`predictions-timer`)).toBe(`02:08`),I(N(e,`prediction-points-yes`)).toBe(`1.2K`),I(N(e,`prediction-points-no`)).toBe(`300`),I(N(e,`prediction-bar-percent-yes`)).toBe(`80%`),I(N(e,`prediction-bar-percent-no`)).toBe(`20%`),await jt(e,R.prediction.outcomes)}},W={args:{view:Nt},play:async({canvasElement:e})=>{I(N(e,`prediction-points-yes`)).toBe(`0`),I(N(e,`prediction-points-no`)).toBe(`0`),I(N(e,`prediction-bar-percent-yes`)).toBe(`50%`),I(N(e,`prediction-bar-percent-no`)).toBe(`50%`),I(P(e,`prediction-segment-yes`).style.flexGrow).toBe(`50`),I(P(e,`prediction-segment-no`).style.flexGrow).toBe(`50`)}},G={args:{view:z},play:async({canvasElement:e})=>{let t=P(e,`obs-predictions`);I(t.getAttribute(`data-layout`)).toBe(`multi`);let n=P(e,`predictions-legend`);I(n.className).not.toContain(`legendWrapped`),I(e.querySelectorAll(`[data-testid^="prediction-legend-"]`)).toHaveLength(5),I(e.querySelectorAll(`[data-testid^="prediction-segment-"]`)).toHaveLength(4),I(N(e,`prediction-bar-percent-c`)).toBe(`10%`),I(N(e,`prediction-fallback-percent-d`)).toBe(`5%`),I(N(e,`prediction-fallback-percent-e`)).toBe(`0%`),I(e.querySelector(`[data-testid="prediction-segment-e"]`)).toBeNull(),I(N(e,`predictions-timer`)).toBe(`01:35`)}},K={args:{view:B},play:async({canvasElement:e})=>{let t=P(e,`obs-predictions`),n=P(e,`predictions-legend`);I(n.className).toContain(`legendWrapped`),I(n.style.gridTemplateColumns).toContain(`repeat(5`),I(e.querySelectorAll(`[data-testid^="prediction-legend-"]`)).toHaveLength(10),I(e.querySelectorAll(`[data-testid^="prediction-segment-"]`)).toHaveLength(9),I(N(e,`prediction-fallback-percent-o9`)).toBe(`<1%`),I(N(e,`prediction-fallback-percent-o10`)).toBe(`0%`),I(e.querySelector(`[data-testid="prediction-segment-o10"]`)).toBeNull(),I(t.scrollWidth).toBeLessThanOrEqual(t.clientWidth+1),await jt(e,B.prediction.outcomes)}},q={args:{view:Pt},play:async({canvasElement:e})=>{I(N(e,`predictions-timer`)).toBe(`Закрыто`),I(e.querySelector(`[data-testid="predictions-result"]`)).toBeNull(),I(e.querySelector(`[data-testid="prediction-segment-yes"]`)).not.toBeNull(),I(N(e,`prediction-points-yes`)).toBe(`1.2K`)}},J={args:{view:Ft},play:async({canvasElement:e})=>{I(N(e,`predictions-result`)).toBe(`Победил: Да — 80%`),I(P(e,`prediction-segment-yes`).getAttribute(`data-winner`)).toBe(`true`),I(P(e,`prediction-segment-no`).getAttribute(`data-dimmed`)).toBe(`true`);let t=P(e,`prediction-segment-yes`),n=P(e,`prediction-segment-no`);await a(()=>Number(getComputedStyle(n).opacity)<.5&&Number(getComputedStyle(t).opacity)>.8),I(Number(getComputedStyle(t).opacity)).toBeGreaterThan(.8),I(Number(getComputedStyle(n).opacity)).toBeLessThan(.5)}},Y={args:{view:It},play:async({canvasElement:e})=>{I(N(e,`predictions-result`)).toBe(`Победил: Дюна — 25%`),I(P(e,`prediction-legend-b`).getAttribute(`data-winner`)).toBe(`true`),I(P(e,`prediction-legend-a`).getAttribute(`data-dimmed`)).toBe(`true`),I(P(e,`prediction-segment-b`).getAttribute(`data-winner`)).toBe(`true`)}},X={args:{view:Lt},play:async({canvasElement:e})=>{let t=P(e,`predictions-title`);I(t.textContent).toBe(`Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться ровно после второй`);let n=getComputedStyle(t);I(n.webkitLineClamp).toBe(`2`);let r=L(e).getByText(`Очень длинное название первого исхода, которое не помещается в строку`);I(r.scrollWidth).toBeGreaterThan(r.clientWidth);let i=P(e,`obs-predictions`);I(i.scrollWidth).toBeLessThanOrEqual(i.clientWidth+1)}},Z={args:{view:B},decorators:[M(420,320)],play:async({canvasElement:e})=>{let t=P(e,`obs-predictions`),n=t.parentElement;if(I(t.getBoundingClientRect().width).toBeCloseTo(420,0),n!==null){let e=t.getBoundingClientRect(),r=n.getBoundingClientRect();I(e.left).toBeGreaterThanOrEqual(r.left-1),I(e.right).toBeLessThanOrEqual(r.right+1)}I(t.scrollWidth).toBeLessThanOrEqual(t.clientWidth+1),I(N(e,`predictions-timer`)).toBe(`01:15`),I(P(e,`predictions-legend`).className).toContain(`legendWrapped`)}},Q={args:{view:z},decorators:[M(960,420)],play:async({canvasElement:e})=>{let t=P(e,`obs-predictions`);I(t.getBoundingClientRect().width).toBeCloseTo(960,0),I(t.scrollWidth).toBeLessThanOrEqual(t.clientWidth+1),I(e.querySelectorAll(`[data-testid^="prediction-legend-"]`)).toHaveLength(5),I(N(e,`predictions-timer`)).toBe(`01:35`)}},$={render:()=>(0,F.jsx)(Dt,{}),play:async({canvasElement:e})=>{let t=L(e);I(t.getByTestId(`prediction-sound-status`).textContent).toBe(`Звук ещё не запускался`);for(let e of[`Старт`,`Закрыто`,`Победитель`,`Отмена`])I(t.getByRole(`button`,{name:e})).toBeTruthy()}},H.parameters={...H.parameters,docs:{...H.parameters?.docs,source:{originalSource:`{
  args: {
    view: twoOutcomesEven
  },
  play: async ({
    canvasElement
  }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getAttribute("data-layout")).toBe("pair");
    expect(text(canvasElement, "predictions-title")).toBe("Кто победит в матче?");
    expect(text(canvasElement, "predictions-timer")).toBe("00:42");
    expect(text(canvasElement, "prediction-points-yes")).toBe("500");
    expect(text(canvasElement, "prediction-points-no")).toBe("500");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("50%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("50%");
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
  }
}`,...H.parameters?.docs?.source}}},U.parameters={...U.parameters,docs:{...U.parameters?.docs,source:{originalSource:`{
  args: {
    view: twoOutcomesUnequal
  },
  play: async ({
    canvasElement
  }) => {
    expect(text(canvasElement, "predictions-timer")).toBe("02:08");
    expect(text(canvasElement, "prediction-points-yes")).toBe("1.2K");
    expect(text(canvasElement, "prediction-points-no")).toBe("300");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("80%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("20%");
    await expectProportionalSegments(canvasElement, twoOutcomesUnequal.prediction.outcomes);
  }
}`,...U.parameters?.docs?.source}}},W.parameters={...W.parameters,docs:{...W.parameters?.docs,source:{originalSource:`{
  args: {
    view: zeroBets
  },
  play: async ({
    canvasElement
  }) => {
    expect(text(canvasElement, "prediction-points-yes")).toBe("0");
    expect(text(canvasElement, "prediction-points-no")).toBe("0");
    expect(text(canvasElement, "prediction-bar-percent-yes")).toBe("50%");
    expect(text(canvasElement, "prediction-bar-percent-no")).toBe("50%");
    expect(element(canvasElement, "prediction-segment-yes").style.flexGrow).toBe("50");
    expect(element(canvasElement, "prediction-segment-no").style.flexGrow).toBe("50");
  }
}`,...W.parameters?.docs?.source}}},G.parameters={...G.parameters,docs:{...G.parameters?.docs,source:{originalSource:`{
  args: {
    view: fiveOutcomes
  },
  play: async ({
    canvasElement
  }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getAttribute("data-layout")).toBe("multi");
    const legend = element(canvasElement, "predictions-legend");
    expect(legend.className).not.toContain("legendWrapped");
    expect(canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')).toHaveLength(5);
    expect(canvasElement.querySelectorAll('[data-testid^="prediction-segment-"]')).toHaveLength(4);
    expect(text(canvasElement, "prediction-bar-percent-c")).toBe("10%");
    expect(text(canvasElement, "prediction-fallback-percent-d")).toBe("5%");
    expect(text(canvasElement, "prediction-fallback-percent-e")).toBe("0%");
    expect(canvasElement.querySelector('[data-testid="prediction-segment-e"]')).toBeNull();
    expect(text(canvasElement, "predictions-timer")).toBe("01:35");
  }
}`,...G.parameters?.docs?.source}}},K.parameters={...K.parameters,docs:{...K.parameters?.docs,source:{originalSource:`{
  args: {
    view: tenOutcomes
  },
  play: async ({
    canvasElement
  }) => {
    const root = element(canvasElement, "obs-predictions");
    const legend = element(canvasElement, "predictions-legend");
    expect(legend.className).toContain("legendWrapped");
    expect(legend.style.gridTemplateColumns).toContain("repeat(5");
    expect(canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')).toHaveLength(10);
    expect(canvasElement.querySelectorAll('[data-testid^="prediction-segment-"]')).toHaveLength(9);
    expect(text(canvasElement, "prediction-fallback-percent-o9")).toBe("<1%");
    expect(text(canvasElement, "prediction-fallback-percent-o10")).toBe("0%");
    expect(canvasElement.querySelector('[data-testid="prediction-segment-o10"]')).toBeNull();
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
    await expectProportionalSegments(canvasElement, tenOutcomes.prediction.outcomes);
  }
}`,...K.parameters?.docs?.source}}},q.parameters={...q.parameters,docs:{...q.parameters?.docs,source:{originalSource:`{
  args: {
    view: lockedView
  },
  play: async ({
    canvasElement
  }) => {
    expect(text(canvasElement, "predictions-timer")).toBe("Закрыто");
    expect(canvasElement.querySelector('[data-testid="predictions-result"]')).toBeNull();
    expect(canvasElement.querySelector('[data-testid="prediction-segment-yes"]')).not.toBeNull();
    expect(text(canvasElement, "prediction-points-yes")).toBe("1.2K");
  }
}`,...q.parameters?.docs?.source}}},J.parameters={...J.parameters,docs:{...J.parameters?.docs,source:{originalSource:`{
  args: {
    view: winnerResult
  },
  play: async ({
    canvasElement
  }) => {
    expect(text(canvasElement, "predictions-result")).toBe("Победил: Да — 80%");
    expect(element(canvasElement, "prediction-segment-yes").getAttribute("data-winner")).toBe("true");
    expect(element(canvasElement, "prediction-segment-no").getAttribute("data-dimmed")).toBe("true");
    const winner = element(canvasElement, "prediction-segment-yes");
    const loser = element(canvasElement, "prediction-segment-no");
    await waitFor(() => Number(getComputedStyle(loser).opacity) < 0.5 && Number(getComputedStyle(winner).opacity) > 0.8);
    expect(Number(getComputedStyle(winner).opacity)).toBeGreaterThan(0.8);
    expect(Number(getComputedStyle(loser).opacity)).toBeLessThan(0.5);
  }
}`,...J.parameters?.docs?.source}}},Y.parameters={...Y.parameters,docs:{...Y.parameters?.docs,source:{originalSource:`{
  args: {
    view: multiWinnerResult
  },
  play: async ({
    canvasElement
  }) => {
    expect(text(canvasElement, "predictions-result")).toBe("Победил: Дюна — 25%");
    expect(element(canvasElement, "prediction-legend-b").getAttribute("data-winner")).toBe("true");
    expect(element(canvasElement, "prediction-legend-a").getAttribute("data-dimmed")).toBe("true");
    expect(element(canvasElement, "prediction-segment-b").getAttribute("data-winner")).toBe("true");
  }
}`,...Y.parameters?.docs?.source}}},X.parameters={...X.parameters,docs:{...X.parameters?.docs,source:{originalSource:`{
  args: {
    view: longText
  },
  play: async ({
    canvasElement
  }) => {
    const title = element(canvasElement, "predictions-title");
    expect(title.textContent).toBe("Очень длинный заголовок прогноза, который занимает больше двух строк и должен обрезаться ровно после второй");
    const style = getComputedStyle(title);
    expect(style.webkitLineClamp).toBe("2");
    const name = within(canvasElement).getByText("Очень длинное название первого исхода, которое не помещается в строку");
    expect(name.scrollWidth).toBeGreaterThan(name.clientWidth);
    const root = element(canvasElement, "obs-predictions");
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
  }
}`,...X.parameters?.docs?.source}}},Z.parameters={...Z.parameters,docs:{...Z.parameters?.docs,source:{originalSource:`{
  args: {
    view: tenOutcomes
  },
  decorators: [frame(420, 320)],
  play: async ({
    canvasElement
  }) => {
    const root = element(canvasElement, "obs-predictions");
    const frameElement = root.parentElement;
    expect(root.getBoundingClientRect().width).toBeCloseTo(420, 0);
    if (frameElement !== null) {
      const rootRect = root.getBoundingClientRect();
      const frameRect = frameElement.getBoundingClientRect();
      expect(rootRect.left).toBeGreaterThanOrEqual(frameRect.left - 1);
      expect(rootRect.right).toBeLessThanOrEqual(frameRect.right + 1);
    }
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
    expect(text(canvasElement, "predictions-timer")).toBe("01:15");
    expect(element(canvasElement, "predictions-legend").className).toContain("legendWrapped");
  }
}`,...Z.parameters?.docs?.source}}},Q.parameters={...Q.parameters,docs:{...Q.parameters?.docs,source:{originalSource:`{
  args: {
    view: fiveOutcomes
  },
  decorators: [frame(960, 420)],
  play: async ({
    canvasElement
  }) => {
    const root = element(canvasElement, "obs-predictions");
    expect(root.getBoundingClientRect().width).toBeCloseTo(960, 0);
    expect(root.scrollWidth).toBeLessThanOrEqual(root.clientWidth + 1);
    expect(canvasElement.querySelectorAll('[data-testid^="prediction-legend-"]')).toHaveLength(5);
    expect(text(canvasElement, "predictions-timer")).toBe("01:35");
  }
}`,...Q.parameters?.docs?.source}}},$.parameters={...$.parameters,docs:{...$.parameters?.docs,source:{originalSource:`{
  render: () => <SoundDemoPanel />,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    expect(canvas.getByTestId("prediction-sound-status").textContent).toBe("Звук ещё не запускался");
    for (const label of ["Старт", "Закрыто", "Победитель", "Отмена"]) {
      expect(canvas.getByRole("button", {
        name: label
      })).toBeTruthy();
    }
  }
}`,...$.parameters?.docs?.source}}},zt=[`TwoOutcomesEven`,`TwoOutcomesUnequal`,`ZeroBets`,`FiveOutcomes`,`TenOutcomes`,`Locked`,`WinnerResult`,`MultiWinnerResult`,`LongText`,`Narrow420`,`Base960`,`SoundDemo`]})))()}Bt();export{Q as Base960,G as FiveOutcomes,q as Locked,X as LongText,Y as MultiWinnerResult,Z as Narrow420,$ as SoundDemo,K as TenOutcomes,H as TwoOutcomesEven,U as TwoOutcomesUnequal,J as WinnerResult,W as ZeroBets,zt as __namedExportsOrder,V as default};