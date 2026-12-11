import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-Ba7ZaZ1I.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{n as a,t as o}from"./Credits-D80e2n9R.js";var s,c,l,u,d,f,p;function m(){return(m=e((()=>{n(),a(),s=t(),{expect:c,userEvent:l,within:u}=__STORYBOOK_MODULE_TEST__,d={title:`OBS Components/Credits`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:"Титры с музыкой и случайным фоном. Событие `Credits` выдаётся кнопкой."}}},tags:[`autodocs`,`overlay`]},f={render:()=>(0,s.jsx)(r,{event:`Credits`,variants:[[],[]],label:`Credits`,children:(0,s.jsx)(o,{})}),play:async({canvasElement:e})=>{let t=u(e);await l.click(t.getByTestId(`story-activate`)),c(await i(()=>e.querySelector(`audio`))).toBeTruthy(),await i(()=>e.querySelector(`[data-testid="text-streamer-name"]`)),c(e.querySelector(`[data-testid="text-streamer-name"]`)?.textContent??``).toContain(`RXDCODX`),c(e.querySelector(`[data-testid="credits-moderators"]`)?.textContent??``).toContain(`MikuFan`),c(e.querySelector(`[data-testid="credits-followers"]`)?.textContent??``).toContain(`NightOwl`)}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  render: () => <OverlayStoryStage event="Credits" variants={[[], []]} label="Credits">
      <Credits />
    </OverlayStoryStage>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    expect(await waitFor(() => canvasElement.querySelector("audio"))).toBeTruthy();

    // Титры не пустые: MSW отдаёт стримера и двадцать зрителей.
    await waitFor(() => canvasElement.querySelector('[data-testid="text-streamer-name"]'));
    expect(canvasElement.querySelector('[data-testid="text-streamer-name"]')?.textContent ?? "").toContain("RXDCODX");
    expect(canvasElement.querySelector('[data-testid="credits-moderators"]')?.textContent ?? "").toContain("MikuFan");
    expect(canvasElement.querySelector('[data-testid="credits-followers"]')?.textContent ?? "").toContain("NightOwl");
  }
}`,...f.parameters?.docs?.source}}},p=[`Default`]})))()}m();export{f as Default,p as __namedExportsOrder,d as default};