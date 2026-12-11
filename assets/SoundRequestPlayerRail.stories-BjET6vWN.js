import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./SoundRequestPlayerRail-DJ3LdvYQ.js";import{a as i,i as a,r as o,t as s}from"./__fixtures__-A_Lm9c4K.js";import{i as c}from"./playerFixtures-84Eg9yZe.js";var l,u,d,f,p,m,h;function g(){return(g=e((()=>{s(),n(),l=t(),u={title:`Stream Components/SoundRequest/Player/Variants/Rail`,component:r,parameters:{layout:`fullscreen`,docs:{description:{component:`Раскладка «Music-Service Rail»: навигация в левом рейле, крупная карточка текущего трека, справа — что играет дальше. Стор засевается фикстурами, поэтому история работает без бэкенда.`}}},tags:[`autodocs`],render:()=>(a(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},d={},f={render:()=>(a({playerState:c}),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},p={render:()=>(o(),(0,l.jsx)(i,{children:(0,l.jsx)(r,{})}))},m={render:()=>(a(),(0,l.jsx)(i,{width:1280,height:800,children:(0,l.jsx)(r,{})}))},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{}`,...d.parameters?.docs?.source},description:{story:`Пульт играет, в очереди восемь заказов.`,...d.parameters?.docs?.description}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore({
      playerState: pausedPlayerStateFixture
    });
    return <PlayerStoryStage>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>;
  }
}`,...f.parameters?.docs?.source},description:{story:`Тот же трек на паузе: кнопка Play и статус меняются местами.`,...f.parameters?.docs?.description}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedEmptyPlayerStore();
    return <PlayerStoryStage>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>;
  }
}`,...p.parameters?.docs?.source},description:{story:`Пустая очередь: проверяет пустые состояния карточки и списка.`,...p.parameters?.docs?.description}}},m.parameters={...m.parameters,docs:{...m.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage width={1280} height={800}>
        <SoundRequestPlayerRail />
      </PlayerStoryStage>;
  }
}`,...m.parameters?.docs?.source},description:{story:`Узкий кадр 1280×800: проверяет переполнение названия и таблицы.`,...m.parameters?.docs?.description}}},h=[`Playing`,`Paused`,`EmptyQueue`,`NarrowFrame`]})))()}g();export{p as EmptyQueue,m as NarrowFrame,f as Paused,d as Playing,h as __namedExportsOrder,u as default};