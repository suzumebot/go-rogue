// 石のテストの道具。ゲームの中（ui.jsのブロックの中）で動く。
// 座標は "行,列"（0から）。T.setup で盤を作り、T.play で手札の石を置き、T.eq などで確かめる。
const T = (() => {
  const n = () => game.n;
  const pt = s => { if (typeof s === "number") return s; const [r, c] = s.split(",").map(Number); return r * n() + c; };
  let fails = [];
  const api = {
    pt,
    // cells: { "2,2": C, "1,1": P }、meta: { "2,2": { perm: true, label: "杭" } }、extra: game に足す値
    setup({ cells = {}, meta = {}, cursed = [], hand = ["normal"], extra = {} } = {}) {
      game.board = newBoard(n()); game.meta = new Map(); game.history = new Set();
      game.pending = []; game.noEntry = new Set(); game.skipCpu = 0; game.banNext = new Set(); game.cpuTurnBan = null;
      for (const [k, v] of Object.entries(cells)) game.board.cells[pt(k)] = v;
      for (const [k, r] of Object.entries(meta)) game.meta.set(pt(k), { seq: 0, ...r });
      if (cursed.length) game.board.cursed = new Set(cursed.map(pt));
      game.history.add(boardKey(game.board));
      game.hand = hand.map((key, i) => ({ id: 9000 + i, key }));
      Object.assign(game, { sel: 0, single: false, oi: 0, actionsLeft: 3, busy: false, over: false, rendan: false,
        moveFrom: -1, keepN: 0, kept: [], msg: "", nerfNext: false, hijack: false, sealed: false, range3: null, range3V: null, blocked3: false }, extra);
    },
    // 手札の i 番目（既定0）の石を p に置く。oi は回転の向き
    play(p, { i = 0, oi } = {}) {
      game.busy = false; game.sel = i; if (oi !== undefined) game.oi = oi;
      game.cursor = pt(p); playerPlace();
      return game.msg;
    },
    // 置く形が pts をすべて含む向きを探す
    orient(p, pts) {
      for (let oi = 0; oi < 8; oi++) { game.oi = oi; const pv = preview(pt(p)); if (pv && pv.pts && pts.every(q => pv.pts.includes(pt(q)))) return oi; }
      return -1;
    },
    at: p => game.board.cells[pt(p)],
    meta: p => game.meta.get(pt(p)),
    eq(actual, expected, what) { if (actual !== expected) fails.push(`${what}: ${JSON.stringify(actual)}（期待 ${JSON.stringify(expected)}）`); },
    ok(cond, what) { if (!cond) fails.push(what); },
    _take() { const f = fails; fails = []; return f; },
  };
  return api;
})();
const CASES = [];
const test = (name, run) => CASES.push({ name, run });
