// 石のテスト。新しい石や効果を足したら、ここに test(...) を足す。
// 盤は 5路（第1章）。P=あなた（黒）、C=CPU（白）。

// ---- 盤の印：石の名前の1文字目と合っているか（例外は理由つきで並べる） ----
test("盤の印と石の名前", () => {
  const LABEL = { 杭石: "杭", 楔石: "楔", 大黒柱: "柱", 鎧石: "鎧", 根性石: "根", 身代わり人形: "身", 復活石: "復",
    罠石: "罠", 爆弾石: "爆", 呪い石: "呪", 報復石: "報", 聖域石: "聖" };
  const byKey = { kui: "杭石", kusabi: "楔石", daikoku: "大黒柱", yoroi: "鎧石", konjo: "根性石", doll: "身代わり人形", tane: "復活石",
    wana: "罠石", jirai: "爆弾石", noroi: "呪い石", hofuku: "報復石", kekkai: "聖域石" };
  for (const [k, name] of Object.entries(byKey)) {
    T.setup({ hand: [k] });
    T.play("2,2");
    const rec = T.meta("2,2");
    T.eq(rec ? metaLabel(rec).replace(/\d+$/, "") : "", LABEL[name], name + "の印");
  }
  T.setup({ hand: ["tanemaki"] }); T.play("2,2"); T.eq(metaLabel(T.meta("2,2")).replace(/\d+$/, ""), "種", "種まき石の印");
  T.setup({ hand: ["bunretsu"] }); T.play("2,2"); T.eq(metaLabel(T.meta("2,2")).replace(/\d+$/, ""), "分", "分裂石の印");
});

// ---- 色を変える・入れ替える効果は、印のついた石を変えない ----
const CPU_MARKS = { 杭: { perm: true, label: "杭" }, 爆弾: { bomb: true, label: "爆" }, 種まき: { cgrow: { type: "tane", at: 99 }, label: "種" }, 分裂: { cgrow: { type: "bun", next: 99, left: 3 }, label: "分" } };
test("オセロ：普通のCPUの石は変わる", () => {
  T.setup({ cells: { "2,2": C }, hand: ["othello"] }); T.orient("2,2", ["2,1", "2,3"]); T.play("2,2");
  T.eq(T.at("2,2"), P, "間の石");
});
for (const [nm, rec] of Object.entries(CPU_MARKS)) {
  test(`オセロ・寝返り・入れ替え・染め：CPUの${nm}は変わらない`, () => {
    T.setup({ cells: { "2,2": C }, meta: { "2,2": rec }, hand: ["othello"] }); T.orient("2,2", ["2,1", "2,3"]); T.play("2,2");
    T.eq(T.at("2,2"), C, "オセロ"); T.eq(T.at("2,1"), P, "オセロの石は置ける");
    T.setup({ cells: { "2,2": C }, meta: { "2,2": rec }, hand: ["negaeri"], extra: { oi: 2 } }); T.play("1,2"); T.eq(T.at("2,2"), C, "寝返り");
    T.setup({ cells: { "2,2": C }, meta: { "2,2": rec }, hand: ["irekae"], extra: { oi: 2 } }); T.play("1,2"); T.eq(T.at("2,2"), C, "入れ替え");
    T.setup({ cells: { "2,2": C }, meta: { "2,2": rec }, hand: ["some"] }); T.play("1,2"); T.eq(T.at("2,2"), C, "染め");
  });
}
test("CPUの寝返りは、印のついたあなたの石を選ばない", () => {
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { armor: true, label: "鎧" } } });
  T.ok(markedAt(T.pt("2,2")), "鎧石は印つき");
});

// ---- 取られたときの効果は、どんな取られ方でも出る ----
test("爆弾の爆発で罠石・復活石が取られると効果が出る", () => {
  T.setup({ cells: { "1,1": P, "1,2": C }, meta: { "1,1": { trap: "wana", label: "罠" } } });
  explodeBomb(T.pt("1,2")); T.eq(T.at("1,1"), EMPTY, "罠石は取られる"); T.eq(game.skipCpu, 1, "罠が発動");
  T.setup({ cells: { "1,1": P, "1,2": C }, meta: { "1,1": { seed: true, label: "復" } } });
  explodeBomb(T.pt("1,2")); T.eq(game.pending.length, 1, "復活の種が残る");
});
test("爆弾の爆発：鎧は外れるだけ、人形が身代わり、杭は残る", () => {
  T.setup({ cells: { "1,1": P, "1,2": C }, meta: { "1,1": { armor: true, label: "鎧" } } });
  explodeBomb(T.pt("1,2")); T.eq(T.at("1,1"), P, "鎧の石は残る"); T.eq(T.meta("1,1").armor, false, "鎧は外れる");
  T.setup({ cells: { "1,1": P, "1,0": P, "1,2": C }, meta: { "1,0": { doll: true, label: "身" } } });
  explodeBomb(T.pt("1,2")); T.eq(T.at("1,1"), P, "狙われた石は残る"); T.eq(T.at("1,0"), EMPTY, "人形が身代わり");
  T.setup({ cells: { "1,1": P, "1,2": C }, meta: { "1,1": { perm: true, label: "杭" } } });
  explodeBomb(T.pt("1,2")); T.eq(T.at("1,1"), P, "杭は取られない");
});
test("CPUの種まきで罠石が取られると罠が発動する", () => {
  T.setup({ cells: { "0,0": P, "0,1": C, "1,1": C, "2,1": P, "1,2": P }, meta: { "0,0": { trap: "wana", label: "罠" }, "1,1": { cgrow: { type: "tane", at: game.cTurn + 1 }, label: "種" } } });
  endCpuTurn(); T.eq(T.at("1,0"), C, "種まきが生える"); T.eq(T.at("0,0"), EMPTY, "罠石は取られる"); T.eq(game.skipCpu, 1, "罠が発動");
});
test("根性の期限切れで取られた罠石も発動する", () => {
  T.setup({ cells: { "0,0": P, "0,1": C, "1,0": C }, meta: { "0,0": { konjo: true, konjoUntil: game.pTurn, trap: "wana", label: "根" } } });
  endPlayerTurn(); T.eq(T.at("0,0"), EMPTY, "期限切れで取られる"); T.eq(game.skipCpu, 1, "罠が発動");
});
test("爆弾石（あなた）・報復石は杭を取らない", () => {
  T.setup({ cells: { "1,1": EMPTY, "1,2": C }, meta: { "1,2": { perm: true, label: "杭" } } });
  springTrap({ kind: "jirai", p: T.pt("1,1") }); T.eq(T.at("1,2"), C, "地雷");
  springTrap({ kind: "hofuku", p: T.pt("1,1") }); T.eq(T.at("1,2"), C, "報復");
});

// ---- 身代わり人形 ----
test("人形：ほかの石がすべて守られていれば身代わりにならない", () => {
  T.setup({ cells: { "0,0": P, "0,1": P, "0,2": C, "1,0": C }, meta: { "0,0": { doll: true, label: "身", shield: true, shieldUntil: 99 }, "0,1": { shield: true, shieldUntil: 99 } } });
  const r = placeStones(game.board, C, [T.pt("1,1")], game.meta);
  T.eq(r.board.cells[T.pt("0,0")], P, "人形は残る");
});
test("人形：連が取られるとき人形だけが取られる", () => {
  T.setup({ cells: { "0,0": P, "0,1": P, "0,2": C, "1,0": C }, meta: { "0,0": { doll: true, label: "身" } } });
  const r = placeStones(game.board, C, [T.pt("1,1")], game.meta);
  T.eq(r.board.cells[T.pt("0,0")], EMPTY, "人形は取られる"); T.eq(r.board.cells[T.pt("0,1")], P, "ほかは残る");
});

// ---- 置けない点 ----
test("CPUの種まき・分裂は、CPUが置けない点に生えない", () => {
  for (let i = 0; i < 20; i++) {
    T.setup({ cells: { "2,2": C, "2,0": P }, meta: { "2,2": { cgrow: { type: "tane", at: game.cTurn + 1 }, label: "種" }, "2,0": { kekkai: true, label: "結" } }, cursed: ["1,2", "3,2"] });
    endCpuTurn();
    T.ok(["1,2", "3,2", "2,1"].every(q => T.at(q) === EMPTY), "禁止点に生えた（" + i + "回目）");
  }
});

// ---- 動かす・伸びる ----
test("歩石で動かした伸び石は、動かした先から伸びる", () => {
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { grow: { type: "nobi", dir: 1, tip: T.pt("2,2"), left: 4 } } } });
  game.moveFrom = T.pt("2,2"); const pv = previewMove(T.pt("3,2")); applyPlace(P, pv.placed, pv.res); game.moveFrom = -1;
  endPlayerTurn(); T.eq(T.at("3,3"), P, "動かした先の右"); T.eq(T.at("2,3"), EMPTY, "元の場所からは伸びない");
});
test("オセロの間の点（石がある）を押すと置ける", () => {
  T.setup({ cells: { "2,2": C }, meta: { "2,2": { perm: true, label: "杭" } }, hand: ["othello"] });
  T.ok(T.orient("2,2", ["2,1", "2,3"]) >= 0, "向き"); T.play("2,2");
  T.eq(T.at("2,1"), P, "左"); T.eq(T.at("2,3"), P, "右");
});

// ---- 早打ち石 ----
test("早打ち石：CPUの手番を挟まずに続けて打てる", () => {
  T.setup({ hand: ["hayauchi", "normal", "normal", "normal", "normal"] });
  const n0 = game.hand.length;
  T.play("2,2");
  T.eq(game.busy, false, "CPUの番にならない"); T.eq(game.actionsLeft, 3, "3手に数えない"); T.eq(game.hand.length, n0 - 1, "1枚引かない");
  T.play("2,3"); T.eq(game.busy, true, "次の1手のあとはCPUの番");
});
test("早打ち石を2枚続けると5手打てる", () => {
  T.setup({ hand: ["hayauchi", "hayauchi", "normal", "normal", "normal"] });
  T.play("0,0"); T.play("0,2"); T.eq(game.busy, false, "2枚目のあともCPUの番にならない");
  T.play("0,4"); T.play("2,0"); T.play("2,2");
  T.eq(game.board.cells.filter(v => v === P).length, 5, "置いた石の数");
});
test("早打ち石が最後の手札なら、ふつうにCPUの番になる", () => {
  T.setup({ hand: ["hayauchi"] });
  T.play("2,2"); T.eq(game.busy, true, "CPUの番");
});

// ---- 手札0枚 ----
test("手数が残っていて手札0枚なら、残りは強制パス（数えない）", () => {
  T.setup({ hand: [], extra: { sel: -1 } }); game.draw = []; game.discard = [];
  playerTurnStart();
  T.eq(game.actionsLeft, 2, "1手分がパスになる"); T.eq(game.passCount, 0, "終局の判定に数えない"); T.eq(game.busy, true, "CPUの番");
});
test("安全装置：どちらも石を置かない手番が6回続いたら終局", () => {
  T.setup({ hand: [], extra: { sel: -1 } }); game.draw = []; game.discard = []; game.idle = 5;
  playerTurnStart();
  T.eq(game.over, true, "終局");
  document.querySelector("#modal").hidden = true;
});

// ---- 崩し石 ----
test("崩し石：自分の石を取り除く（取られた扱いにしない）", () => {
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { trap: "wana", label: "罠" } }, hand: ["kuzushi", "normal"] });
  T.play("2,2");
  T.eq(T.at("2,2"), EMPTY, "取り除かれる"); T.eq(game.skipCpu, 0, "罠は発動しない"); T.eq(game.actionsLeft, 2, "1手に数える");
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { seed: true, label: "復" } }, hand: ["kuzushi"] });
  T.play("2,2"); T.eq(game.pending.length, 0, "復活石は生えない");
  T.setup({ cells: { "2,2": C }, hand: ["kuzushi"] }); T.play("2,2"); T.eq(T.at("2,2"), C, "CPUの石は取り除けない");
});
test("崩し石：石のある点を押しても説明ではなく使える", () => {
  T.setup({ cells: { "2,2": P }, hand: ["kuzushi"] });
  const pv = preview(T.pt("2,2")); T.ok(pv && !pv.bad && pv.kuzushi === T.pt("2,2"), "取り除く操作になる");
});

// ---- 立入禁止石 ----
test("立入禁止石：石を置かずに、この局の間CPUが置けない点にする", () => {
  T.setup({ hand: ["kinshi", "normal"] });
  T.play("2,2");
  T.eq(T.at("2,2"), EMPTY, "石は置かない"); T.ok(cpuBan().has(T.pt("2,2")), "CPUは置けない"); T.eq(game.actionsLeft, 2, "1手に数える");
  T.ok(game.exile.some(c => c.key === "kinshi"), "除外される");
  T.ok(!pBan().has(T.pt("2,2")), "あなたは置ける");
});
test("立入禁止石：石が置かれて取られたあとも、CPUは置けない", () => {
  T.setup({ hand: ["kinshi"] }); T.play("0,0");
  game.board.cells[T.pt("0,0")] = P; game.board.cells[T.pt("0,0")] = EMPTY;
  T.ok(cpuBan().has(T.pt("0,0")), "置けないまま");
});

// ---- 予約石 ----
test("予約石：1つ置き、予約した点に次の手番の終わりに置かれる", () => {
  T.setup({ hand: ["yoyaku", "normal", "normal"] });
  T.play("0,0"); T.eq(game.rendan, "yoyaku", "予約する点を選ぶ");
  game.cursor = T.pt("4,4"); playerPlace();
  T.eq(T.at("4,4"), EMPTY, "すぐには置かれない"); T.eq(game.actionsLeft, 2, "1手に数える");
  T.ok(game.exile.some(c => c.key === "yoyaku"), "除外される");
  endPlayerTurn(); T.eq(T.at("4,4"), P, "次の手番の終わりに置かれる");
});
test("予約石：自殺になる点は予約できない／埋まっていたら置かれない", () => {
  T.setup({ cells: { "0,1": C, "1,0": C }, hand: ["yoyaku"] });
  T.play("4,4"); game.cursor = T.pt("0,0"); playerPlace();
  T.eq(game.rendan, "yoyaku", "自殺点は選べない");
  game.cursor = T.pt("2,2"); playerPlace();
  game.board.cells[T.pt("2,2")] = C;
  endPlayerTurn(); endPlayerTurn(); T.eq(T.at("2,2"), C, "埋まっていれば置かれない");
  T.eq(game.pending.length, 0, "予約は消える");
});

// ---- 土台石 ----
test("土台石：普通の石を重ねると、上下左右の空き点すべてに置かれる", () => {
  T.setup({ cells: { "1,2": C }, hand: ["dodai", "normal"] });
  T.play("2,2"); T.eq(metaLabel(T.meta("2,2")), "土", "印");
  T.ok(game.exile.some(c => c.key === "dodai"), "除外される");
  T.play("2,2", { i: 0 });
  T.eq(T.at("2,1"), P, "左"); T.eq(T.at("2,3"), P, "右"); T.eq(T.at("3,2"), P, "下"); T.eq(T.at("1,2"), C, "埋まっている上はそのまま");
  T.ok(!T.meta("2,2").dodai, "土台石は1回で終わり");
});
test("土台石：重ねられるのは普通の石だけ", () => {
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { dodai: true, label: "土" } }, hand: ["niko"] });
  T.ok(preview(T.pt("2,2")).bad, "二子石は重ねられない");
  T.setup({ cells: { "2,2": P }, meta: { "2,2": { dodai: true, label: "土" } }, hand: ["normal"] });
  T.ok(!preview(T.pt("2,2")).bad, "普通の石は重ねられる");
});
test("聖域石は伝説", () => { T.eq(CARDS.kekkai.rar, 4, "レア度"); });

// ---- 爆弾石（CPU） ----
test("爆弾石：取ると、上下左右のあなたの石が1つずつすべて取られる（取った石も）", () => {
  T.setup({ cells: { "0,2": P, "1,3": P, "1,2": P, "0,3": C }, meta: { "0,3": { bomb: true, label: "爆" } }, hand: ["normal"] });
  T.play("0,4");
  T.eq(T.at("0,3"), EMPTY, "爆弾石は取られる");
  T.eq(T.at("0,4"), EMPTY, "取った石も取られる"); T.eq(T.at("0,2"), EMPTY, "左"); T.eq(T.at("1,3"), EMPTY, "下");
  T.eq(T.at("1,2"), P, "隣でない石は残る");
});
test("爆弾石：守りの石は残り、人形の身代わりは1回まで", () => {
  T.setup({ cells: { "1,1": P, "1,3": P, "0,2": P, "2,2": P, "2,3": P, "1,2": C },
    meta: { "1,1": { perm: true, label: "杭" }, "1,3": { armor: true, label: "鎧" }, "2,3": { doll: true, label: "身" } } });
  explodeBomb(T.pt("1,2"));
  T.eq(T.at("1,1"), P, "杭は残る"); T.eq(T.at("1,3"), P, "鎧は外れるだけ"); T.eq(T.meta("1,3").armor, false, "鎧が外れる");
  T.eq(T.at("0,2"), EMPTY, "上は取られる");
  T.eq(T.at("2,3"), EMPTY, "人形が身代わり"); T.eq(T.at("2,2"), P, "人形の連の石は残る");
});

test("爆弾石（あなた）：取られると、上下左右のCPUの石を1つずつすべて取る（取った石も）", () => {
  T.setup({ cells: { "2,2": P, "1,2": C, "3,2": C, "2,1": C, "2,4": C }, meta: { "2,2": { trap: "jirai", label: "爆" } } });
  const r = placeStones(game.board, C, [T.pt("2,3")], game.meta);
  game.board = r.board; game.meta = r.meta; handleEvents(r.events, C);
  T.eq(T.at("2,2"), EMPTY, "爆弾石は取られる");
  ["1,2", "3,2", "2,1", "2,3"].forEach(q => T.eq(T.at(q), EMPTY, "隣のCPUの石 " + q));
  T.eq(T.at("2,4"), C, "隣でないCPUの石は残る");
});
test("爆弾石の連鎖：爆発で取られた爆弾石も爆発する", () => {
  // CPUの爆弾(1,2)を取る → 隣のあなたの爆弾(1,1)が取られて爆発 → その隣のCPUの石(0,1)も取られる
  T.setup({ cells: { "1,1": P, "1,2": C, "0,1": C, "1,0": C, "0,2": P, "2,2": P, "1,3": P },
    meta: { "1,2": { bomb: true, label: "爆" }, "1,1": { trap: "jirai", label: "爆" } }, hand: ["normal"] });
  explodeBomb(T.pt("1,2"));
  T.eq(T.at("1,1"), EMPTY, "あなたの爆弾石は取られる");
  T.eq(T.at("0,1"), EMPTY, "連鎖でCPUの石が取られる"); T.eq(T.at("1,0"), EMPTY, "連鎖でCPUの石が取られる");
});

// ---- 自分で取らせた罠 ----
test("自分の白黒二子石で自分の罠石を取らせても、罠が発動する", () => {
  T.setup({ cells: { "0,0": P, "1,0": C }, meta: { "0,0": { trap: "wana", label: "罠" } }, hand: ["shirokuro"] });
  let ok = false;
  for (let oi = 0; oi < 8 && !ok; oi++) { game.oi = oi; const pv = preview(T.pt("1,1")); ok = pv && !pv.bad && pv.cols && pv.pts[pv.cols.indexOf(C)] === T.pt("0,1"); }
  T.ok(ok, "白を(0,1)に置く向きがある");
  T.play("1,1");
  T.eq(T.at("0,0"), EMPTY, "罠石は取られる"); T.eq(game.skipCpu, 1, "罠が発動");
});
test("自分の白黒二子石で自分の爆弾石を取らせると、爆発する", () => {
  T.setup({ cells: { "0,0": P, "1,0": C }, meta: { "0,0": { trap: "jirai", label: "爆" } }, hand: ["shirokuro"] });
  for (let oi = 0; oi < 8; oi++) { game.oi = oi; const pv = preview(T.pt("1,1")); if (pv && !pv.bad && pv.cols && pv.pts[pv.cols.indexOf(C)] === T.pt("0,1")) break; }
  T.play("1,1");
  T.eq(T.at("1,0"), EMPTY, "隣のCPUの石が取られる"); T.eq(T.at("0,1"), EMPTY, "取った白い石も取られる");
});

// ---- 鎧が外れた石（2026-12-14 にルールを変えたときに、作者の判断で足した） ----
// 1つだけで囲まれた鎧石は、鎧が外れたあと呼吸点0のまま残り、杭石と同じになっていた。
// 外れたあと、次の自分の手番の終わりに呼吸点がなければ取られる（根性石・盾の期限切れと同じ）
test("鎧石：1つだけで囲まれて鎧が外れると、次の自分の手番の終わりに取られる", () => {
  T.setup({ cells: { "2,2": P, "1,2": C, "2,1": C, "2,3": C }, meta: { "2,2": { armor: true, label: "鎧" } } });
  // CPU が最後の呼吸点 (3,2) に置く（CPU の手番と同じ処理）
  const q = T.pt("3,2"), res = placeStones(game.board, C, [q], game.meta);
  applyPlace(C, [q], res); handleEvents(res.events, C);
  T.eq(T.at("2,2"), P, "鎧が外れて、いったん残る");
  T.eq(T.meta("2,2").armor, false, "鎧は外れる");
  endPlayerTurn();
  T.eq(T.at("2,2"), EMPTY, "次の自分の手番の終わりに、呼吸点がなければ取られる");
});
test("鎧石：鎧が外れたあと、その手番のうちに呼吸点を作れば残る", () => {
  // (2,1) の白は、(2,0) に置くと取れる
  T.setup({ cells: { "2,2": P, "1,2": C, "2,1": C, "2,3": C, "1,1": P, "3,1": P }, meta: { "2,2": { armor: true, label: "鎧" } } });
  const q = T.pt("3,2"), res = placeStones(game.board, C, [q], game.meta);
  applyPlace(C, [q], res); handleEvents(res.events, C);
  T.play("2,0"); // (2,1) の白を取って、鎧の石に呼吸点を作る（手番の終わりの処理も動く）
  T.eq(T.at("2,1"), EMPTY, "白を取った");
  T.eq(T.at("2,2"), P, "呼吸点ができたので残る");
  T.ok(!T.meta("2,2").armorBroken, "取られるかの判定は1回だけ（印は消える）");
});

// ---- 先送り石・掃除石（2026-12-15 にルールを変えたときに、作者の判断で足した） ----
// 手札の終わりまで打つ：手札の先頭から順に、空いている1列目に1つずつ置く
const KEEP_CARDS = ["sakiokuri", "sakiokuri", "normal", "niko", "sanren"];
function setupKeep(hand) {
  T.setup({ hand, extra: { actionsLeft: 3 } });
  game.draw = Array.from({ length: 6 }, (_, i) => ({ id: 8000 + i, key: "normal" })); game.discard = []; game.exile = [];
  ["0,0", "0,4", "0,8"].forEach(p => T.play(p));
}
const keepModal = () => { const m = $("#modal"); return m.hidden ? "" : m.textContent; };
const keepPick = id => $(`#modal [data-id="${id}"]`).click();
test("先送り石：2つ使うと、手札の終わりに2枚まで1つずつ選んで持ち越せる", () => {
  setupKeep(KEEP_CARDS);
  T.eq(game.keepN, 2, "2つ使うと、持ち越せる枚数は2");
  T.ok(keepModal().includes("あと2枚"), "手札の終わりに選ぶ窓が出る（あと2枚）");
  keepPick(9003); // 二子石
  T.ok(keepModal().includes("あと1枚"), "1つ選ぶと、もう1つ選べる（あと1枚）");
  T.ok(!$('#modal [data-id="9003"]'), "選んだ石は、次の窓には出ない");
  keepPick(9004); // 三連石
  T.eq(keepModal(), "", "2つ選ぶと窓が閉じる");
  T.eq(game.hand.length, 7, "5枚引いて、2枚を加える");
  T.eq(game.hand.slice(5).map(h => h.id).join(","), "9003,9004", "持ち越した石は、選んだ順に最後に入る");
  T.eq(game.keepN, 0, "持ち越せる枚数は0に戻る");
});
test("先送り石：2つ使っても、1つ選んで「これ以上持ち越さない」を押せば1枚だけ持ち越す", () => {
  setupKeep(KEEP_CARDS);
  keepPick(9003);
  [...$("#modal").querySelectorAll(".mbtns button")].find(b => b.textContent === "これ以上持ち越さない").click();
  T.eq(game.hand.length, 6, "5枚引いて、1枚を加える");
  T.eq(game.hand[5].id, 9003, "選んだ石だけ持ち越す");
  T.ok(game.discard.some(h => h.id === 9004), "選ばなかった石は捨て札へ");
});
test("先送り石：1つだけ使ったときは、1つ選ぶと窓が閉じる（前と同じ）", () => {
  setupKeep(["sakiokuri", "normal", "normal", "niko", "sanren"]);
  T.ok(keepModal().includes("あと1枚"), "選ぶ窓が出る（あと1枚）");
  keepPick(9003);
  T.eq(keepModal(), "", "1つ選ぶと窓が閉じる");
  T.eq(game.hand.length, 6, "5枚引いて、1枚を加える");
});
function setupSouji(draw, discard) {
  T.setup({ hand: ["souji", "normal"] });
  game.draw = draw.map((key, i) => ({ id: 8000 + i, key })); game.discard = discard.map((key, i) => ({ id: 8100 + i, key })); game.exile = [];
  return T.play("2,2");
}
test("掃除石：山に普通の石があれば、山から除外する", () => {
  const msg = setupSouji(["niko", "normal"], ["normal"]);
  T.eq(game.exile.map(c => c.id).join(","), "8001", "山の普通の石が除外される");
  T.ok(msg.includes("普通の石を1枚除外した。") && !msg.includes("手札の"), "文：普通の石を1枚除外した");
});
test("掃除石：山になければ、捨て札から除外する", () => {
  setupSouji(["niko"], ["niko", "normal"]);
  T.eq(game.exile.map(c => c.id).join(","), "8101", "捨て札の普通の石が除外される");
  T.ok(game.hand.some(h => h.id === 9001), "手札の普通の石は残る");
});
test("掃除石：山にも捨て札にもなければ、手札から除外する", () => {
  const msg = setupSouji(["niko"], ["niko"]);
  T.eq(game.exile.map(c => c.id).join(","), "9001", "手札の普通の石が除外される");
  T.ok(msg.includes("手札の普通の石を1枚除外した。"), "文：手札の普通の石を1枚除外した");
});

// ---- 石工の重ね置き（2026-12-18 にルールを変えたときに、作者の判断で足した） ----
// 重ね置きでは、置く点から自分の石の点が外れるので、T.orient ではなく形の点で向きを探す
const KAS = {
  ori(key, p, pts) {
    const r = Math.floor(T.pt(p) / game.n), c = T.pt(p) % game.n;
    for (let oi = 0; oi < 8; oi++) { const q = pointsFor(game.n, key, oi, r, c); if (q && pts.every(x => q.includes(T.pt(x)))) return oi; }
    return -1;
  },
  // 石工として動かす（試作のテストは軽業師で始まるので、終わったら戻す）
  mason(f) { const prev = run.chara; run.chara = CHARACTERS.find(c => c.key === "mason"); try { f(); } finally { run.chara = prev; } },
};
test("重ね置き：自分の石と重なる点を飛ばして置ける", () => KAS.mason(() => {
  T.setup({ cells: { "2,2": P }, hand: ["niko", "normal"], extra: { reserve: 1 } });
  pressGauge(); T.ok(game.kasane, "Q で重ね置きの状態になる");
  const oi = KAS.ori("niko", "2,1", ["2,1", "2,2"]); game.oi = oi;
  const pv = preview(T.pt("2,1"));
  T.eq(JSON.stringify(pv.pts), JSON.stringify([T.pt("2,1")]), "置くのは空いている点だけ");
  T.eq(JSON.stringify(pv.skip), JSON.stringify([T.pt("2,2")]), "自分の石の点は飛ばす");
  const msg = T.play("2,1", { oi });
  T.eq(T.at("2,1"), P, "空いている点に置かれる"); T.eq(T.at("2,2"), P, "重なった自分の石はそのまま");
  T.eq(game.reserve, 0, "気合を1つ使う"); T.ok(msg.includes("気合を1つ使って、重ね置きした。"), "置いたときの文");
}));
test("重ね置き：相手の石と重なると置けない", () => KAS.mason(() => {
  T.setup({ cells: { "2,2": C }, hand: ["niko"], extra: { reserve: 1 } });
  pressGauge(); game.oi = KAS.ori("niko", "2,1", ["2,1", "2,2"]);
  const pv = preview(T.pt("2,1"));
  T.ok(pv.bad && pv.bad.includes("相手の石と重なる"), "置けない理由が出る");
  T.play("2,1", { oi: game.oi }); T.eq(T.at("2,1"), EMPTY, "置かれない"); T.eq(game.reserve, 1, "気合は減らない");
}));
test("重ね置き：形の点がすべて自分の石と重なると置けない", () => KAS.mason(() => {
  T.setup({ cells: { "2,1": P, "2,2": P }, hand: ["niko"], extra: { reserve: 1 } });
  pressGauge(); game.oi = KAS.ori("niko", "2,1", ["2,1", "2,2"]);
  T.eq(preview(T.pt("2,1")).bad, "置ける点がない", "置けない理由が出る");
}));
test("重ね置き：盤からはみ出すようには置けない", () => KAS.mason(() => {
  T.setup({ hand: ["dango"], extra: { reserve: 1 } });
  pressGauge();
  // 右下の隅を押すと、団子（2×2）は盤からはみ出す
  const n = game.n, corner = `${n - 1},${n - 1}`;
  game.oi = 0; T.ok(!pointsFor(n, "dango", 0, n - 1, n - 1), "右下の隅からははみ出す");
  T.eq(preview(T.pt(corner)).bad, "盤からはみ出す", "置けない理由が出る");
}));
test("重ね置き：積み石・白黒の石・置かない石ではボタンが効かない", () => KAS.mason(() => {
  T.setup({ hand: ["tsumi", "oreo", "shirokuro", "ayumi"], extra: { reserve: 3 } });
  const want = ["積み石・散弾石は重ね置きできない", "白と黒の混ざった石は重ね置きできない", "白と黒の混ざった石は重ね置きできない", "置かない石は重ね置きできない"];
  want.forEach((w, i) => { game.sel = i; game.kasane = false; game.msg = ""; pressGauge(); T.eq(game.kasane, false, `${i + 1}枚目：重ね置きにならない`); T.eq(game.msg, w, `${i + 1}枚目：理由`); });
  T.eq(game.reserve, 3, "気合は減らない");
}));
test("重ね置き：重なった自分の石の効果（伸び石・蔓石・杭石）は残り続ける", () => KAS.mason(() => {
  T.setup({ cells: { "2,2": P, "3,1": P, "3,2": P }, hand: ["dango"], extra: { reserve: 1 },
    meta: { "2,2": { grow: { type: "nobi", dir: 1, tip: T.pt("2,2"), left: 4 } }, "3,1": { perm: true, label: "杭" }, "3,2": { grow: { type: "tsuru", tip: T.pt("3,2"), left: 4 } } } });
  pressGauge(); const oi = KAS.ori("dango", "2,1", ["2,1", "2,2", "3,1", "3,2"]); T.ok(oi >= 0, "団子の向き");
  T.play("2,1", { oi }); // 置いた手番の終わり（endPlayerTurn）まで進む
  T.eq(T.at("2,1"), P, "空いている点だけ置かれる");
  T.eq(T.meta("3,1").perm, true, "杭はそのまま");
  T.eq(T.at("2,3"), P, "伸び石は、この手番の終わりにいつもどおり伸びる"); T.eq(T.meta("2,2").grow.left, 3, "伸び石の回数は1つ減る（4 → 3）");
  T.ok(["4,2", "3,3"].some(q => T.at(q) === P), "蔓石も、この手番の終わりにいつもどおり伸びる"); T.eq(T.meta("3,2").grow.left, 3, "蔓石の回数は1つ減る（4 → 3）");
}));
test("積み石は、相手の石と重なる点を飛ばして置ける（積み石だけの特権）", () => {
  T.setup({ cells: { "2,2": C }, hand: ["tsumi"], extra: { tsumi: 1 } });
  const oi = KAS.ori("niko", "2,1", ["2,1", "2,2"]);
  T.play("2,1", { oi });
  T.eq(T.at("2,1"), P, "空いている点に置かれる"); T.eq(T.at("2,2"), C, "相手の石はそのまま");
});

// ---- 取った手は自殺手にならない（杭などで連の一部が残っても） ----
test("連の端の杭の隣を埋めて取る：置いた石に呼吸点がなくても打てる", () => {
  // (1,4)杭-(2,4) の連。最後の呼吸点 (0,4) の隣は、別の白 (0,3) と杭だけ
  T.setup({ cells: { "0,3": C, "1,3": P, "1,4": C, "2,3": P, "2,4": C, "3,4": P }, meta: { "1,4": { perm: true, label: "杭" } } });
  T.play("0,4");
  T.eq(T.at("2,4"), EMPTY, "杭以外は取られる");
  T.eq(T.at("1,4"), C, "杭は残る");
  T.eq(T.at("0,4"), P, "置いた石は残る");
});
test("鎧の連でも同じ：取った手は自殺手にならない", () => {
  T.setup({ cells: { "0,3": C, "1,3": P, "1,4": C, "2,3": P, "2,4": C, "3,4": P }, meta: { "1,4": { armor: true, label: "鎧" } } });
  T.play("0,4");
  T.eq(T.at("2,4"), EMPTY, "鎧以外は取られる");
  T.eq(T.at("0,4"), P, "置いた石は残る");
});
test("何も取れない手は自殺手のまま（杭だけの連の最後の呼吸点）", () => {
  T.setup({ cells: { "0,3": C, "1,3": P, "1,4": C, "2,4": P }, meta: { "1,4": { perm: true, label: "杭" } } });
  T.play("0,4");
  T.eq(T.at("0,4"), EMPTY, "置けない");
});

// ---- 歩石（同じ行か列へ動かす。3手に数えない） ----
test("歩石：同じ行の離れた空き点へ、間の石を越えて動かせる", () => {
  T.setup({ cells: { "2,0": P, "2,2": C, "0,0": C }, hand: ["ayumi", "normal"] });
  const before = game.actionsLeft, ct = game.cTurn;
  T.play("2,0"); T.play("2,4");
  T.eq(game.cTurn, ct, "CPUの手番を挟まない");
  T.eq(T.at("2,0"), EMPTY, "元の場所は空く"); T.eq(T.at("2,4"), P, "動かした先");
  T.eq(game.actionsLeft, before, "3手に数えない");
  T.eq(T.at("0,0"), C, "CPUは打たない（盤はそのまま）");
  T.eq(game.hand.length, 1, "続けて打てる（手札が残っている）");
});
test("歩石：斜めには動かせない", () => {
  T.setup({ cells: { "2,2": P }, hand: ["ayumi"] });
  T.play("2,2"); const m = T.play("3,3");
  T.eq(T.at("2,2"), P, "動かない"); T.ok(/同じ行か列/.test(m), "理由: " + m);
});
test("歩石：動かす石を選び直せる", () => {
  T.setup({ cells: { "1,1": P, "3,3": P }, hand: ["ayumi"] });
  T.play("1,1"); T.play("3,3"); T.play("0,3");
  T.eq(T.at("3,3"), EMPTY, "選び直した石が動く"); T.eq(T.at("0,3"), P, "動かした先"); T.eq(T.at("1,1"), P, "最初の石は残る");
});
test("伸び石：一番先の石が取られて相手の石が置かれても、飛び越えて伸びない", () => {
  // (2,0) の伸び石（右向き）。一番先 (2,1) が取られて、そこに白が置かれた
  T.setup({ cells: { "2,0": P, "2,1": C }, meta: { "2,0": { grow: { type: "nobi", dir: 1, tip: T.pt("2,1"), left: 3 } } } });
  endPlayerTurn();
  T.eq(T.at("2,2"), EMPTY, "白の向こうには伸びない");
  T.setup({ cells: { "2,0": P, "2,1": P }, meta: { "2,0": { grow: { type: "nobi", dir: 1, tip: T.pt("2,3"), left: 3 } } } });
  endPlayerTurn();
  T.eq(T.at("2,2"), P, "一番先が取られて空いたときは、つながっている先から伸びる");
});
