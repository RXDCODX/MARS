import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,r}from"./lib-xJ-J4Q3J.js";import{l as i,n as a,t as o,u as s}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as c}from"./waitFor-BC0yzHK_.js";import{l,o as u,r as d}from"./wire-BU8stZc6.js";import{n as f,t as p}from"./FumoAlerts-D95E610l.js";var m,h,g,_,v,y,b,x;function S(){return(S=e((()=>{a(),u(),i(),n(),f(),m=t(),{expect:h,userEvent:g,within:_}=__STORYBOOK_MODULE_TEST__,v=[[{fumo:d(),user:l.normal}],[{fumo:d({character:`Reimu`,characterTranslit:`Reimu`}),user:l.broadcaster}]],y={title:`OBS Components/FumoAlerts`,component:p,parameters:{layout:`fullscreen`,docs:{description:{component:"Алерт рулетки фумо. Событие `FumoRoll` выдаётся кнопкой, каталог призов приходит из MSW."}}},tags:[`autodocs`,`overlay`]},b={render:()=>(0,m.jsx)(o,{event:`FumoRoll`,variants:v,label:`FumoAlerts`,children:(0,m.jsx)(p,{})}),play:async({canvasElement:e})=>{let t=_(e);await c(()=>s.getState().status===`ready`&&s.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>r.getState().currentFumoMessage)).toBeDefined(),await g.click(t.getByTestId(`story-next`)),h(await c(()=>r.getState().fumoMessages.length)).toBeGreaterThan(0),await g.click(t.getByTestId(`story-clear`)),await c(()=>s.getState().status===`ready`&&s.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>r.getState().currentFumoMessage)).toBeDefined()}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="FumoRoll" variants={variants} label="FumoAlerts">
      <FumoAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await waitFor(() => useFumoPrizesStore.getState().status === "ready" && useFumoPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentFumoMessage)).toBeDefined();
    await userEvent.click(canvas.getByTestId("story-next"));
    expect(await waitFor(() => useOverlayHubStore.getState().fumoMessages.length)).toBeGreaterThan(0);
    await userEvent.click(canvas.getByTestId("story-clear"));
    await waitFor(() => useFumoPrizesStore.getState().status === "ready" && useFumoPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentFumoMessage)).toBeDefined();
  }
}`,...b.parameters?.docs?.source}}},x=[`Default`]})))()}S();export{b as Default,x as __namedExportsOrder,y as default};