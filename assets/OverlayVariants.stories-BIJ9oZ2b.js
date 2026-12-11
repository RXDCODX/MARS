import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{c as n,i as r,n as i,o as a,r as o,s,t as c}from"./StreamOverlayHost-Dhxn3wDM.js";import{a as l,t as u}from"./__fixtures__-A_Lm9c4K.js";import{n as d,t as f}from"./seedOverlayStore-DhEBYLOc.js";var p,m,h,g,_,v,y,b,x,S,C,w,T,E;function D(){return(D=e((()=>{u(),n(),i(),r(),f(),p=t(),m=e=>{if(e===void 0){window.localStorage.removeItem(o);return}window.localStorage.setItem(o,e)},h=e=>(m(e),d(),(0,p.jsx)(l,{children:(0,p.jsx)(c,{})})),g={title:`Stream Components/SoundRequest/StreamOverlay/Variants`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:"Варианты оформления оверлея для OBS. Тема выбирается на `/sr` и хранится в RootState и localStorage; в самом кадре кнопок нет."}}},tags:[`autodocs`],render:()=>h(`classic`)},_={render:()=>h(`classic`)},v={render:()=>h(`lower-third`)},y={render:()=>h(`corner-card`)},b={render:()=>h(`ticker`)},x={render:()=>h(`header-bar`)},S={render:()=>h(`split-panel`)},C={render:()=>h(`blur-stage`)},w={render:()=>h(`minimal-chip`)},T={render:()=>(0,p.jsx)(`div`,{style:{padding:20,color:`#e8edf5`,fontFamily:`monospace`},children:a.map(e=>(0,p.jsxs)(`div`,{children:[e,` → `,s[e].label]},e))})},_.parameters={..._.parameters,docs:{..._.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("classic")
}`,..._.parameters?.docs?.source}}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("lower-third")
}`,...v.parameters?.docs?.source}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("corner-card")
}`,...y.parameters?.docs?.source}}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("ticker")
}`,...b.parameters?.docs?.source}}},x.parameters={...x.parameters,docs:{...x.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("header-bar")
}`,...x.parameters?.docs?.source}}},S.parameters={...S.parameters,docs:{...S.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("split-panel")
}`,...S.parameters?.docs?.source}}},C.parameters={...C.parameters,docs:{...C.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("blur-stage")
}`,...C.parameters?.docs?.source}}},w.parameters={...w.parameters,docs:{...w.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("minimal-chip")
}`,...w.parameters?.docs?.source}}},T.parameters={...T.parameters,docs:{...T.parameters?.docs,source:{originalSource:`{
  render: () => <div style={{
    padding: 20,
    color: "#e8edf5",
    fontFamily: "monospace"
  }}>
      {OVERLAY_ORDER.map(variantId => <div key={variantId}>
          {variantId} → {OVERLAY_REGISTRY[variantId].label}
        </div>)}
    </div>
}`,...T.parameters?.docs?.source},description:{story:`Реестр и порядок не разошлись — история ловит расхождение.`,...T.parameters?.docs?.description}}},E=[`Classic`,`LowerThird`,`CornerCard`,`Ticker`,`HeaderBar`,`SplitPanel`,`BlurStage`,`MinimalChip`,`RegistrySanity`]})))()}D();export{C as BlurStage,_ as Classic,y as CornerCard,x as HeaderBar,v as LowerThird,w as MinimalChip,T as RegistrySanity,S as SplitPanel,b as Ticker,E as __namedExportsOrder,g as default};