import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./SoundRequestPlayer-XSTeEQiw.js";var r,i,a,o,s,c,l;function u(){return(u=e((()=>{t(),{expect:r}=__STORYBOOK_MODULE_TEST__,i={title:`Stream Components/SoundRequest/Player`,component:n,parameters:{layout:`fullscreen`,docs:{description:{component:`Адаптивный плеер для управления SoundRequest. Автоматически определяет разрешение экрана и рендерит соответствующий интерфейс (мобильный или десктопный).`}}},tags:[`autodocs`]},a={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),r(e).toBeInTheDocument()}},o={args:{},parameters:{viewport:{defaultViewport:`mobile1`}}},s={args:{},parameters:{viewport:{defaultViewport:`tablet`}}},c={args:{},parameters:{viewport:{defaultViewport:`desktop`}}},a.parameters={...a.parameters,docs:{...a.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();
  }
}`,...a.parameters?.docs?.source}}},o.parameters={...o.parameters,docs:{...o.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    viewport: {
      defaultViewport: "mobile1"
    }
  }
}`,...o.parameters?.docs?.source}}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    viewport: {
      defaultViewport: "tablet"
    }
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    viewport: {
      defaultViewport: "desktop"
    }
  }
}`,...c.parameters?.docs?.source}}},l=[`Default`,`Mobile`,`Tablet`,`Desktop`]})))()}u();export{a as Default,c as Desktop,o as Mobile,s as Tablet,l as __namedExportsOrder,i as default};