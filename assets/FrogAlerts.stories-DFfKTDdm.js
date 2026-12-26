import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{d as n,f as r,n as i,t as a}from"./OverlayStoryStage-_ii1js1J.js";import{n as o,t as s}from"./overlayHubStore-BgbpCbBp.js";import{n as c}from"./waitFor-BC0yzHK_.js";import{l,n as u,o as d}from"./wire-BOmgcCHP.js";import{n as f,t as p}from"./FrogAlerts-CMGmMX-1.js";var m,h,g,_,v,y,b,x;function S(){return(S=e((()=>{i(),d(),n(),s(),f(),m=t(),{expect:h,userEvent:g,within:_}=__STORYBOOK_MODULE_TEST__,v=[[{frog:u({pid:1}),user:l.normal}],[{frog:u({pid:999,commonName:`Рогатка`}),user:l.moderator}]],y={title:`OBS Components/FrogAlerts`,component:p,parameters:{layout:`fullscreen`,docs:{description:{component:"Алерт рулетки жаб. Событие `FrogRoll` выдаётся кнопкой, каталог призов приходит из MSW."}}},tags:[`autodocs`,`overlay`]},b={render:()=>(0,m.jsx)(a,{event:`FrogRoll`,variants:v,label:`FrogAlerts`,children:(0,m.jsx)(p,{})}),play:async({canvasElement:e})=>{let t=_(e);await c(()=>r.getState().status===`ready`&&r.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>o.getState().currentFrogMessage)).toBeDefined(),h(await c(()=>e.querySelectorAll(`[data-testid="waifu-prize-item"]`).length)).toBeGreaterThan(10),await g.click(t.getByTestId(`story-next`)),h(await c(()=>o.getState().frogMessages.length)).toBeGreaterThan(0),await g.click(t.getByTestId(`story-clear`)),await c(()=>r.getState().status===`ready`&&r.getState().prizes.length>0),await g.click(t.getByTestId(`story-activate`)),h(await c(()=>o.getState().currentFrogMessage)).toBeDefined()}},b.parameters={...b.parameters,docs:{...b.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="FrogRoll" variants={variants} label="FrogAlerts">
      <FrogAlerts />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);

    // Каталог призов должен реально загрузиться через MSW: без него рулетка
    // не крутится, и плашка уходит в фолбэк.
    await waitFor(() => useFrogPrizesStore.getState().status === "ready" && useFrogPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentFrogMessage)).toBeDefined();

    // Библиотека не наполняет ленту сама: на трёх карточках каталога спин
    // сдвигает её на пару сотен пикселей за 20 секунд и выглядит зависшим.
    expect(await waitFor(() => canvasElement.querySelectorAll('[data-testid="waifu-prize-item"]').length)).toBeGreaterThan(10);
    await userEvent.click(canvas.getByTestId("story-next"));
    expect(await waitFor(() => useOverlayHubStore.getState().frogMessages.length)).toBeGreaterThan(0);

    // Очистить → активировать: повторная активация обязана снова поднять и
    // хаб, и загрузку призов.
    await userEvent.click(canvas.getByTestId("story-clear"));
    await waitFor(() => useFrogPrizesStore.getState().status === "ready" && useFrogPrizesStore.getState().prizes.length > 0);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => useOverlayHubStore.getState().currentFrogMessage)).toBeDefined();
  }
}`,...b.parameters?.docs?.source}}},x=[`Default`]})))()}S();export{b as Default,x as __namedExportsOrder,y as default};