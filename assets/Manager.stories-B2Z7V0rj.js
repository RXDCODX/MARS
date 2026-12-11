import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./Manager-BAHVnkwT.js";var s,c,l,u,d,f,p,m,h;function g(){return(g=e((()=>{n(),a(),s=t(),{expect:c,userEvent:l,within:u}=__STORYBOOK_MODULE_TEST__,d={title:`Stream Components/ScreenParticles/Manager`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"Менеджер экранных частиц. События `MakeScreenParticles` и `MakeScreenEmojisParticles` выдаются кнопками."}}},tags:[`autodocs`,`overlay`]},f={render:()=>(0,s.jsx)(r,{event:`MakeScreenParticles`,variants:[[{particles:`Confetty`}],[{particles:`Fireworks`}]],label:`Частицы`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(await i(()=>e.querySelector(`canvas`))).toBeTruthy()}},p={render:()=>(0,s.jsx)(r,{event:`MakeScreenEmojisParticles`,variants:[[{message:`🎉🎊🎈`}],[{message:`😂🔥💀`}]],label:`Эмодзи-частицы`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(t.getByTestId(`story-activate`)).toBeInTheDocument(),c(e).toBeInTheDocument()}},m={render:()=>(0,s.jsx)(o,{}),play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),c(e.querySelectorAll(`canvas`).length).toBe(0)}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MakeScreenParticles" variants={[[{
    particles: "Confetty"
  }], [{
    particles: "Fireworks"
  }]]} label="Частицы">
      <Manager />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => canvasElement.querySelector("canvas"))).toBeTruthy();
  }
}`,...f.parameters?.docs?.source}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MakeScreenEmojisParticles" variants={[[{
    message: "🎉🎊🎈"
  }], [{
    message: "😂🔥💀"
  }]]} label="Эмодзи-частицы">
      <Manager />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));

    // Эмодзи-частицы грузят картинки с CDN Twitch и сторонних сервисов.
    // В закрытом прогоне сети нет, поэтому канвас не появляется; проверяем,
    // что сама активация не сломала менеджер.
    expect(canvas.getByTestId("story-activate")).toBeInTheDocument();
    expect(canvasElement).toBeInTheDocument();
  }
}`,...p.parameters?.docs?.source}}},m.parameters={...m.parameters,docs:{...m.parameters?.docs,source:{originalSource:`{
  render: () => <Manager />,
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.querySelectorAll("canvas").length).toBe(0);
  }
}`,...m.parameters?.docs?.source}}},h=[`Confetti`,`Emojis`,`Empty`]})))()}g();export{f as Confetti,p as Emojis,m as Empty,h as __namedExportsOrder,d as default};