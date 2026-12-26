import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{c as n,n as r,s as i,t as a}from"./OverlayStoryStage-_ii1js1J.js";import{n as o,t as s}from"./overlayHubStore-BgbpCbBp.js";import{n as c}from"./waitFor-BC0yzHK_.js";import{l,o as u,s as d}from"./wire-BOmgcCHP.js";import{n as f,t as p}from"./MikuAlerts-CZ7OsmVT.js";var m,h,g,_,v,y,b,x;function S(){return(S=e((()=>{r(),u(),i(),s(),f(),m=t(),{expect:h,userEvent:g,within:_}=__STORYBOOK_MODULE_TEST__,v=[[{module:d(),user:l.normal}],[{module:d({title:`Snow Miku 2025`,japaneseName:`雪ミク`}),user:l.moderator}]],y={title:`OBS Components/MikuAlerts`,component:p,parameters:{layout:`fullscreen`,docs:{description:{component:"Алерт рулетки костюмов Мику. Событие `MikuRoll` выдаётся кнопкой, каталог призов приходит из MSW."}}},tags:[`autodocs`,`overlay`]},b={render:()=>(0,m.jsx)(a,{event:`MikuRoll`,variants:v,label:`MikuAlerts`,children:(0,m.jsx)(p,{})}),play:async({canvasElement:e})=>{let t=_(e);await c(()=>n.getState().status===`ready`&&n.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>o.getState().currentMikuMessage)).toBeDefined(),await g.click(t.getByTestId(`story-next`)),h(await c(()=>o.getState().mikuMessages.length)).toBeGreaterThan(0),await g.click(t.getByTestId(`story-clear`)),await c(()=>n.getState().status===`ready`&&n.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>o.getState().currentMikuMessage)).toBeDefined()}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MikuRoll" variants={variants} label="MikuAlerts">
      <MikuAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await waitFor(() => useMikuPrizesStore.getState().status === "ready" && useMikuPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentMikuMessage)).toBeDefined();
    await userEvent.click(canvas.getByTestId("story-next"));
    expect(await waitFor(() => useOverlayHubStore.getState().mikuMessages.length)).toBeGreaterThan(0);
    await userEvent.click(canvas.getByTestId("story-clear"));
    await waitFor(() => useMikuPrizesStore.getState().status === "ready" && useMikuPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentMikuMessage)).toBeDefined();
  }
}`,...b.parameters?.docs?.source}}},x=[`Default`]})))()}S();export{b as Default,x as __namedExportsOrder,y as default};