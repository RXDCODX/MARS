import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./PhonkLayoutManager-fgdUnwSf.js";var s,c,l,u,d,f,p;function m(){return(m=e((()=>{n(),a(),s=t(),{expect:c,userEvent:l,within:u}=__STORYBOOK_MODULE_TEST__,d={title:`OBS Components/PhonkLayout`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"Phonk-правка: случайная картинка и трек из локального набора. Событие `PhonkEdit` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},f={render:()=>(0,s.jsx)(r,{event:`PhonkEdit`,variants:[[],[],[]],label:`PhonkEdit`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(await i(()=>e.querySelector(`audio`))).toBeTruthy()}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="PhonkEdit" variants={[[], [], []]} label="PhonkEdit">
      <PhonkLayoutManager />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => canvasElement.querySelector("audio"))).toBeTruthy();
  }
}`,...f.parameters?.docs?.source}}},p=[`Default`]})))()}m();export{f as Default,p as __namedExportsOrder,d as default};