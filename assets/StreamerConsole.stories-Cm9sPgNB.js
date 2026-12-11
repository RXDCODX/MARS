import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./StreamerConsole-DnrscWKE.js";var i,a,o,s,c;function l(){return(l=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/SoundRequest/StreamerConsole`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Компонент для отображения списка треков в системе звуковых запросов.`}}},tags:[`autodocs`],decorators:[e=>(0,i.jsx)(`div`,{style:{width:`600px`,height:`400px`,background:`linear-gradient(135deg, #667eea 0%, #764ba2 100%)`,position:`relative`,overflow:`hidden`,padding:`20px`},children:(0,i.jsx)(e,{})})]},s={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument()}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();
  }
}`,...s.parameters?.docs?.source}}},c=[`Default`]})))()}l();export{s as Default,c as __namedExportsOrder,o as default};