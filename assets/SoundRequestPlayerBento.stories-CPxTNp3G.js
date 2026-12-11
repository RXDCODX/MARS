import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{a as n,i as r,r as i,t as a}from"./__fixtures__-A_Lm9c4K.js";import{i as o}from"./playerFixtures-84Eg9yZe.js";import{n as s,t as c}from"./SoundRequestPlayerBento-qsHG_iXK.js";var l,u,d,f,p,m,h;function g(){return(g=e((()=>{a(),s(),l=t(),u={title:`Stream Components/SoundRequest/Player/Variants/Bento`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:`Раскладка «Bento Grid»: шесть плиток разной ширины на одном экране — обложка, «сейчас играет», управление, очередь, история и «далее». Прокручивается только содержимое плиток.`}}},tags:[`autodocs`],render:()=>(r(),(0,l.jsx)(n,{children:(0,l.jsx)(c,{})}))},d={},f={render:()=>(r({playerState:o}),(0,l.jsx)(n,{children:(0,l.jsx)(c,{})}))},p={render:()=>(i(),(0,l.jsx)(n,{children:(0,l.jsx)(c,{})}))},m={render:()=>(r(),(0,l.jsx)(n,{width:1280,height:800,children:(0,l.jsx)(c,{})}))},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{}`,...d.parameters?.docs?.source},description:{story:`Пульт играет: все плитки заполнены.`,...d.parameters?.docs?.description}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore({
      playerState: pausedPlayerStateFixture
    });
    return <PlayerStoryStage>
        <SoundRequestPlayerBento />
      </PlayerStoryStage>;
  }
}`,...f.parameters?.docs?.source},description:{story:`Пауза.`,...f.parameters?.docs?.description}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedEmptyPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestPlayerBento />
      </PlayerStoryStage>;
  }
}`,...p.parameters?.docs?.source},description:{story:`Пустая очередь: плитки в пустом состоянии.`,...p.parameters?.docs?.description}}},m.parameters={...m.parameters,docs:{...m.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerBento />
      </PlayerStoryStage>;
  }
}`,...m.parameters?.docs?.source},description:{story:`Узкий кадр 1280×800.`,...m.parameters?.docs?.description}}},h=[`Playing`,`Paused`,`EmptyQueue`,`NarrowFrame`]})))()}g();export{p as EmptyQueue,m as NarrowFrame,f as Paused,d as Playing,h as __namedExportsOrder,u as default};