import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./data-contracts-DkIqpk8c.js";import{t as r}from"./api-CSSySrKf.js";import{t as i}from"./jsx-runtime-CA2T8_y1.js";import{i as a,o}from"./iframe-0WtkQoQN.js";import{n as s,t as c}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i as l,r as u}from"./waitFor-BC0yzHK_.js";import{o as d,t as f}from"./wire-BU8stZc6.js";import{n as p,t as m}from"./RandomMem-Db9kZ6BH.js";var h,g,_,v,y,b,x,S;function C(){return(C=e((()=>{a(),s(),d(),r(),p(),h=i(),{expect:g,userEvent:_,within:v}=__STORYBOOK_MODULE_TEST__,y=[[f({type:t.Image,filePath:o.image1})],[f({type:t.Video,filePath:o.video1,duration:60})],[f({type:t.Image,filePath:o.image2,text:`Длинный текст в рандомном меме`})],[f({type:t.Image,filePath:o.image1,priority:n.High})]],b={title:`Stream Components/RandomMem`,component:m,parameters:{layout:`fullscreen`,docs:{description:{component:"Случайный мем. Событие хаба `RandomMem` выдаётся кнопкой — так же, как его присылает сервер после награды."}}},tags:[`autodocs`,`overlay`]},x={render:()=>(0,h.jsx)(c,{event:`RandomMem`,variants:y,label:`RandomMem`,children:(0,h.jsx)(m,{})}),play:async({canvasElement:e})=>{let t=v(e),n=t.getByTestId(`story-activate`);g(n).toBeInTheDocument(),await _.click(n),await u(e),await _.click(t.getByTestId(`story-next`)),await l(e)}},x.parameters={...x.parameters,docs:{...x.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="RandomMem" variants={variants} label="RandomMem">
      <RandomMem />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    const activate = canvas.getByTestId("story-activate");
    expect(activate).toBeInTheDocument();
    await userEvent.click(activate);
    await waitForImageLoaded(canvasElement);
    await userEvent.click(canvas.getByTestId("story-next"));
    await waitForVideoReady(canvasElement);
  }
}`,...x.parameters?.docs?.source}}},S=[`Default`]})))()}C();export{x as Default,S as __namedExportsOrder,b as default};