import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./jsx-runtime-CA2T8_y1.js";import{n,t as r}from"./OverlayStoryStage-_ii1js1J.js";import{n as i}from"./waitFor-BC0yzHK_.js";import{l as a,o}from"./wire-BOmgcCHP.js";import{n as s,t as c}from"./EmojiRouletteManager-Bd0p_dDm.js";function l(){return(0,u.jsx)(`div`,{"data-testid":`reward-card`,style:{position:`fixed`,left:16,bottom:16,zIndex:1e4,display:`flex`,flexDirection:`column`,gap:6,maxWidth:420,padding:`14px 18px`,borderRadius:14,border:`1px solid rgba(255,255,255,0.18)`,background:`rgba(12,12,20,0.85)`,color:`#fff`,fontFamily:`system-ui, sans-serif`,boxShadow:`0 0 24px rgba(0,0,0,0.5)`},children:(0,u.jsxs)(`div`,{style:{display:`flex`,alignItems:`baseline`,justifyContent:`space-between`,gap:12},children:[(0,u.jsx)(`strong`,{style:{fontSize:18},children:`🎰 Эмодзи-рулетка`}),(0,u.jsx)(`span`,{style:{color:`#f700ff`,fontWeight:700},children:`8 баллов`})]})})}var u,d,f,p,m,h,g,_,v;function y(){return(y=e((()=>{n(),o(),s(),u=t(),{expect:d,userEvent:f,within:p}=__STORYBOOK_MODULE_TEST__,m={kappa:{provider:`twitch`,scope:`global`,emoteId:`25`,name:`Kappa`},okayeg:{provider:`7tv`,scope:`channel`,emoteId:`01EZPFKAH8000FNWX000ADZW5H`,name:`Okayeg`},lul:{provider:`bttv`,scope:`global`,emoteId:`567b00c61ddbe1786688a633`,name:`LuL`},yoohoo:{provider:`ffz`,scope:`global`,emoteId:`6`,name:`YooHoo`}},h=[[{user:a.normal,slots:[m.okayeg,m.lul,m.yoohoo],outcome:`Miss`,refundedPoints:0,refundedRedemptions:0}],[{user:a.moderator,slots:[m.lul,m.lul,m.lul],outcome:`SameEmoji`,refundedPoints:8,refundedRedemptions:1}],[{user:a.broadcaster,slots:[m.kappa,m.kappa,m.kappa],outcome:`Jackpot`,refundedPoints:320,refundedRedemptions:3}]],g={title:`OBS Components/EmojiRoulette`,component:c,parameters:{layout:`fullscreen`,docs:{description:{component:"Эмодзи-рулетка за 8 баллов канала: три барабана, итог и возвраты. Событие `EmojiRoulette` выдаётся кнопкой, варианты переключаются «Следующий»."}}},tags:[`autodocs`,`overlay`]},_={render:()=>(0,u.jsxs)(u.Fragment,{children:[(0,u.jsx)(l,{}),(0,u.jsx)(r,{event:`EmojiRoulette`,variants:h,label:`EmojiRoulette`,children:(0,u.jsx)(c,{})})]}),play:async({canvasElement:e})=>{let t=p(e);await f.click(t.getByTestId(`story-activate`)),await i(()=>e.textContent?.includes(a.normal.displayName)),d(e.textContent).toContain(a.normal.displayName);let n=p(t.getByTestId(`reward-card`));d(n.getByText(`🎰 Эмодзи-рулетка`)).toBeTruthy(),d(n.getByText(`8 баллов`)).toBeTruthy();let r=e.textContent??``;d(r).not.toContain(`3 одинаковых`),d(r).not.toContain(`3 каппы`),d(r).not.toContain(`возврат активации`)}},_.parameters={..._.parameters,docs:{..._.parameters?.docs,source:{originalSource:`{
  render: () => <>
      <RewardCard />
      <OverlayStoryStage event="EmojiRoulette" variants={variants} label="EmojiRoulette">
        <EmojiRoulette />
      </OverlayStoryStage>
    </>,
  play: async ({
    canvasElement
  }) => {
    const canvas = within(canvasElement);
    await userEvent.click(canvas.getByTestId("story-activate"));
    await waitFor(() => canvasElement.textContent?.includes(storyUsers.normal.displayName));
    expect(canvasElement.textContent).toContain(storyUsers.normal.displayName);
    const rewardCard = within(canvas.getByTestId("reward-card"));
    expect(rewardCard.getByText("🎰 Эмодзи-рулетка")).toBeTruthy();
    expect(rewardCard.getByText("8 баллов")).toBeTruthy();

    // Правила награды живут в описании Twitch-награды, а не в стори или оверлее.
    const content = canvasElement.textContent ?? "";
    expect(content).not.toContain("3 одинаковых");
    expect(content).not.toContain("3 каппы");
    expect(content).not.toContain("возврат активации");
  }
}`,..._.parameters?.docs?.source}}},v=[`Default`]})))()}y();export{_ as Default,v as __namedExportsOrder,g as default};