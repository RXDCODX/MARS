import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./PlayerCard-4j_PyViK.js";var i,a,o,s,c,l,u,d,f,p;function m(){return(m=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/Scoreboard/AdminPanel/PlayerCard`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Карточка игрока для панели администратора. Позволяет редактировать имя, спонсора, счет, тег, флаг и статус игрока.`}}},tags:[`autodocs`],decorators:[e=>(0,i.jsx)(`div`,{style:{width:`400px`,padding:`20px`,background:`#f8f9fa`},children:(0,i.jsx)(e,{})})]},s={args:{playerIndex:1,label:`Player 1`,accent:`#0dcaf0`},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},c={args:{playerIndex:2,label:`Player 2`,accent:`#6610f2`},parameters:{docs:{description:{story:`Карточка второго игрока с фиолетовым акцентом.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},l={args:{playerIndex:1,label:`Custom Player`,accent:`#ff6b35`},parameters:{docs:{description:{story:`Карточка игрока с кастомным оранжевым акцентом.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},u={args:{playerIndex:1,label:`Very Long Player Label`,accent:`#28a745`},parameters:{docs:{description:{story:`Карточка игрока с длинным названием.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},d={args:{playerIndex:2,label:`Dark Player`,accent:`#343a40`},parameters:{docs:{description:{story:`Карточка игрока с темным акцентом.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},f={args:{playerIndex:1,label:`Neon Player`,accent:`#00ff88`},parameters:{docs:{description:{story:`Карточка игрока с неоновым зеленым акцентом.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="player-card"]`);a(t).toBeInTheDocument()}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 1,
    label: "Player 1",
    accent: "#0dcaf0"
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 2,
    label: "Player 2",
    accent: "#6610f2"
  },
  parameters: {
    docs: {
      description: {
        story: "Карточка второго игрока с фиолетовым акцентом."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 1,
    label: "Custom Player",
    accent: "#ff6b35"
  },
  parameters: {
    docs: {
      description: {
        story: "Карточка игрока с кастомным оранжевым акцентом."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 1,
    label: "Very Long Player Label",
    accent: "#28a745"
  },
  parameters: {
    docs: {
      description: {
        story: "Карточка игрока с длинным названием."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 2,
    label: "Dark Player",
    accent: "#343a40"
  },
  parameters: {
    docs: {
      description: {
        story: "Карточка игрока с темным акцентом."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {
    playerIndex: 1,
    label: "Neon Player",
    accent: "#00ff88"
  },
  parameters: {
    docs: {
      description: {
        story: "Карточка игрока с неоновым зеленым акцентом."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие основных элементов
    const card = canvasElement.querySelector('[class*="player-card"]');
    expect(card).toBeInTheDocument();
  }
}`,...f.parameters?.docs?.source}}},p=[`Player1`,`Player2`,`WithCustomAccent`,`LongLabel`,`DarkAccent`,`NeonAccent`]})))()}m();export{d as DarkAccent,u as LongLabel,f as NeonAccent,s as Player1,c as Player2,l as WithCustomAccent,p as __namedExportsOrder,o as default};