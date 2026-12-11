import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i,n as a}from"./waitFor-BC0yzHK_.js";import{l as o,o as s}from"./wire-BU8stZc6.js";import{n as c,t as l}from"./FumoFridayController-aqlxY5Ty.js";var u,d,f,p,m,h,g;function _(){return(_=e((()=>{n(),s(),c(),u=t(),{userEvent:d,within:f}=__STORYBOOK_MODULE_TEST__,p=[[{user:o.normal}],[{user:{...o.moderator,displayName:``}}]],m={title:`OBS Components/FumoFriday`,component:l,parameters:{layout:`fullscreen`,docs:{description:{component:"Пятничный фумо-алерт с видео. Событие `FumoFriday` выдаётся кнопкой, а не берётся из текста на странице."}}},tags:[`autodocs`,`overlay`]},h={render:()=>(0,u.jsx)(r,{event:`FumoFriday`,variants:p,label:`FumoFriday`,children:(0,u.jsx)(l,{})}),play:async({canvasElement:e})=>{let t=f(e);await d.click(t.getByTestId(`story-activate`)),await a(()=>e.querySelector(`[data-testid="fumo-cirno"], [data-testid="fumo-reimu"]`)),await i(e)}},h.parameters={...h.parameters,docs:{...h.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="FumoFriday" variants={variants} label="FumoFriday">
      <FumoFridayController />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitFor(() => canvasElement.querySelector('[data-testid="fumo-cirno"], [data-testid="fumo-reimu"]'));
    await waitForVideoReady(canvasElement);
  }
}`,...h.parameters?.docs?.source}}},g=[`Default`]})))()}_();export{h as Default,g as __namedExportsOrder,m as default};