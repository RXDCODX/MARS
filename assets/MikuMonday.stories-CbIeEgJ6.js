import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,o as r,r as i,t as a}from"./store-sjoS6I2H.js";import{n as o,t as s}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as c}from"./waitFor-BC0yzHK_.js";import{c as l,o as u}from"./wire-BU8stZc6.js";var d,f,p,m,h,g,_,v,y,b;function x(){return(x=e((()=>{o(),u(),i(),a(),d=t(),{expect:f,userEvent:p,within:m}=__STORYBOOK_MODULE_TEST__,h=()=>r.getState().start(),g=()=>r.getState().reset(),_={title:`OBS Components/MikuMonday`,component:n,parameters:{layout:`fullscreen`,docs:{description:{component:"Miku Monday: рулетка треков. Событие `MikuMonday` выдаётся кнопкой через шину, фон `miku.webm` лежит в бандле."}}},tags:[`autodocs`,`overlay`]},v={render:()=>(0,d.jsx)(s,{event:`MikuMonday`,variants:[[l()],[l({id:`alert-2`})]],label:`MikuMonday`,setup:h,teardown:g,children:(0,d.jsx)(n,{})}),play:async({canvasElement:e})=>{let t=m(e);await p.click(t.getByTestId(`story-activate`)),f(await c(()=>r.getState().currentAlert)).toBeDefined(),await p.click(t.getByTestId(`story-clear`)),await c(()=>r.getState().currentAlert===void 0),await p.click(t.getByTestId(`story-activate`)),f(await c(()=>r.getState().currentAlert)).toBeDefined()}},y={render:()=>(0,d.jsx)(n,{}),play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),f(r.getState().alerts.length).toBe(0),f(e).toBeInTheDocument()}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="MikuMonday" variants={[[mikuMonday()], [mikuMonday({
    id: "alert-2"
  })]]} label="MikuMonday" setup={startHub} teardown={stopHub}>
      <MikuMondayController />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useMikuMondayStore.getState().currentAlert)).toBeDefined();

    // Очистить → активировать: стор сбрасывается, подписка на шину должна
    // восстановиться, иначе второй алерт не доходит.
    await userEvent.click(canvas.getByTestId("story-clear"));
    await waitFor(() => useMikuMondayStore.getState().currentAlert === undefined);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useMikuMondayStore.getState().currentAlert)).toBeDefined();
  }
}`,...v.parameters?.docs?.source}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => <MikuMondayController />,
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(useMikuMondayStore.getState().alerts.length).toBe(0);
    expect(canvasElement).toBeInTheDocument();
  }
}`,...y.parameters?.docs?.source}}},b=[`Default`,`Empty`]})))()}x();export{v as Default,y as Empty,b as __namedExportsOrder,_ as default};