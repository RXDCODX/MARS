import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./TikTokLayoutManager-Dri2-fE8.js";var s,c,l,u,d,f,p,m;function h(){return(h=e((()=>{n(),a(),s=t(),{expect:c,userEvent:l,within:u}=__STORYBOOK_MODULE_TEST__,d=[[{guid:`tiktok-1`,text:`Первый большой эдит`}],[{guid:`tiktok-2`,text:`Второй эдит с длинным текстом для проверки переноса`}]],f={title:`OBS Components/TikTokBigEdit`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"TikTok-эдит: шаблон с треком из локального набора. Событие `TikTokEdit` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},p={render:()=>(0,s.jsx)(r,{event:`TikTokEdit`,variants:d,label:`TikTokEdit`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(await i(()=>e.querySelector(`audio`))).toBeTruthy()}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="TikTokEdit" variants={variants} label="TikTokEdit">
      <TikTokLayoutManager />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => canvasElement.querySelector("audio"))).toBeTruthy();
  }
}`,...p.parameters?.docs?.source}}},m=[`Default`]})))()}h();export{p as Default,m as __namedExportsOrder,f as default};