import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./MetaPanel-BYXcS6RR.js";var i,a,o,s,c,l,u,d,f,p;function m(){return(m=e((()=>{n(),i=t(),{expect:a}=__STORYBOOK_MODULE_TEST__,o={title:`Stream Components/Scoreboard/AdminPanel/MetaPanel`,component:r,parameters:{layout:`centered`,docs:{description:{component:`Панель для настройки мета-информации скорборда: название турнира и правила боя.`}}},tags:[`autodocs`],argTypes:{setMeta:{action:`meta changed`}},decorators:[e=>(0,i.jsx)(`div`,{style:{width:`400px`,padding:`20px`,background:`#f8f9fa`},children:(0,i.jsx)(e,{})})]},s={args:{meta:{title:`Tournament Name`,fightRule:`Grand Finals`}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="meta-panel"]`);a(t).toBeInTheDocument()}},c={args:{meta:{title:`Street Fighter 6 Championship`,fightRule:`Grand Finals`}},parameters:{docs:{description:{story:`Мета-панель для турнирного матча.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`input[placeholder*="title"]`);a(t).toBeInTheDocument()}},l={args:{meta:{title:`Exhibition Match`,fightRule:`Best of 3`}},parameters:{docs:{description:{story:`Мета-панель для выставочного матча.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`input[placeholder*="fight"]`);a(t).toBeInTheDocument()}},u={args:{meta:{title:`Season Finals`,fightRule:`Best of 5`}},parameters:{docs:{description:{story:`Мета-панель для финального матча сезона.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelectorAll(`input[type="text"]`);a(t.length).toBeGreaterThan(0)}},d={args:{meta:{title:``,fightRule:``}},parameters:{docs:{description:{story:`Мета-панель с пустыми полями.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="card"]`);a(t).toBeInTheDocument()}},f={args:{meta:{title:`Very Long Tournament Name That Might Overflow`,fightRule:`Special Rules for This Tournament`}},parameters:{docs:{description:{story:`Мета-панель с длинным названием турнира.`}}},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),a(e).toBeInTheDocument();let t=e.querySelector(`[class*="card-header"]`);a(t).toBeInTheDocument()}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "Tournament Name",
      fightRule: "Grand Finals"
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие панели мета-информации
    const panel = canvasElement.querySelector('[class*="meta-panel"]');
    expect(panel).toBeInTheDocument();
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "Street Fighter 6 Championship",
      fightRule: "Grand Finals"
    }
  },
  parameters: {
    docs: {
      description: {
        story: "Мета-панель для турнирного матча."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие поля названия турнира
    const titleInput = canvasElement.querySelector('input[placeholder*="title"]');
    expect(titleInput).toBeInTheDocument();
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "Exhibition Match",
      fightRule: "Best of 3"
    }
  },
  parameters: {
    docs: {
      description: {
        story: "Мета-панель для выставочного матча."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие поля правил боя
    const fightRuleInput = canvasElement.querySelector('input[placeholder*="fight"]');
    expect(fightRuleInput).toBeInTheDocument();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "Season Finals",
      fightRule: "Best of 5"
    }
  },
  parameters: {
    docs: {
      description: {
        story: "Мета-панель для финального матча сезона."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие всех полей ввода
    const inputs = canvasElement.querySelectorAll('input[type="text"]');
    expect(inputs.length).toBeGreaterThan(0);
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "",
      fightRule: ""
    }
  },
  parameters: {
    docs: {
      description: {
        story: "Мета-панель с пустыми полями."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие карточки
    const card = canvasElement.querySelector('[class*="card"]');
    expect(card).toBeInTheDocument();
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {
    meta: {
      title: "Very Long Tournament Name That Might Overflow",
      fightRule: "Special Rules for This Tournament"
    }
  },
  parameters: {
    docs: {
      description: {
        story: "Мета-панель с длинным названием турнира."
      }
    }
  },
  play: async ({
    canvasElement
  }) => {
    await new Promise(resolve => setTimeout(resolve, 100));
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие заголовка карточки
    const cardHeader = canvasElement.querySelector('[class*="card-header"]');
    expect(cardHeader).toBeInTheDocument();
  }
}`,...f.parameters?.docs?.source}}},p=[`Default`,`Tournament`,`Exhibition`,`Finals`,`Empty`,`LongTitle`]})))()}m();export{s as Default,d as Empty,l as Exhibition,u as Finals,f as LongTitle,c as Tournament,p as __namedExportsOrder,o as default};