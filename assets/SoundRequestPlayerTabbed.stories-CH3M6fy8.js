import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./SoundRequestPlayerTabbed-DkOebc2c.js";import{a as i,i as a,r as o,t as s}from"./__fixtures__-A_Lm9c4K.js";import{i as c}from"./playerFixtures-84Eg9yZe.js";var l,u,d,f,p,m,h,g,_;function v(){return(v=e((()=>{s(),n(),l=t(),u={title:`Stream Components/SoundRequest/Player/Variants/Tabbed`,component:r,parameters:{layout:`fullscreen`,docs:{description:{component:`Раскладка «Tabbed Dashboard»: верхние вкладки «Сейчас / Очередь / История / Настройки» и постоянный нижний док с мини-плеером.`}}},tags:[`autodocs`],args:{},render:()=>(a(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},d={},f={render:()=>(a(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{initialTab:`queue`})}))},p={render:()=>(a(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{initialTab:`history`})}))},m={render:()=>(a({playerState:c}),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},h={render:()=>(o(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},g={render:()=>(a(),(0,l.jsx)(i,{width:1280,height:800,children:(0,l.jsx)(r,{})}))},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{}`,...d.parameters?.docs?.source},description:{story:`Пульт играет, открыта вкладка «Сейчас».`,...d.parameters?.docs?.description}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestPlayerTabbed initialTab="queue" />
      </PlayerStoryStage>;
  }
}`,...f.parameters?.docs?.source},description:{story:`Вкладка «Очередь»: таблица заказов с действиями.`,...f.parameters?.docs?.description}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestPlayerTabbed initialTab="history" />
      </PlayerStoryStage>;
  }
}`,...p.parameters?.docs?.source},description:{story:`Вкладка «История»: сетка карточек с обложками.`,...p.parameters?.docs?.description}}},m.parameters={...m.parameters,docs:{...m.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore({
      playerState: pausedPlayerStateFixture
    });
    return <PlayerStoryStage>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>;
  }
}`,...m.parameters?.docs?.source},description:{story:`Тот же трек на паузе.`,...m.parameters?.docs?.description}}},h.parameters={...h.parameters,docs:{...h.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedEmptyPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>;
  }
}`,...h.parameters?.docs?.source},description:{story:`Остановленный пульт с пустой очередью.`,...h.parameters?.docs?.description}}},g.parameters={...g.parameters,docs:{...g.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerTabbed />
      </PlayerStoryStage>;
  }
}`,...g.parameters?.docs?.source},description:{story:`Узкий кадр 1280×800: на нём скрывается колонка заказчика.`,...g.parameters?.docs?.description}}},_=[`Playing`,`QueueScreen`,`HistoryScreen`,`Paused`,`EmptyQueue`,`NarrowFrame`]})))()}v();export{h as EmptyQueue,p as HistoryScreen,g as NarrowFrame,m as Paused,d as Playing,f as QueueScreen,_ as __namedExportsOrder,u as default};