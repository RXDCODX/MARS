import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{i,l as a,o}from"./wire-BU8stZc6.js";import{n as s,t as c}from"./GaoAlertController-ByfL7asu.js";var l,u,d,f,p,m,h,g;function _(){return(_=e((()=>{n(),o(),s(),l=t(),{expect:u,userEvent:d,within:f}=__STORYBOOK_MODULE_TEST__,p=[[i({isJustText:!0,justText:`ГАО!`})],[i({id:`gao-2`,isJustText:!1,twitchUser:{viewCount:0,createdAt:`2026-01-01T00:00:00.000Z`,displayName:a.normal.displayName,profileImageUrl:a.normal.profileImageUrl}})]],m={title:`OBS Components/GaoAlert`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:"Гао-алерт: текст или картинка с голосом. Событие `GaoAlert` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},h={render:()=>(0,l.jsx)(r,{event:`GaoAlert`,variants:p,label:`GaoAlert`,children:(0,l.jsx)(c,{})}),play:async({canvasElement:e})=>{let t=f(e);await d.click(t.getByTestId(`story-activate`)),u(t.getByTestId(`obs-gao-alert`)).toBeInTheDocument()}},h.parameters={...h.parameters,docs:{...h.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="GaoAlert" variants={variants} label="GaoAlert">
      <GaoAlertController />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));

    // Аудио в headless-браузере не играет: компонент сразу завершает алерт по
    // ошибке автовоспроизведения. Проверяем, что сценарий активации смонтировал
    // оверлей и не упал, а не что плашка висит все 5 секунд.
    expect(canvas.getByTestId("obs-gao-alert")).toBeInTheDocument();
  }
}`,...h.parameters?.docs?.source}}},g=[`Default`]})))()}_();export{h as Default,g as __namedExportsOrder,m as default};