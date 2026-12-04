// すべての石：空の盤の真ん中に置いて、エラーが出ないか、盤か手札が変わるかを見る（自動で全部の石を回る）
const SKIP = { acquire: "手に入れたときに変わる石（盤には置かない）" };
for (const key of Object.keys(CARDS)) {
  const d = CARDS[key];
  if (d.acquire && d.acquire !== "migawari") continue;
  test(`置ける：${d.name}`, () => {
    T.setup({ cells: { "0,0": P, "4,4": C }, hand: [key, "normal", "normal", "normal"] });
    const before = boardKey(game.board) + "|" + game.hand.length;
    if (d.action === "kumotsu") { useKumotsu(); const b = document.querySelector("#modal [data-id]"); if (b) b.click(); }
    else if (d.action === "ayumi") { T.play("0,0"); T.play("0,1"); }
    else if (d.action === "kuzushi") T.play("0,0");
    else T.play("2,2");
    if (game.rendan) T.play("3,3", { i: game.sel });
    const after = boardKey(game.board) + "|" + game.hand.length;
    T.ok(before !== after, "何も起きなかった（" + game.msg + "）");
    document.querySelector("#modal").hidden = true;
  });
}
