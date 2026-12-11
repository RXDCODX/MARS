import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./HighliteMessage-h_MV9bok.js";var s,c,l,u,d,f,p,m;function h(){return(h=e((()=>{n(),a(),s=t(),{expect:c,userEvent:l,within:u}=__STORYBOOK_MODULE_TEST__,d=[[{id:`highlite-1`,color:`#FF7F50`,message:{id:`highlite-1`,userId:`1001`,userName:`viewer`,displayName:`Viewer`,message:`Это подсвеченное сообщение чата`,chatColor:`#FF7F50`,isModerator:!1,isVip:!1,isBroadcaster:!1}}],[{id:`highlite-2`,color:`#845ef7`,message:{id:`highlite-2`,userId:`1002`,userName:`moderator`,displayName:`Moderator`,message:`Длинное подсвеченное сообщение, которое проверяет перенос текста в бабле и подпись под ником`,chatColor:`#845ef7`,isModerator:!0,isVip:!1,isBroadcaster:!1}}],[{id:`highlite-3`,color:`#51cf66`,message:`Старый строковый формат без ника`}]],f={title:`OBS Components/HighliteMessage`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"Подсвеченное сообщение с локальным лицом из бандла. Событие `Highlite` выдаётся кнопкой — так его присылает MARS.Alerts на `IsHighlighted`."}}},tags:[`autodocs`,`overlay`]},p={render:()=>(0,s.jsx)(r,{event:`Highlite`,variants:d,label:`Highlite`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(await i(()=>e.querySelector(`[data-testid="highlite-message-content"]`))).not.toBeNull()}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="Highlite" variants={variants} label="Highlite">
      <HighliteMessage />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => canvasElement.querySelector('[data-testid="highlite-message-content"]'))).not.toBeNull();
  }
}`,...p.parameters?.docs?.source}}},m=[`Default`]})))()}h();export{p as Default,m as __namedExportsOrder,f as default};