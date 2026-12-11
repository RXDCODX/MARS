import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./data-contracts-DkIqpk8c.js";import{t as r}from"./api-CSSySrKf.js";import{t as i}from"./jsx-runtime-CA2T8_y1.js";import{i as a,o}from"./iframe-0WtkQoQN.js";import{n as s,t as c}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i as l,r as u}from"./waitFor-BC0yzHK_.js";import{o as d,t as f}from"./wire-BU8stZc6.js";import{n as p,t as m}from"./PyroAlerts-BNNOYlov.js";var h,g,_,v,y,b,x,S,C,w;function T(){return(T=e((()=>{a(),s(),d(),r(),p(),h=i(),{expect:g,userEvent:_,within:v}=__STORYBOOK_MODULE_TEST__,y=[[f({type:t.Image,filePath:o.image1,text:`Алерт с картинкой`})],[f({type:t.Video,filePath:o.video2,duration:30,text:`Алерт с видео`})],[f({type:t.Image,filePath:o.image2,text:`Высокий приоритет`,priority:n.High})]],b={title:`Stream Components/PyroAlerts`,component:m,parameters:{layout:`fullscreen`,docs:{description:{component:"Очередь алертов с изображением, видео и звуком. Событие `Alert` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},x={render:()=>(0,h.jsx)(c,{event:`Alert`,variants:y,label:`PyroAlerts`,children:(0,h.jsx)(m,{})}),play:async({canvasElement:e})=>{let t=v(e);g(t.getByTestId(`story-activate`)).toBeInTheDocument(),await _.click(t.getByTestId(`story-activate`)),await u(e),await _.click(t.getByTestId(`story-next`)),await l(e)}},S={render:()=>(0,h.jsx)(c,{event:`Alerts`,variants:[[{media:[f({type:t.Image,filePath:o.image1}).media,f({type:t.Image,filePath:o.image2}).media]}]],label:`PyroAlerts (пакет)`,children:(0,h.jsx)(m,{})}),play:async({canvasElement:e})=>{let t=v(e);await _.click(t.getByTestId(`story-activate`)),await u(e)}},C={render:()=>(0,h.jsx)(m,{}),play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),g(e.querySelectorAll(`[class*="media"]`).length).toBe(0)}},x.parameters={...x.parameters,docs:{...x.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="Alert" variants={variants} label="PyroAlerts">
      <PyroAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    expect(canvas.getByTestId("story-activate")).toBeInTheDocument();
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitForImageLoaded(canvasElement);
    await userEvent.click(canvas.getByTestId("story-next"));
    await waitForVideoReady(canvasElement);
  }
}`,...x.parameters?.docs?.source}}},S.parameters={...S.parameters,docs:{...S.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="Alerts" variants={[[{
    media: [alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image1
    }).media, alertMedia({
      type: MediaType.Image,
      filePath: storyMedia.image2
    }).media]
  }]]} label="PyroAlerts (пакет)">
      <PyroAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitForImageLoaded(canvasElement);
  }
}`,...S.parameters?.docs?.source}}},C.parameters={...C.parameters,docs:{...C.parameters?.docs,source:{originalSource:`{
  render: () => <PyroAlerts />,
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement.querySelectorAll('[class*="media"]').length).toBe(0);
  }
}`,...C.parameters?.docs?.source}}},w=[`Default`,`Batch`,`Empty`]})))()}T();export{S as Batch,x as Default,C as Empty,w as __namedExportsOrder,b as default};