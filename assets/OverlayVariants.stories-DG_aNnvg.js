import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{c as n,i as r,n as i,o as a,r as o,s,t as c}from"./StreamOverlayHost-CH9KkMVM.js";import{o as l,t as u}from"./__fixtures__-i9tu_dop.js";import{n as d,t as f}from"./seedOverlayStore-OSweTTUj.js";var p,m,h,g,_,v,y,b,x,S,C,w,T,E;function D(){return(D=e((()=>{u(),n(),i(),r(),f(),p=t(),m=e=>{if(e===void 0){window.localStorage.removeItem(o);return}window.localStorage.setItem(o,e)},h=e=>(m(e),d(),(0,p.jsx)(l,{children:(0,p.jsx)(c,{})})),g={title:`Stream Components/SoundRequest/StreamOverlay/Variants`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:"Варианты оформления оверлея для OBS. Тема выбирается на `/sr` и хранится в RootState и localStorage; в самом кадре кнопок нет."}}},tags:[`autodocs`],render:()=>h(`classic`)},_={render:()=>h(`classic`)},v={render:()=>h(`vinyl`)},y={render:()=>h(`cassette`)},b={render:()=>h(`polaroid`)},x={render:()=>h(`neon`)},S={render:()=>h(`pixel`)},C={render:()=>h(`terminal`)},w={render:()=>h(`poster`)},T={render:()=>(0,p.jsx)(`div`,{style:{padding:20,color:`#e8edf5`,fontFamily:`monospace`},children:a.map(e=>(0,p.jsxs)(`div`,{children:[e,` → `,s[e].label]},e))})},_.parameters={..._.parameters,docs:{..._.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("classic")
}`,..._.parameters?.docs?.source}}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("vinyl")
}`,...v.parameters?.docs?.source}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("cassette")
}`,...y.parameters?.docs?.source}}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("polaroid")
}`,...b.parameters?.docs?.source}}},x.parameters={...x.parameters,docs:{...x.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("neon")
}`,...x.parameters?.docs?.source}}},S.parameters={...S.parameters,docs:{...S.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("pixel")
}`,...S.parameters?.docs?.source}}},C.parameters={...C.parameters,docs:{...C.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("terminal")
}`,...C.parameters?.docs?.source}}},w.parameters={...w.parameters,docs:{...w.parameters?.docs,source:{originalSource:`{
  render: () => renderVariant("poster")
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
}`,...T.parameters?.docs?.source},description:{story:`Реестр и порядок не разошлись — история ловит расхождение.`,...T.parameters?.docs?.description}}},E=[`Classic`,`Vinyl`,`Cassette`,`Polaroid`,`Neon`,`Pixel`,`Terminal`,`Poster`,`RegistrySanity`]})))()}D();export{y as Cassette,_ as Classic,x as Neon,S as Pixel,b as Polaroid,w as Poster,T as RegistrySanity,C as Terminal,v as Vinyl,E as __namedExportsOrder,g as default};