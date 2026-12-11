import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{i as n,l as r,n as i,o as a,r as o,s,t as c,u as l}from"./SoundRequestLayoutHost-BxkOtALS.js";import{a as u,i as d,t as f}from"./__fixtures__-A_Lm9c4K.js";var p,m,h,g,_,v,y,b,x;function S(){return(S=e((()=>{f(),n(),l(),s(),i(),p=t(),m=e=>{if(e===void 0){window.localStorage.removeItem(o);return}window.localStorage.setItem(o,e)},h={title:`Stream Components/SoundRequest/Player/Layouts`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:`Хост раскладок: рендерит выбранную тему и общий переключатель в правом нижнем углу. Тема хранится в localStorage и в ?layout=.`}}},tags:[`autodocs`],render:()=>(m(void 0),d(),(0,p.jsx)(u,{children:(0,p.jsx)(c,{})}))},g={},_={render:()=>(m(`bento`),d(),(0,p.jsx)(u,{children:(0,p.jsx)(c,{})})),play:async({canvasElement:e})=>{e.querySelector(`[data-testid="sr-layout-switcher"] button`)?.click(),await new Promise(e=>setTimeout(e,150))}},v={play:async({canvasElement:e})=>{e.querySelector(`[data-testid="sr-layout-switcher"] button`)?.click(),await new Promise(e=>setTimeout(e,150))}},y={render:()=>(0,p.jsx)(u,{width:420,height:520,children:(0,p.jsx)(`div`,{style:{position:`relative`,width:`100%`,height:`100%`,background:`#0b0f15`},children:(0,p.jsx)(a,{currentLayout:`deck`,onSelect:()=>{}})})}),play:async({canvasElement:e})=>{e.querySelector(`[data-testid="sr-layout-switcher"] button`)?.click(),await new Promise(e=>setTimeout(e,150))}},b={render:()=>(0,p.jsx)(`div`,{style:{padding:20,color:`#e8edf5`,fontFamily:`monospace`},children:Object.values(r).map(e=>(0,p.jsxs)(`div`,{children:[e.id,` → `,e.label]},e.id))})},g.parameters={...g.parameters,docs:{...g.parameters?.docs,source:{originalSource:`{}`,...g.parameters?.docs?.source},description:{story:`Классический пульт с кнопкой смены темы.`,...g.parameters?.docs?.description}}},_.parameters={..._.parameters,docs:{..._.parameters?.docs,source:{originalSource:`{
  render: () => {
    setStoredLayout("bento");
    seedPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestLayoutHost />
      </PlayerStoryStage>;
  },
  play: async ({
    canvasElement
  }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>('[data-testid="sr-layout-switcher"] button');
    trigger?.click();
    await new Promise(resolve => setTimeout(resolve, 150));
  }
}`,..._.parameters?.docs?.source},description:{story:`Кнопка смены темы поверх раскладки Bento.`,..._.parameters?.docs?.description}}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  play: async ({
    canvasElement
  }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>('[data-testid="sr-layout-switcher"] button');
    trigger?.click();
    await new Promise(resolve => setTimeout(resolve, 150));
  }
}`,...v.parameters?.docs?.source},description:{story:`Список тем открыт.`,...v.parameters?.docs?.description}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => <PlayerStoryStage width={420} height={520}>
      <div style={{
      position: "relative",
      width: "100%",
      height: "100%",
      background: "#0b0f15"
    }}>
        <LayoutSwitcher currentLayout="deck" onSelect={() => {}} />
      </div>
    </PlayerStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const trigger = canvasElement.querySelector<HTMLButtonElement>('[data-testid="sr-layout-switcher"] button');
    trigger?.click();
    await new Promise(resolve => setTimeout(resolve, 150));
  }
}`,...y.parameters?.docs?.source},description:{story:`Переключатель без хоста: проверяет список тем в изоляции.`,...y.parameters?.docs?.description}}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => <div style={{
    padding: 20,
    color: "#e8edf5",
    fontFamily: "monospace"
  }}>
      {Object.values(LAYOUT_REGISTRY).map(definition => <div key={definition.id}>
          {definition.id} → {definition.label}
        </div>)}
    </div>
}`,...b.parameters?.docs?.source},description:{story:`Подписи тем совпадают с реестром — история ловит расхождение.`,...b.parameters?.docs?.description}}},x=[`Classic`,`BentoWithSwitcher`,`SwitcherOpen`,`SwitcherPanel`,`RegistrySanity`]})))()}S();export{_ as BentoWithSwitcher,g as Classic,b as RegistrySanity,v as SwitcherOpen,y as SwitcherPanel,x as __namedExportsOrder,h as default};