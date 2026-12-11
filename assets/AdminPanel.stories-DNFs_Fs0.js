import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{i as n,t as r}from"./chunk-UVKPFVEO-o5AIvVwE.js";import{n as i,t as a}from"./AdminPanel-DSTPSgFp.js";var o,s,c,l,u,d,f,p,m,h;function g(){return(g=e((()=>{n(),i(),o=t(),{expect:s}=__STORYBOOK_MODULE_TEST__,c={title:`Stream Components/Scoreboard/AdminPanel`,component:a,parameters:{layout:`fullscreen`,docs:{description:{component:`Панель администратора для управления скорбордом. Позволяет настраивать игроков, цвета, видимость и мета-информацию.`}}},tags:[`autodocs`],decorators:[e=>(0,o.jsx)(r,{children:(0,o.jsx)(`div`,{style:{width:`100vw`,height:`100vh`,background:`#f8f9fa`,position:`relative`,overflow:`auto`},children:(0,o.jsx)(e,{})})})]},l={args:{},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelector(`[class*="adminPanel"]`);s(t).toBeInTheDocument()}},u={args:{},parameters:{docs:{description:{story:`Панель администратора в десктопном режиме с полным функционалом.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelectorAll(`[class*="player-card"]`);s(t.length).toBeGreaterThan(0)}},d={args:{},parameters:{docs:{description:{story:`Панель администратора в мобильном режиме (автоматический редирект на /admin).`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelector(`[class*="admin-panel"]`);s(t).toBeInTheDocument()}},f={args:{},parameters:{docs:{description:{story:`Панель с предустановленными данными игроков и турнира.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelectorAll(`button`);s(t.length).toBeGreaterThan(0)}},p={args:{},parameters:{docs:{description:{story:`Панель с акцентом на настройку цветов скорборда.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelectorAll(`input[type="color"]`);s(t.length).toBeGreaterThan(0)}},m={args:{},parameters:{docs:{description:{story:`Панель с акцентом на управление данными игроков.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),s(e).toBeInTheDocument();let t=e.querySelectorAll(`input[type="text"]`);s(t.length).toBeGreaterThan(0)}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {},
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных панелей
    const adminPanel = canvasElement.querySelector('[class*="adminPanel"]');
    expect(adminPanel).toBeInTheDocument();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Панель администратора в десктопном режиме с полным функционалом."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие карточек игроков
    const playerCards = canvasElement.querySelectorAll('[class*="player-card"]');
    expect(playerCards.length).toBeGreaterThan(0);
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Панель администратора в мобильном режиме (автоматический редирект на /admin)."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // В мобильном режиме должен произойти редирект
    // Проверяем базовую структуру
    const container = canvasElement.querySelector('[class*="admin-panel"]');
    expect(container).toBeInTheDocument();
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Панель с предустановленными данными игроков и турнира."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие элементов управления
    const actionButtons = canvasElement.querySelectorAll("button");
    expect(actionButtons.length).toBeGreaterThan(0);
  }
}`,...f.parameters?.docs?.source}}},p.parameters={...p.parameters,docs:{...p.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Панель с акцентом на настройку цветов скорборда."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие цветовых настроек
    const colorInputs = canvasElement.querySelectorAll('input[type="color"]');
    expect(colorInputs.length).toBeGreaterThan(0);
  }
}`,...p.parameters?.docs?.source}}},m.parameters={...m.parameters,docs:{...m.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Панель с акцентом на управление данными игроков."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие полей ввода для игроков
    const textInputs = canvasElement.querySelectorAll('input[type="text"]');
    expect(textInputs.length).toBeGreaterThan(0);
  }
}`,...m.parameters?.docs?.source}}},h=[`Default`,`Desktop`,`Mobile`,`WithCustomData`,`ColorCustomization`,`PlayerManagement`]})))()}g();export{p as ColorCustomization,l as Default,u as Desktop,d as Mobile,m as PlayerManagement,f as WithCustomData,h as __namedExportsOrder,c as default};