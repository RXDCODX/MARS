import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./SoundRequestPlayerMobile-C0oKAxbc.js";var r,i,a,o;function s(){return(s=e((()=>{t(),{expect:r}=__STORYBOOK_MODULE_TEST__,i={title:`Stream Components/SoundRequest/Player/Mobile`,component:n,parameters:{layout:`fullscreen`,viewport:{defaultViewport:`mobile1`},docs:{description:{component:`Мобильная версия Sound Request плеера. Переделана с использованием компонентной архитектуры по аналогии с десктопной версией. Включает отдельные компоненты: CurrentTrack, PlayerControls, VolumeControls, QueueList и QueueItem. Оптимизирована для мобильных устройств с большими кнопками и адаптивной типографикой.`}}},tags:[`autodocs`]},a={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument()},parameters:{docs:{description:{story:`Базовое отображение мобильного плеера со всеми компонентами: текущий трек, управление, очередь и ближайшие 5 заказов.`}}}},a.parameters={...a.parameters,docs:{...a.parameters?.docs,source:{originalSource:`{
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
}`,...a.parameters?.docs?.source},description:{story:`Базовый вид мобильного плеера со всеми компонентами`,...a.parameters?.docs?.description}}},o=[`Default`]})))()}s();export{a as Default,o as __namedExportsOrder,i as default};