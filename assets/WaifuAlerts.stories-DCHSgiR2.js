import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{i as n,n as r,r as i,t as a}from"./OverlayStoryStage-CWqjoTnB.js";import{n as o,t as s}from"./overlayHubStore-BvLXuoFG.js";import{n as c}from"./waitFor-BC0yzHK_.js";import{a as l,l as u,o as d,u as f}from"./wire-1GH4b38D.js";import{n as p,t as m}from"./WaifuAlerts-lI7Nj2t1.js";var h,g,_,v,y,b,x,S,C,w;function T(){return(T=e((()=>{r(),d(),s(),i(),p(),h=t(),{expect:g,userEvent:_,within:v}=__STORYBOOK_MODULE_TEST__,y=[[{waifu:f({shikiId:`1`}),husband:l(),displayName:u.normal.displayName,color:u.normal.chatColor}],[{waifu:f({shikiId:`2`,name:`Кагаминэ Рин`}),husband:l(),displayName:u.moderator.displayName,color:u.moderator.chatColor}]],b={title:`Stream Components/WaifuAlerts`,component:m,parameters:{layout:`fullscreen`,docs:{description:{component:`Алерты вайфу: рулетка призов, свадьба и напоминание. События выдаются кнопкой, каталог призов приходит из MSW.`}}},tags:[`autodocs`,`overlay`]},x={render:()=>(0,h.jsx)(a,{event:`WaifuRoll`,variants:y,label:`WaifuRoll`,children:(0,h.jsx)(m,{})}),play:async({canvasElement:e})=>{let t=v(e);await c(()=>n.getState().status===`ready`&&n.getState().prizes.length>0),await _.click(t.getByTestId(`story-activate`)),g(await c(()=>o.getState().currentMessage)).toBeDefined(),await _.click(t.getByTestId(`story-clear`)),await c(()=>n.getState().status===`ready`&&n.getState().prizes.length>0),await _.click(t.getByTestId(`story-activate`)),g(await c(()=>o.getState().currentMessage)).toBeDefined()}},S={render:()=>(0,h.jsx)(a,{event:`MergeWaifu`,variants:[[{waifu:f({shikiId:`1`}),husband:l(),color:`#845ef7`}]],label:`MergeWaifu`,children:(0,h.jsx)(m,{})}),play:async({canvasElement:e})=>{let t=v(e);await _.click(t.getByTestId(`story-activate`)),g(await c(()=>o.getState().currentMessage?.waifu?.isMerged)).toBe(!0)}},C={render:()=>(0,h.jsx)(m,{}),play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),g(e.querySelectorAll(`[class*="baza"]`).length).toBe(0)}},x.parameters={...x.parameters,docs:{...x.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="WaifuRoll" variants={rollVariants} label="WaifuRoll">
      <WaifuAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await waitFor(() => useWaifuPrizesStore.getState().status === "ready" && useWaifuPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentMessage)).toBeDefined();
    await userEvent.click(canvas.getByTestId("story-clear"));
    await waitFor(() => useWaifuPrizesStore.getState().status === "ready" && useWaifuPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentMessage)).toBeDefined();
  }
}`,...x.parameters?.docs?.source}}},S.parameters={...S.parameters,docs:{...S.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MergeWaifu" variants={[[{
    waifu: waifu({
      shikiId: "1"
    }),
    husband: husband(),
    color: "#845ef7"
  }]]} label="MergeWaifu">
      <WaifuAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentMessage?.waifu?.isMerged)).toBe(true);
  }
}`,...S.parameters?.docs?.source}}},C.parameters={...C.parameters,docs:{...C.parameters?.docs,source:{originalSource:`{
  render: () => <WaifuAlerts />,
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.querySelectorAll('[class*="baza"]').length).toBe(0);
  }
}`,...C.parameters?.docs?.source}}},w=[`Roll`,`Wedding`,`Empty`]})))()}T();export{C as Empty,x as Roll,S as Wedding,w as __namedExportsOrder,b as default};