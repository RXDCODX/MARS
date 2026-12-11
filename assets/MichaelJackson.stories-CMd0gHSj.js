import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./MichaelJackson-DulBph1x.js";var s,c,l,u,d,f;function p(){return(p=e((()=>{n(),a(),s=t(),{userEvent:c,within:l}=__STORYBOOK_MODULE_TEST__,u={title:`OBS Components/MichaelJackson`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"Очередь видео Майкла Джексона. Событие `MichaelJackson` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},d={render:()=>(0,s.jsx)(r,{event:`MichaelJackson`,variants:[[],[]],label:`MichaelJackson`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=l(e);await c.click(t.getByTestId(`story-activate`)),await i(e)}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MichaelJackson" variants={[[], []]} label="MichaelJackson">
      <MichaelJackson />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitForVideoReady(canvasElement);
  }
}`,...d.parameters?.docs?.source}}},f=[`Default`]})))()}p();export{d as Default,f as __namedExportsOrder,u as default};