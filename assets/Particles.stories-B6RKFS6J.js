import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{a as r,i,n as a,o,r as s,t as c}from"./Firework-D46ZwRy8.js";var l,u,d,f,p,m,h,g,_,v,y,b;function x(){return(x=e((()=>{l=t(),o(),i(),a(),u=n(),{expect:d,userEvent:f,within:p}=__STORYBOOK_MODULE_TEST__,m=({children:e,onActivate:t})=>(0,u.jsxs)(`div`,{style:{width:`100vw`,height:`100vh`,background:`linear-gradient(135deg, #667eea 0%, #764ba2 100%)`,position:`relative`,overflow:`hidden`},children:[(0,u.jsx)(`button`,{id:`activate-button`,onClick:t,style:{position:`absolute`,top:`20px`,left:`20px`,zIndex:1e3,padding:`10px 20px`,backgroundColor:`#4CAF50`,color:`white`,border:`none`,borderRadius:`5px`,cursor:`pointer`,fontSize:`16px`},children:`Активировать эффект`}),e]}),h={title:`Stream Components/ScreenParticles/Effects`,parameters:{layout:`fullscreen`,docs:{description:{component:`Компоненты для создания различных визуальных эффектов частиц.`}}},tags:[`autodocs`]},g={render:()=>{let[e,t]=(0,l.useState)(!1);return(0,u.jsx)(m,{onActivate:()=>t(!0),children:e&&(0,u.jsx)(r,{callback:()=>t(!1)})})},play:async({canvasElement:e})=>{let t=p(e);await new Promise(e=>setTimeout(e,100));let n=t.getByRole(`button`,{name:/активировать эффект/i});d(n).toBeInTheDocument();let r=e.querySelectorAll(`canvas`);d(r.length).toBe(0),await f.click(n),await new Promise(e=>setTimeout(e,500));let i=e.querySelectorAll(`canvas`);d(i.length).toBeGreaterThan(0),await new Promise(e=>setTimeout(e,10500));let a=e.querySelectorAll(`canvas`);d(a.length).toBe(0)},parameters:{docs:{description:{story:`Эффект конфетти с радужными цветами. Активируется кнопкой и автоматически завершается через 10 секунд.`}}}},_={render:()=>{let[e,t]=(0,l.useState)(!1);return(0,u.jsx)(m,{onActivate:()=>t(!0),children:e&&(0,u.jsx)(c,{callback:()=>t(!1)})})},play:async({canvasElement:e})=>{let t=p(e);await new Promise(e=>setTimeout(e,100));let n=t.getByRole(`button`,{name:/активировать эффект/i});d(n).toBeInTheDocument();let r=e.querySelectorAll(`canvas`);d(r.length).toBe(0),await f.click(n),await new Promise(e=>setTimeout(e,500));let i=e.querySelectorAll(`canvas`);d(i.length).toBeGreaterThan(0),await new Promise(e=>setTimeout(e,10500));let a=e.querySelectorAll(`canvas`);d(a.length).toBe(0)},parameters:{docs:{description:{story:`Эффект фейерверка. Активируется кнопкой и автоматически завершается через 10 секунд.`}}}},v=`Okayeg LuL YooHoo Kappa Okayeg LuL YooHoo Kappa`,y={render:()=>{let[e,t]=(0,l.useState)(!1);return(0,u.jsx)(m,{onActivate:()=>t(!0),children:e&&(0,u.jsx)(s,{input:v,callback:()=>t(!1)})})},play:async({canvasElement:e})=>{let t=p(e);await new Promise(e=>setTimeout(e,100));let n=t.getByRole(`button`,{name:/активировать эффект/i});d(n).toBeInTheDocument();let r=e.querySelectorAll(`canvas`);d(r.length).toBe(0),await f.click(n),await new Promise(e=>setTimeout(e,2e3));let i=e.querySelectorAll(`canvas`);d(i.length).toBeGreaterThan(0),await new Promise(e=>setTimeout(e,12e3));let a=e.querySelectorAll(`canvas`);d(a.length).toBe(0)},parameters:{docs:{description:{story:"Эффект частиц эмодзи 7TV, FFZ, BTTV и Twitch. Каталог отдаётся MSW-моком `/api/Twitch/emotes`: `Okayeg` (7TV), `LuL` (BTTV), `YooHoo` (FFZ), `Kappa` (Twitch). Активируется кнопкой и автоматически завершается через 10 секунд."}}}},g.parameters={...g.parameters,docs:{...g.parameters?.docs,source:{originalSource:`{
  render: () => {
    const [isActive, setIsActive] = useState(false);
    return <TestWrapper onActivate={() => setIsActive(true)}>
        {isActive && <Confettyv2 callback={() => setIsActive(false)} />}
      </TestWrapper>;
  },
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что кнопка существует
    const activateButton = canvas.getByRole("button", {
      name: /активировать эффект/i
    });
    expect(activateButton).toBeInTheDocument();

    // Проверяем, что эффект не активен изначально
    const confettiCanvas = canvasElement.querySelectorAll("canvas");
    expect(confettiCanvas.length).toBe(0);

    // Нажимаем кнопку активации
    await userEvent.click(activateButton);

    // Ждем появления эффекта
    await new Promise(resolve => setTimeout(resolve, 500));

    // Проверяем, что эффект активировался
    const activeConfettiCanvas = canvasElement.querySelectorAll("canvas");
    expect(activeConfettiCanvas.length).toBeGreaterThan(0);

    // Ждем завершения эффекта
    await new Promise(resolve => setTimeout(resolve, 10_500));

    // Проверяем, что эффект завершился
    const finalCanvas = canvasElement.querySelectorAll("canvas");
    expect(finalCanvas.length).toBe(0);
  },
  parameters: {
    docs: {
      description: {
        story: "Эффект конфетти с радужными цветами. Активируется кнопкой и автоматически завершается через 10 секунд."
      }
    }
  }
}`,...g.parameters?.docs?.source}}},_.parameters={..._.parameters,docs:{..._.parameters?.docs,source:{originalSource:`{
  render: () => {
    const [isActive, setIsActive] = useState(false);
    return <TestWrapper onActivate={() => setIsActive(true)}>
        {isActive && <Firework callback={() => setIsActive(false)} />}
      </TestWrapper>;
  },
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что кнопка существует
    const activateButton = canvas.getByRole("button", {
      name: /активировать эффект/i
    });
    expect(activateButton).toBeInTheDocument();

    // Проверяем, что эффект не активен изначально
    const fireworkCanvas = canvasElement.querySelectorAll("canvas");
    expect(fireworkCanvas.length).toBe(0);

    // Нажимаем кнопку активации
    await userEvent.click(activateButton);

    // Ждем появления эффекта
    await new Promise(resolve => setTimeout(resolve, 500));

    // Проверяем, что эффект активировался
    const activeFireworkCanvas = canvasElement.querySelectorAll("canvas");
    expect(activeFireworkCanvas.length).toBeGreaterThan(0);

    // Ждем завершения эффекта
    await new Promise(resolve => setTimeout(resolve, 10_500));

    // Проверяем, что эффект завершился
    const finalCanvas = canvasElement.querySelectorAll("canvas");
    expect(finalCanvas.length).toBe(0);
  },
  parameters: {
    docs: {
      description: {
        story: "Эффект фейерверка. Активируется кнопкой и автоматически завершается через 10 секунд."
      }
    }
  }
}`,..._.parameters?.docs?.source}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => {
    const [isActive, setIsActive] = useState(false);
    return <TestWrapper onActivate={() => setIsActive(true)}>
        {isActive && <EmojiParticles input={emojiParticlesInput} callback={() => setIsActive(false)} />}
      </TestWrapper>;
  },
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);

    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что кнопка существует
    const activateButton = canvas.getByRole("button", {
      name: /активировать эффект/i
    });
    expect(activateButton).toBeInTheDocument();

    // Проверяем, что эффект не активен изначально
    const emojiCanvas = canvasElement.querySelectorAll("canvas");
    expect(emojiCanvas.length).toBe(0);

    // Нажимаем кнопку активации
    await userEvent.click(activateButton);

    // Ждем появления эффекта (эмодзи требуют больше времени для загрузки)
    await new Promise(resolve => setTimeout(resolve, 2000));

    // Проверяем, что эффект активировался
    const activeEmojiCanvas = canvasElement.querySelectorAll("canvas");
    expect(activeEmojiCanvas.length).toBeGreaterThan(0);

    // Ждем завершения эффекта
    await new Promise(resolve => setTimeout(resolve, 12_000));

    // Проверяем, что эффект завершился
    const finalCanvas = canvasElement.querySelectorAll("canvas");
    expect(finalCanvas.length).toBe(0);
  },
  parameters: {
    docs: {
      description: {
        story: "Эффект частиц эмодзи 7TV, FFZ, BTTV и Twitch. Каталог отдаётся MSW-моком \`/api/Twitch/emotes\`: \`Okayeg\` (7TV), \`LuL\` (BTTV), \`YooHoo\` (FFZ), \`Kappa\` (Twitch). Активируется кнопкой и автоматически завершается через 10 секунд."
      }
    }
  }
}`,...y.parameters?.docs?.source}}},b=[`ConfettyEffect`,`FireworkEffect`,`EmojiParticlesEffect`]})))()}x();export{g as ConfettyEffect,y as EmojiParticlesEffect,_ as FireworkEffect,b as __namedExportsOrder,h as default};