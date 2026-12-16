// 試作の画面の中（ui.js のブロックの中）で動かす。gen_match.py から使う。
// 乱数で局面と手札を作り、プレイヤーの手（置く・パス・持ち替え・策・1つだけ・仕切り直し・先送り）を続けて打ち、
// 打つ前と、手ごとのあとの状態を書き出す。C# 版（Tools/LogicTests）が同じ状態になるかを確かめるための「答え」。
const GEN = (() => {
  let s0 = 20261207;
  const rnd = () => { // mulberry32（問題を作る乱数。ゲームの乱数 rng とは別）
    s0 |= 0; s0 = (s0 + 0x6d2b79f5) | 0;
    let t = Math.imul(s0 ^ (s0 >>> 15), 1 | s0);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  const ri = k => Math.floor(rnd() * k);
  const rp = a => a[ri(a.length)];
  const sorted = s => [...s].sort((a, b) => a - b);
  const KEYS = Object.keys(CARDS);
  const SHAPE_KEYS = Object.keys(SHAPES);

  const recOut = r => {
    const o = {};
    for (const f of ["perm", "kusabi", "armor", "konjo", "shield", "doll", "seed", "bomb", "kekkai", "dodai", "fake", "armorBroken"]) if (r[f]) o[f] = true;
    if (r.trap) o.trap = r.trap;
    if (r.label) o.label = r.label;
    if (r.seq) o.seq = r.seq;
    if (r.konjoUntil) o.konjoUntil = r.konjoUntil;
    if (r.shieldUntil) o.shieldUntil = r.shieldUntil;
    if (r.timer) o.timer = [r.timer.type, r.timer.placed || 0, r.timer.times || 0];
    if (r.grow) o.grow = [r.grow.type, r.grow.dir || 0, r.grow.tip, r.grow.left];
    if (r.cgrow) o.cgrow = [r.cgrow.type, r.cgrow.at || 0, r.cgrow.next || 0, r.cgrow.left || 0];
    return o;
  };
  const cardOut = c => `${c.id}:${c.key}${c.plus ? "+" : ""}`;
  const rangeOut = R => (R ? [R.r0, R.c0, R.h, R.w] : null);
  const dump = () => ({
    n: game.n, board: game.board.cells.join(""), cursed: game.board.cursed ? sorted(game.board.cursed) : [],
    meta: [...game.meta.entries()].map(([p, r]) => [p, recOut(r)]),
    history: [...game.history].sort(),
    pending: game.pending.map(s => [s.p, s.at, s.rsv ? 1 : 0]),
    noEntry: sorted(game.noEntry), banNext: sorted(game.banNext), pBanNext: game.pBanNext ? sorted(game.pBanNext) : null,
    pBanPattern: game.pBanPattern == null ? -1 : game.pBanPattern, skipCpu: game.skipCpu,
    hand: game.hand.map(cardOut), draw: game.draw.map(cardOut), discard: game.discard.map(cardOut), exile: game.exile.map(cardOut),
    reserve: game.reserve, reserveStep: game.reserveStep, actionsLeft: game.actionsLeft, pTurn: game.pTurn, cTurn: game.cTurn,
    tsumi: game.tsumi, seqN: game.seqN, rendan: game.rendan || "",
    fujiExtra: !!game.fujiExtra, keepN: game.keepN || 0, kept: (game.kept || []).map(c => c.id), hayauchiCont: !!game.hayauchiCont, extraTurn: !!game.extraTurn, handPending: !!game.handPending,
    nerfNext: !!game.nerfNext, hijack: !!game.hijack, sealed: !!game.sealed, noRoom3: !!game.noRoom3, mimicKey: game.mimicKey || "",
    range3: rangeOut(game.range3), range3V: rangeOut(game.range3V), blocked3: !!game.blocked3,
    lastP: game.lastPts[1] || [], lastC: game.lastPts[2] || [],
    msg: game.msg || "", moveFrom: game.moveFrom, sel: game.sel, oi: game.oi, single: !!game.single, cursor: game.cursor,
    uses: Object.entries(game.uses).map(([k, v]) => [+k, v]).sort((a, b) => a[0] - b[0]),
    // プレイ記録の数（2026-12-16 から。③を封じた回数・パス・貯めるものを使った回数・使った石）
    logSealed: game.log.sealed, logPasses: game.log.passes, logResUsed: game.log.res_used,
    logUsed: Object.entries(game.log.used).sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0)),
    passCount: game.passCount, passed: !!game.playerPassedCounted, idle: game.idle || 0, moves: game.moves,
    over: !!game.over, busy: !!game.busy, keepModal: keepModalOpen(), inkyoNote: game.inkyoNote || "",
    slot: game.slot, patIdx: game.patIdx, phase2: !!game.phase2,
    last: game.last ? [game.last.color, ...game.last.pts] : null, patCount: game.patCount || 0, orderPos: game.orderPos || 0, cpuLastKey: game.cpuLastKey || "",
    marks: game.marks ? [game.marks.captured || [], game.marks.lost || []] : null,
    text: texts(),
  });
  // 画面に出す説明の文（2026-12-10 に足した。作者の判断：グループ1で移した説明の文を、試作と同じになるか確かめる）
  // 文を作る関数（pointDesc・cardDesc・cpuSlotDesc・descLine）はそのまま呼ぶ。
  // ①②③の欄の文字・札の補足と「置けない」・置く前の予告の文は、試作では画面を描く renderGame の中で作っているので、
  // renderGame で描いてから画面の文字を読む。失敗したところは null（C# 側は比べない）
  const T = f => { try { const v = f(); return v === undefined ? "" : v; } catch (e) { return null; } };
  const nbsp = s => s.replace(/\u00a0/g, " ").trim();
  // 手札が動く演出と、説明の文字の大きさ合わせは、画面の見た目だけのもの。何度も描くと遅いので、ここでは止めておく
  animateHand = () => {}; fitDesc = () => {};
  function texts() {
    const n = game.n, nn = n * n, out = [];
    game.descNote = ""; // 押した点の説明など、画面だけの状態は消しておく
    out.push(["desc", T(descLine)]);
    for (let p = 0; p < nn; p++) { const d = T(() => pointDesc(p)); if (d !== "") out.push(["pt", p, d]); }
    game.hand.forEach((c, i) => out.push(["card", i, T(() => cardDesc(c, i === game.sel))]));
    for (let i = 0; i < 3; i++) out.push(["slot", i, T(() => cpuSlotDesc(i))]);
    const msg = game.msg, cursor = game.cursor;
    const read = () => {
      game.msg = ""; renderGame();
      return {
        notes: [...document.querySelectorAll("#g-cpu .chip")].map(el => { const em = el.querySelector("em"); return em ? nbsp(em.textContent) : ""; }),
        cards: [...document.querySelectorAll("#g-hand .card")].map(el => [
          [...el.querySelectorAll("b small")].map(x => x.textContent).join(""),
          [...el.querySelectorAll(":scope > small")].map(x => x.textContent).join(""),
        ]),
        info: document.querySelector("#g-msg .mstat").textContent,
        // 貯めるものの目盛り（2026-12-14 に足した。作者の判断）: 名前の略と、<i> の印を ●（貯まった）・◐（半分）・○（空）に読み替える
        res: (() => {
          const el = document.querySelector("#g-hand .hinfo .rsv");
          if (!el) return null;
          const dots = [...el.querySelectorAll("i")].map(i => i.classList.contains("on") ? "●" : i.classList.contains("on1") ? "◐" : "○").join("");
          return el.textContent.trim() + " " + dots;
        })(),
      };
    };
    const r0 = T(read);
    if (r0) {
      r0.notes.forEach((t, i) => out.push(["note", i, t]));
      r0.cards.forEach(([sub, block], i) => out.push(["sub", i, sub, block]));
      out.push(["res", 0, r0.res]);
    }
    // 置く前の予告：今のカーソルと、盤の6か所（手数でずらす）
    if (!game.busy && !game.over && ((game.sel >= 0 && game.hand[game.sel]) || game.rendan)) {
      const qs = [];
      if (cursor >= 0) qs.push(cursor);
      for (let k = 0; k < 6; k++) { const q = (Math.floor((k * nn) / 6) + game.moves) % nn; if (!qs.includes(q)) qs.push(q); }
      for (const q of qs) { game.cursor = q; const r = T(read); out.push(["pv", q, r ? r.info : null]); }
    }
    game.msg = msg; game.cursor = cursor;
    T(() => { renderGame(); });
    return out;
  }
  const modalEl = () => document.querySelector("#modal");
  const keepModalOpen = () => !modalEl().hidden && modalEl().innerHTML.includes("先送り石");

  let nextId = 1;
  const card = () => ({ id: nextId++, key: rp(KEYS), ...(rnd() < 0.15 ? { plus: true } : {}) });
  const randRecP = () => {
    const k = ri(16), t = game.pTurn;
    const r = [
      { perm: true, label: "杭" }, { perm: true, kusabi: true, label: "楔" }, { armor: true, label: "鎧" },
      { konjo: true, konjoUntil: Math.max(1, t + ri(2)), label: "根" }, { shield: true, shieldUntil: Math.max(1, t + ri(2)) }, { doll: true, label: "身" },
      { seed: true, label: "復" }, { trap: rp(["wana", "jirai", "noroi", "hofuku"]), label: "罠" }, { kekkai: true, label: "聖" },
      { dodai: true, label: "土" }, { timer: { type: "tanemaki", placed: t - ri(3) } }, { timer: { type: "bunretsu", placed: t - ri(6), times: ri(3) } },
      { grow: { type: "nobi", dir: ri(4), tip: -1, left: 1 + ri(4) } }, { grow: { type: "tsuru", tip: -1, left: 1 + ri(4) } },
      { perm: true, label: "柱" }, { armor: true, label: "X" },
    ][k];
    r.seq = ri(20);
    return r;
  };
  const randRecC = () => {
    const k = ri(6);
    const r = [{ perm: true, label: "杭" }, { bomb: true, label: "爆" }, { fake: true, label: "偽" }, { cgrow: { type: "tane", at: game.cTurn + ri(3) }, label: "種" },
      { cgrow: { type: "bun", next: game.cTurn + ri(3), left: 1 + ri(3) }, label: "分" }, { label: "" }][k];
    r.seq = 0;
    return r;
  };

  // 乱数の局面を作る（試作の startBattle と同じ形の game を書き換える）
  function scenario() {
    modalEl().hidden = true; // 前の局面の先送り石の選択などを閉じる
    const n = rp([5, 5, 7, 9]);
    const chara = rp(["mason", "acro", "tact"]);
    run.chara = CHARACTERS.find(c => c.key === chara);
    run.diff = ri(3);
    const cpuKey = rp(Object.keys(CPUS)), cpu = CPUS[cpuKey];
    Object.assign(game, { cpuKey, cpu, n, komi: cpu.komi });
    const b = newBoard(n);
    const dens = rnd() * 0.6;
    for (let p = 0; p < n * n; p++) if (rnd() < dens) b.cells[p] = 1 + ri(2);
    game.board = b;
    game.pTurn = ri(6); game.cTurn = ri(6);
    game.meta = new Map();
    for (let p = 0; p < n * n; p++) {
      if (!b.cells[p] || rnd() > 0.3) continue;
      const r = b.cells[p] === P ? randRecP() : randRecC();
      if (r.grow) r.grow.tip = p;
      game.meta.set(p, r);
    }
    if (rnd() < 0.2) { const cs = new Set(); for (let i = 0; i < 3; i++) { const q = ri(n * n); if (!b.cells[q]) cs.add(q); } if (cs.size) b.cursed = cs; }
    game.history = new Set([boardKey(b)]);
    if (rnd() < 0.3) { const b2 = cloneBoard(b); const q = ri(n * n); b2.cells[q] = b2.cells[q] ? 0 : 1; game.history.add(boardKey(b2)); }
    game.pending = [];
    for (let i = 0; i < ri(3); i++) game.pending.push({ p: ri(n * n), at: game.pTurn + ri(2), ...(rnd() < 0.5 ? { rsv: true } : {}) });
    game.noEntry = new Set(rnd() < 0.3 ? [ri(n * n)] : []);
    game.banNext = new Set(rnd() < 0.3 ? [ri(n * n), ri(n * n)] : []);
    game.pBanNext = rnd() < 0.2 ? new Set([ri(n * n), ri(n * n)]) : null;
    game.pBanPattern = rnd() < 0.15 ? ri(n * n) : null;
    game.skipCpu = ri(2);
    game.hand = Array.from({ length: 1 + ri(7) }, card);
    game.draw = Array.from({ length: ri(8) }, card);
    game.discard = Array.from({ length: ri(6) }, card);
    game.exile = [];
    Object.assign(game, {
      reserve: ri(4), reserveStep: ri(2), actionsLeft: 1 + ri(3), tsumi: ri(4), seqN: 20 + ri(5), rendan: false,
      fujiExtra: false, keepN: rnd() < 0.2 ? 1 + (rnd() < 0.3 ? 1 : 0) : 0, kept: [], hayauchiCont: false, extraTurn: rnd() < 0.1, handPending: false,
      nerfNext: rnd() < 0.2, hijack: rnd() < 0.1, sealed: rnd() < 0.1, noRoom3: rnd() < 0.1, phase2: !!cpu.phase2 && rnd() < 0.4,
      moveFrom: -1, sel: -1, oi: 0, single: false, cursor: -1, uses: {}, passCount: 0, playerPassedCounted: false, idle: ri(3), moves: ri(10),
      over: false, busy: false, msg: "", inkyoNote: "", fullNote: "", slot: ri(3), cpuLastKey: rnd() < 0.5 ? rp(SHAPE_KEYS) : null,
      lastPts: { 1: [], 2: [] }, last: null, marks: null, cpuTurnBan: null,
      log: { start: Date.now(), hp_before: 0, sealed: 0, passes: 0, res_used: 0, used: {} }, // プレイ記録の数は0から（C# 版も0から）
    });
    const md = game.phase2 ? cpu.phase2 : cpu;
    game.patIdx = ri(md.patterns.length);
    game.patCount = 1 + ri(4); game.orderPos = ri(3);
    if (rnd() < 0.3) game.last = { color: 1 + ri(2), pts: [ri(n * n)] };
    game.mimicKey = cpu.trait === "mimic" && rnd() < 0.5 ? rp(SHAPE_KEYS) : null;
    for (const c of [1, 2]) for (let p = 0; p < n * n; p++) if (b.cells[p] === c && rnd() < 0.1) game.lastPts[c].push(p);
    game.range3 = null; game.range3V = null;
    if (rnd() < 0.7) {
      const s3 = slot3();
      setRange3(computeRange(b, { ...s3, force: true }, game.lastPts, makeRng(1 + ri(1e6))) || (rnd() < 0.5 ? { r0: ri(n) - 1, c0: ri(n) - 1, h: 3, w: 3 } : null));
    }
    // ③が範囲を予告する石（特殊な形か、効果つきの普通の石）なのに範囲がないときは、実際の対局と同じく「置き場所なし」にする
    // （試作の newPattern は、範囲が決められないと必ず noRoom3 を付ける。2026-12-10 に直した。
    //   前は、範囲がなく noRoom3 もない、実際には起きない局面を作っていて、③の欄が「残りnull通り」になっていた）
    if (!game.range3 && !game.sealed && !game.noRoom3) { const s3 = slot3(); if (s3.s !== "normal" || s3.force) game.noRoom3 = true; }
    game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
    const seed = 1 + ri(2e9);
    rng = makeRng(seed);
    return { chara, cpuKey, seed, cpuLastKey: game.cpuLastKey || "", komi: game.komi, diff: run.diff };
  }

  // 1手を選んで打つ。打った手の記録を返す（打つ手がなければ null）
  function act() {
    const n = game.n;
    if (keepModalOpen()) {
      const btns = [...modalEl().querySelectorAll("[data-id]")];
      if (btns.length && rnd() < 0.7) { const b = rp(btns); const id = +b.dataset.id; b.click(); return { t: "keep", id }; }
      [...modalEl().querySelectorAll(".mbtns button")].find(x => x.textContent.includes("持ち越さない")).click();
      return { t: "keep", id: -1 };
    }
    modalEl().hidden = true;
    if (game.over) return null;
    // CPU の番（プレイヤーの手のあと）。ときどき、いきなり CPU の番から始める
    if (game.busy || rnd() < 0.1) { cpuTurn(); return { t: "cpu" }; }
    const k = rnd();
    const i = game.hand.length ? ri(game.hand.length) : -1;
    if (k < 0.08 && i >= 0) { game.busy = false; game.sel = i; playerPass(); return { t: "pass", i }; }
    if (k < 0.16) {
      game.busy = false;
      if (run.chara.key === "tact") {
        const d = ri(4); toggleSingle();
        const btn = modalEl().querySelector(`[data-d="${d}"]`);
        if (btn && !btn.disabled && !modalEl().hidden) btn.click();
        modalEl().hidden = true;
        return { t: "saku", d };
      }
      if (i < 0) return null;
      game.sel = i; toggleSingle();
      return { t: run.chara.key === "acro" ? "swap" : "single", i };
    }
    if (k < 0.2) {
      const ki = game.hand.findIndex(h => CARDS[h.key].action === "kumotsu");
      if (ki >= 0 && !game.rendan) {
        game.busy = false; game.sel = ki; useKumotsu();
        const btns = [...modalEl().querySelectorAll("[data-id]")];
        if (btns.length) { const b = rp(btns); const id = +b.dataset.id; b.click(); return { t: "kumotsu", i: ki, id }; }
        modalEl().hidden = true;
        return { t: "kumotsu", i: ki, id: -1 };
      }
    }
    // 置く：置ける点を少し探す
    const oi = ri(8);
    const si = game.rendan ? -1 : (game.moveFrom >= 0 && game.sel >= 0 ? game.sel : i);
    if (si < 0 && !game.rendan) return null;
    let p = ri(n * n);
    game.busy = false; game.sel = si; game.oi = oi;
    for (let tries = 0; tries < 15; tries++) {
      const q = ri(n * n); game.cursor = q;
      const pv = preview(q);
      if (pv && !pv.bad) { p = q; break; }
    }
    game.cursor = p; playerPlace();
    return { t: "play", i: si, oi, p };
  }

  function make(count) {
    const out = [];
    for (let k = 0; k < count; k++) {
      const init = scenario();
      const before = dump();
      const steps = [];
      const nAct = 1 + ri(8);
      for (let j = 0; j < nAct; j++) {
        let a;
        try { a = act(); } catch (e) { a = { t: "error", e: String(e) }; }
        if (!a) break;
        steps.push({ a, after: dump() });
        if (a.t === "error") break;
      }
      steps.forEach(s => (s.rng = undefined));
      out.push({ init, before, steps, rngAfter: rng() });
    }
    return out;
  }
  return { make };
})();
