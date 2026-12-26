import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./SoundRequestPlayerMobile-CPXb0yNz.js";import{a as i,i as a,o,t as s}from"./__fixtures__-CQ3pFzqH.js";var c,l,u,d,f,p;function m(){return(m=e((()=>{s(),n(),c=t(),{expect:l}=__STORYBOOK_MODULE_TEST__,u={title:`Stream Components/SoundRequest/Player/Mobile`,component:r,parameters:{layout:`fullscreen`,viewport:{defaultViewport:`mobile1`},docs:{description:{component:`Мобильная версия Sound Request плеера. Переделана с использованием компонентной архитектуры по аналогии с десктопной версией. Включает отдельные компоненты: CurrentTrack, PlayerControls, VolumeControls, QueueList и QueueItem. Оптимизирована для мобильных устройств с большими кнопками и адаптивной типографикой.`}}},tags:[`autodocs`]},d={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),l(e).toBeInTheDocument()},parameters:{docs:{description:{story:`Базовое отображение мобильного плеера со всеми компонентами: текущий трек, управление, очередь и ближайшие 5 заказов.`}}}},f={render:()=>(a(),(0,c.jsx)(o,{width:i.width,height:i.height,children:(0,c.jsx)(r,{})}))},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();
  },
  parameters: {
    docs: {
      description: {
        story: "Базовое отображение мобильного плеера со всеми компонентами: текущий трек, управление, очередь и ближайшие 5 заказов."
      }
    }
  }
}`,...d.parameters?.docs?.source},description:{story:`Базовый вид мобильного плеера со всеми компонентами`,...d.parameters?.docs?.description}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => {
    seedPlayerStore();
    return <PlayerStoryStage width={MOBILE_STORY_STAGE.width} height={MOBILE_STORY_STAGE.height}>
        <SoundRequestPlayerMobile />
      </PlayerStoryStage>;
  }
}`,...f.parameters?.docs?.source},description:{story:`Пульт играет: засеянные текущий трек, очередь и история.`,...f.parameters?.docs?.description}}},p=[`Default`,`Playing`]})))()}m();export{d as Default,f as Playing,p as __namedExportsOrder,u as default};