import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{l as a,o}from"./wire-BU8stZc6.js";import{n as s,t as c}from"./AllRefundManager-dShPoYT9.js";var l,u,d,f,p,m,h,g;function _(){return(_=e((()=>{n(),o(),s(),l=t(),{expect:u,userEvent:d,within:f}=__STORYBOOK_MODULE_TEST__,p=[[{user:a.normal}],[{user:a.moderator}]],m={title:`OBS Components/AllRefund`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:"Таймер полного возврата на 72 секунды и военная сирена. Событие `AllRefund` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},h={render:()=>(0,l.jsx)(r,{event:`AllRefund`,variants:p,label:`AllRefund`,children:(0,l.jsx)(c,{})}),play:async({canvasElement:e})=>{let t=f(e);await d.click(t.getByTestId(`story-activate`)),await i(()=>e.textContent?.includes(a.normal.displayName)),u(e.textContent).toContain(a.normal.displayName)}},h.parameters={...h.parameters,docs:{...h.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="AllRefund" variants={variants} label="AllRefund">
      <AllRefund />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitFor(() => canvasElement.textContent?.includes(storyUsers.normal.displayName));
    expect(canvasElement.textContent).toContain(storyUsers.normal.displayName);
  }
}`,...h.parameters?.docs?.source}}},g=[`Default`]})))()}_();export{h as Default,g as __namedExportsOrder,m as default};