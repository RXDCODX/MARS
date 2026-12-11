import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./SoundRequestPlayerClassic-pCT1mq8P.js";var r,i,a,o;function s(){return(s=e((()=>{t(),{expect:r}=__STORYBOOK_MODULE_TEST__,i={title:`Stream Components/SoundRequest/Player/Classic`,component:n,parameters:{layout:`fullscreen`,docs:{description:{component:`Десктопная версия плеера для управления SoundRequest. Включает управление воспроизведением, громкостью и отображение очереди треков.`}}},tags:[`autodocs`]},a={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument()}},a.parameters={...a.parameters,docs:{...a.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();
  }
}`,...a.parameters?.docs?.source}}},o=[`Default`]})))()}s();export{a as Default,o as __namedExportsOrder,i as default};