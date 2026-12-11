import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i,r as a}from"./waitFor-BC0yzHK_.js";import{r as o,t as s}from"./faceUtils-rjmbjbcp.js";import{n as c,t as l}from"./MikuMikuBeamComponent-klI7qk-n.js";var u,d,f,p,m,h,g,_,v,y;function b(){return(b=e((()=>{if(n(),o(),c(),u=t(),{userEvent:d,within:f}=__STORYBOOK_MODULE_TEST__,p=s.filter(e=>e.type===`image`),p.length===0)throw Error(`MikuMikuBeam.stories: в assets/faces нет статичных изображений — аватарки показать нечем.`);m=[`#FF6B6B`,`#4ECDC4`,`#FFD93D`,`#6C5CE7`,`#00B894`,`#0984E3`,`#E17055`,`#FD79A8`],h=Array.from({length:20},(e,t)=>({twitchId:String(2e3+t),chatColor:m[t%m.length],profileImageUrl:p[t%p.length].url})),g=[[{users:h}],[{users:h.slice(0,1)}],[{users:h.slice(0,5)}]],_={title:`OBS Components/MikuMikuBeam`,component:l,parameters:{layout:`fullscreen`,docs:{description:{component:"Луч Мику Мику с бегущими строками. Событие `MikuMikuBeam` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},v={render:()=>(0,u.jsx)(r,{event:`MikuMikuBeam`,variants:g,label:`MikuMikuBeam`,children:(0,u.jsx)(l,{})}),play:async({canvasElement:e})=>{let t=f(e);await d.click(t.getByTestId(`story-activate`)),await Promise.all([i(e),a(e,`img`,14e3)])}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MikuMikuBeam" variants={variants} label="MikuMikuBeam">
      <MikuMikuBeamComponent />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await Promise.all([waitForVideoReady(canvasElement),
    // Бегущие строки с аватарками появляются после TICKER_START_TIME (9.28 с).
    // Ждём именно загрузку: наличие <img> при 404 ничего не доказывает.
    waitForImageLoaded(canvasElement, "img", 14_000)]);
  }
}`,...v.parameters?.docs?.source}}},y=[`Default`]})))()}b();export{v as Default,y as __namedExportsOrder,_ as default};