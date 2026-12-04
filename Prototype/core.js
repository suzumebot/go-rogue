// ===== 囲碁ローグライト 試作：ルールとCPU（DOMを使わない部分） =====
const EMPTY = 0, P = 1, C = 2; // P: プレイヤー（黒・先手）, C: CPU（白）

// ---- 石の形 ----
const SHAPES = {
  normal: ["x"],
  niko: ["xx"],
  tobi: ["x.x"],
  keima: ["x..", "..x"],
  sanren: ["xxx"],
  L: ["x.", "x.", "xx"],
  T: ["xxx", ".x."],
  S: [".xx", "xx."],
  dango: ["xx", "xx"],
  juji: [".x.", "x.x", ".x."],
  kuchi: ["xxx", "x.x", "xxx"],
  naname: ["x..", ".x.", "..x"],
  kyushi: ["xxx", "xxx", "xxx"],
  ishigaki: ["xxx", "xxx"],
  onaname: ["x..", "...", "..x"],
  taisho: ["x..", "...", "..x"], // 対称石: 表示用の形。置く点は pointsFor で天元の反対側を足す
};
const SHAPE_NAME = {
  normal: "普通", niko: "二子石", tobi: "一間トビ石", keima: "桂馬石", sanren: "三連石",
  L: "L石", T: "T石", S: "S石", dango: "団子石", juji: "十字石", kuchi: "口石", naname: "斜め三子",
  kyushi: "九子石", ishigaki: "石垣石", taisho: "対称石", onaname: "大斜め石",
};

function shapeCells(rows) {
  const out = [];
  rows.forEach((row, r) => [...row].forEach((ch, c) => { if (ch === "x") out.push([r, c]); }));
  return out;
}
function normCells(cells) {
  const mr = Math.min(...cells.map(p => p[0])), mc = Math.min(...cells.map(p => p[1]));
  return cells.map(([r, c]) => [r - mr, c - mc]).sort((a, b) => a[0] - b[0] || a[1] - b[1]);
}
// 8通りの向き（0〜3: 回転、4〜7: 反転してから回転）。押した点が形の枠の真ん中になる。
const ORIENT_CACHE = {};
function orients(key) {
  if (ORIENT_CACHE[key]) return ORIENT_CACHE[key];
  const base = shapeCells(SHAPES[key]);
  const list = [];
  for (let m = 0; m < 2; m++) {
    let cur = m ? base.map(([r, c]) => [r, -c]) : base;
    for (let k = 0; k < 4; k++) {
      const cells = normCells(cur);
      const h = Math.max(...cells.map(p => p[0])) + 1, w = Math.max(...cells.map(p => p[1])) + 1;
      list.push({ cells, h, w, ar: Math.floor((h - 1) / 2), ac: Math.floor((w - 1) / 2), sig: JSON.stringify(cells) });
      cur = cur.map(([r, c]) => [c, -r]);
    }
  }
  const seen = new Set();
  const unique = list.filter(o => !seen.has(o.sig) && seen.add(o.sig));
  return (ORIENT_CACHE[key] = { all: list, unique });
}

// ---- 盤 ----
function newBoard(n) { return { n, cells: new Int8Array(n * n) }; }
function cloneBoard(b) { const nb = { n: b.n, cells: b.cells.slice() }; if (b.cursed) nb.cursed = b.cursed; return nb; }
function boardKey(b) { return b.cells.join(""); }
function nbrs(n, p) {
  const r = Math.floor(p / n), c = p % n, out = [];
  if (r > 0) out.push(p - n);
  if (r < n - 1) out.push(p + n);
  if (c > 0) out.push(p - 1);
  if (c < n - 1) out.push(p + 1);
  return out;
}
function group(b, p) {
  const color = b.cells[p], stones = [p], seen = new Set([p]), libs = new Set();
  for (let i = 0; i < stones.length; i++) {
    for (const q of nbrs(b.n, stones[i])) {
      const v = b.cells[q];
      if (v === EMPTY) libs.add(q);
      else if (v === color && !seen.has(q)) { seen.add(q); stones.push(q); }
    }
  }
  return { stones, libs: libs.size };
}
// 置く点の一覧（盤の外なら null）
function pointsFor(n, key, oi, r, c) {
  if (key === "taisho") {
    // 押した点と、天元を挟んだ反対側の点（天元なら1つだけ）
    if (r < 0 || r >= n || c < 0 || c >= n) return null;
    const p = r * n + c, q = n * n - 1 - p;
    return p === q ? [p] : [p, q];
  }
  const o = orients(key).all[oi];
  const pts = [];
  for (const [dr, dc] of o.cells) {
    const rr = r + dr - o.ar, cc = c + dc - o.ac;
    if (rr < 0 || rr >= n || cc < 0 || cc >= n) return null;
    pts.push(rr * n + cc);
  }
  return pts;
}
// ---- 石ごとの状態（取られない石、自動で増える石など） ----
// meta: Map(点 → 記録)。記録の項目:
//   perm 取られない（杭石・楔石・大黒柱）、kusabi 終局時に消える、armor 1回だけ守る（鎧石）、
//   konjo 期限つきで守る（根性石。期限は konjoUntil）、shield 期限つきで守る（盾石。期限は shieldUntil）、
//   doll 身代わり人形、seed 復活石、grow 伸び石・蔓石、timer 種まき石・分裂石、label 盤上の印
function isGuarded(rec) { return !!(rec && (rec.perm || rec.konjo || rec.shield)); }
// 呼吸点のなくなった連を取る。取られた点を返す（守られている石は残る）
function removeGroup(nb, stones, meta, events) {
  if (meta) {
    const doll = stones.find(s => meta.get(s) && meta.get(s).doll);
    // ほかに取られる石があるときだけ身代わりになる（ほかの石がすべて守られていれば人形も残る）
    if (doll !== undefined && stones.length > 1 && stones.some(s => s !== doll && !isGuarded(meta.get(s)))) {
      // 身代わり人形だけが取られ、ほかの石は残る（人形の点が空くので呼吸点ができる）
      nb.cells[doll] = EMPTY; meta.delete(doll);
      events.push({ type: "doll", p: doll });
      return [doll];
    }
  }
  const removed = [];
  for (const s of stones) {
    const rec = meta && meta.get(s);
    if (isGuarded(rec)) { events.push({ type: "guard", p: s }); continue; }
    if (rec && rec.armor) { meta.set(s, { ...rec, armor: false, label: rec.label === "鎧" ? "" : rec.label }); events.push({ type: "armor", p: s }); continue; }
    removed.push(s);
  }
  for (const s of removed) {
    const rec = meta && meta.get(s);
    if (rec && rec.seed) events.push({ type: "seed", p: s });
    if (rec && rec.trap) events.push({ type: "trap", kind: rec.trap, p: s });
    if (rec && rec.bomb) events.push({ type: "bomb", p: s });
    if (meta) meta.delete(s);
    nb.cells[s] = EMPTY;
  }
  return removed;
}
// 石をまとめて置く: 相手の連を先に取り、次に呼吸点のない自分の連を取る。meta があれば取られない石を考える
function placeStones(b, color, pts, meta0) {
  const nb = cloneBoard(b), opp = 3 - color, captured = [], lost = [], events = [];
  const meta = meta0 ? new Map(meta0) : null;
  for (const p of pts) nb.cells[p] = color;
  const done = new Set();
  // 石を取った連のうち、守られて残った石（杭・鎧・根性・盾、人形が身代わりになった残り）
  const fought = new Set();
  for (const p of pts) for (const q of nbrs(nb.n, p)) {
    if (nb.cells[q] === opp && !done.has(q)) {
      const g = group(nb, q);
      g.stones.forEach(s => done.add(s));
      if (g.libs === 0) {
        const removed = removeGroup(nb, g.stones, meta, events);
        captured.push(...removed);
        if (removed.length) g.stones.forEach(s => { if (nb.cells[s] === opp) fought.add(s); });
      }
    }
  }
  const done2 = new Set();
  for (const p of pts) {
    if (nb.cells[p] !== color || done2.has(p)) continue;
    const g = group(nb, p);
    g.stones.forEach(s => done2.add(s));
    // 相手の石を取った連は自殺手にならない（取った連の残りの石に接していれば、呼吸点がなくても残る）
    if (g.libs === 0 && !g.stones.some(s => nbrs(nb.n, s).some(q => fought.has(q)))) lost.push(...removeGroup(nb, g.stones, meta, events));
  }
  return { board: nb, captured, lost, meta, events };
}
// 盤を書き換えてから取りを判定する（オセロ・寝返り・入れ替えなど）。
// mutate(nb, meta) は盤を書き換え、変わった点の一覧を返す。変わった点とその周りについて、相手の連 → 自分の連の順に取る
function mutateAndResolve(b, color, mutate, meta0) {
  const nb = cloneBoard(b), opp = 3 - color, captured = [], lost = [], events = [];
  const meta = meta0 ? new Map(meta0) : null;
  const touched = mutate(nb, meta) || [];
  const done = new Set();
  for (const t of touched) for (const q of [t, ...nbrs(nb.n, t)]) {
    if (nb.cells[q] === opp && !done.has(q)) {
      const g = group(nb, q);
      g.stones.forEach(s => done.add(s));
      if (g.libs === 0) captured.push(...removeGroup(nb, g.stones, meta, events));
    }
  }
  // 自分の連も、変わった点とその周りを調べる（相手の色で置いた石が、自分の連の最後の呼吸点をふさぐことがある）
  const done2 = new Set();
  for (const t of touched) for (const q of [t, ...nbrs(nb.n, t)]) {
    if (nb.cells[q] !== color || done2.has(q)) continue;
    const g = group(nb, q);
    g.stones.forEach(s => done2.add(s));
    if (g.libs === 0) lost.push(...removeGroup(nb, g.stones, meta, events));
  }
  return { board: nb, captured, lost, meta, events };
}
// 守りが切れた石などについて、その点の連に呼吸点がなければ取る
function captureIfDead(b, meta, p) {
  const nb = cloneBoard(b), m = new Map(meta), events = [];
  if (nb.cells[p] === EMPTY) return { board: nb, meta: m, removed: [], events };
  const g = group(nb, p);
  const removed = g.libs === 0 ? removeGroup(nb, g.stones, m, events) : [];
  return { board: nb, meta: m, removed, events };
}
function allEmpty(b, pts) { return pts.every(p => b.cells[p] === EMPTY); }

// 地の計算（盤上の石はすべて生き。片方の色だけに囲まれた空き点がその色の地）
function areaScore(b) {
  const n = b.n, owner = new Int8Array(n * n), seen = new Uint8Array(n * n);
  let sp = 0, sc = 0;
  const cursed = b.cursed;
  for (let p = 0; p < n * n; p++) {
    const v = b.cells[p];
    if (v === P) { sp++; owner[p] = P; }
    else if (v === C) { sc++; owner[p] = C; }
    else if (cursed && cursed.has(p)) { sp++; owner[p] = P; seen[p] = 1; } // 呪われた点はプレイヤーの地
  }
  for (let p = 0; p < n * n; p++) {
    if (b.cells[p] !== EMPTY || seen[p]) continue;
    const region = [p]; seen[p] = 1; let touch = 0;
    for (let i = 0; i < region.length; i++) for (const q of nbrs(n, region[i])) {
      const v = b.cells[q];
      if (v === EMPTY) { if (cursed && cursed.has(q)) touch |= P; else if (!seen[q]) { seen[q] = 1; region.push(q); } }
      else touch |= v;
    }
    if (touch === P || touch === C) {
      region.forEach(q => (owner[q] = touch));
      if (touch === P) sp += region.length; else sc += region.length;
    }
  }
  return { p: sp, c: sc, owner };
}
// 自分の眼（上下左右がすべて自分の石か盤の端の空き点）
function isOwnEye(b, p, color) {
  return b.cells[p] === EMPTY && nbrs(b.n, p).every(q => b.cells[q] === color);
}

// ---- 狙う範囲 ----
function defaultSize(n) { return n <= 5 ? 3 : 5; }
function rangeEmpty(b, R) {
  let k = 0;
  for (let r = R.r0; r < R.r0 + R.h; r++) for (let c = R.c0; c < R.c0 + R.w; c++) if (b.cells[r * b.n + c] === EMPTY) k++;
  return k;
}
function inRange(n, R, p) {
  if (!R) return true;
  const r = Math.floor(p / n), c = p % n;
  return r >= R.r0 && r < R.r0 + R.h && c >= R.c0 && c < R.c0 + R.w;
}
// slot: { s: 形, r: 種類, h, w }。lastPts: 色ごとの最後に置いた点。
// 範囲の置き場所の候補（「中」「全」は1つ）
function rangeCandidates(b, slot, lastPts) {
  const n = b.n;
  if (slot.s === "normal" && !slot.force) return [null];
  if (slot.r === "全") return [{ r0: 0, c0: 0, h: n, w: n }];
  const h = Math.min(n, slot.h || defaultSize(n)), w = Math.min(n, slot.w || defaultSize(n));
  let type = slot.r;
  const base = type === "自" ? lastPts[C] : type === "相" ? lastPts[P] : null;
  if ((type === "自" || type === "相") && (!base || base.length === 0)) type = "中";
  if (type === "中") return [{ r0: Math.floor((n - h) / 2), c0: Math.floor((n - w) / 2), h, w }];
  if (type === "乱") {
    // 盤のどこか: すべての位置（縦横を入れ替えた向きも）
    const out = [];
    const sizes = h === w ? [[h, w]] : [[h, w], [w, h]];
    for (const [hh, ww] of sizes) for (let r0 = 0; r0 <= n - hh; r0++) for (let c0 = 0; c0 <= n - ww; c0++) out.push({ r0, c0, h: hh, w: ww });
    return out;
  }
  if (type === "隅") return [[0, 0], [0, n - w], [n - h, 0], [n - h, n - w]].map(([r0, c0]) => ({ r0, c0, h, w }));
  const near = new Set();
  for (const p of base) {
    const pr = Math.floor(p / n), pc = p % n;
    for (let dr = -1; dr <= 1; dr++) for (let dc = -1; dc <= 1; dc++) {
      if (!dr && !dc) continue;
      const rr = pr + dr, cc = pc + dc;
      if (rr >= 0 && rr < n && cc >= 0 && cc < n) near.add(rr * n + cc);
    }
  }
  const br = base.reduce((s, p) => s + Math.floor(p / n), 0) / base.length;
  const bc = base.reduce((s, p) => s + (p % n), 0) / base.length;
  const cands = [];
  for (let r0 = 0; r0 <= n - h; r0++) for (let c0 = 0; c0 <= n - w; c0++) {
    const R = { r0, c0, h, w };
    if ([...near].some(p => inRange(n, R, p))) {
      R.dist = Math.abs(r0 + (h - 1) / 2 - br) + Math.abs(c0 + (w - 1) / 2 - bc);
      cands.push(R);
    }
  }
  return cands;
}
// 予告する範囲（3手目）: 置き方が1つ以上ある位置だけを選ぶ。どこにも置けなければ null（そのラウンドは大技なし）
// ・自・相・隅: 候補のうち、置き方の数が一番多い位置。同じなら基準に近い位置、それも同じなら乱数
// ・中: 天元を中心にした位置。置けなければ、置ける位置のうち中央に一番近い位置
// ・全: 盤全体
function computeRange(b, slot, lastPts, rng) {
  const n = b.n;
  if (slot.s === "normal" && !slot.force) return null;
  const count = R => placementsIn(b, slot.s, R).filter(m => !m.pts.some(p => isOwnEye(b, p, C))).length;
  const strip = R => ({ r0: R.r0, c0: R.c0, h: R.h, w: R.w });
  let cands = rangeCandidates(b, slot, lastPts);
  if (slot.r === "乱") {
    // 置ける位置の中からランダムに1つ
    const ok = cands.filter(R => count(R) > 0);
    return ok.length ? strip(ok[Math.floor(rng() * ok.length)]) : null;
  }
  const isCenter = cands.length === 1 && slot.r !== "全";
  if (isCenter) {
    const R0 = cands[0];
    if (count(R0) > 0) return strip(R0);
    cands = [];
    for (let r0 = 0; r0 <= n - R0.h; r0++) for (let c0 = 0; c0 <= n - R0.w; c0++)
      cands.push({ r0, c0, h: R0.h, w: R0.w, dist: Math.abs(r0 - R0.r0) + Math.abs(c0 - R0.c0) });
  }
  let best = null, bestKey = null;
  for (const R of cands) {
    const k = count(R);
    if (k === 0) continue;
    // 中は「中央に近い」を優先、それ以外は「置き方の数」を優先
    const key = isCenter ? [-(R.dist || 0), k, rng()] : [k, -(R.dist || 0), rng()];
    if (!best || key[0] > bestKey[0] || (key[0] === bestKey[0] && (key[1] > bestKey[1] || (key[1] === bestKey[1] && key[2] > bestKey[2])))) {
      best = R; bestKey = key;
    }
  }
  return best ? strip(best) : null;
}
// 範囲の中に、形をすべて空き点に置ける置き方（向き違いで同じ点の組は1つ）
function placementsIn(b, key, R) {
  const n = b.n, out = [], seen = new Set();
  const os = orients(key).all;
  for (let oi = 0; oi < os.length; oi++) {
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
      const pts = pointsFor(n, key, oi, r, c);
      if (!pts || !allEmpty(b, pts)) continue;
      // 範囲に入っていればよいのは、対称石では最初の石だけ
      if (key === "taisho" ? !inRange(n, R, pts[0]) : !pts.every(p => inRange(n, R, p))) continue;
      const sig = pts.slice().sort((a, b) => a - b).join(",");
      if (seen.has(sig)) continue;
      seen.add(sig);
      out.push({ oi, r, c, pts });
    }
  }
  return out;
}

// ---- 盤面の評価（go-drop の Evaluator を小さい盤と地に合わせたもの）。me から見て大きいほど良い ----
const INF_CACHE = {};
function influenceTable(n) {
  if (INF_CACHE[n]) return INF_CACHE[n];
  const t = [];
  for (let p = 0; p < n * n; p++) {
    const r = Math.floor(p / n), c = p % n, list = [];
    for (let dr = -2; dr <= 2; dr++) for (let dc = -2; dc <= 2; dc++) {
      const d = Math.abs(dr) + Math.abs(dc);
      if (!d || d > 2) continue;
      const rr = r + dr, cc = c + dc;
      if (rr >= 0 && rr < n && cc >= 0 && cc < n) list.push(rr * n + cc, d === 1 ? 2 : 1);
    }
    t.push(list);
  }
  return (INF_CACHE[n] = t);
}
// 評価の重み（試作で調整する値）
const EVAL = { inf: n => 4 };
function evaluate(b, me) {
  const n = b.n, opp = 3 - me, seen = new Uint8Array(n * n);
  let score = 0, mine = 0, theirs = 0;
  for (let p = 0; p < n * n; p++) {
    const v = b.cells[p];
    if (v === EMPTY || seen[p]) continue;
    const g = group(b, p);
    g.stones.forEach(s => (seen[s] = 1));
    const k = g.stones.length;
    if (v === me) {
      mine += k;
      if (g.libs === 1) score -= 14 * k; else if (g.libs === 2) score -= 3 * k; else if (g.libs === 3) score -= 0.8 * k;
    } else {
      theirs += k;
      if (g.libs === 1) score += 4 * k; else if (g.libs === 2) score += 1.5 * k; else if (g.libs === 3) score += 0.4 * k;
    }
  }
  score += (mine - theirs) * 10;
  const tab = influenceTable(n), infW = EVAL.inf(n);
  for (let p = 0; p < n * n; p++) {
    if (b.cells[p] !== EMPTY) continue;
    const l = tab[p];
    let t = 0;
    for (let i = 0; i < l.length; i += 2) {
      const v = b.cells[l[i]];
      if (v === me) t += l[i + 1]; else if (v === opp) t -= l[i + 1];
    }
    if (t >= 2) score += infW; else if (t <= -2) score -= infW;
  }
  return score;
}

// ---- CPU の1手 ----
// game: { board, history:Set, lastPts, komi, range3, playerPassedCounted }
// slot: パターンの今の手。slotIndex: 0〜2。noise: ゆらぎの大きさ
function cpuDecide(game, slot, slotIndex, noise, rng, opts = {}) {
  const b = game.board, n = b.n;
  // 相手が直前に（数える）パスをして、今終われば勝っているならパス
  if (game.playerPassedCounted) {
    const s = areaScore(b);
    if (s.c + game.komi > s.p) return { type: "pass", counted: true, why: "勝っているので様子見" };
  }
  // 投了: 普通の石を打てる場所が盤のどこにもなく（自分の眼と、同じ盤面に戻る点を除く）、今終われば負けている
  {
    const s = areaScore(b);
    if (s.c + game.komi < s.p) {
      if (!canPlayAnyStone(game, C)) return { type: "resign", why: "打てる場所がない" };
      // 盤上にCPUの石が1つもなく、盤のすべてがプレイヤーの地（石が盤の半分以上）なら、置いてもすぐ取られるだけなので投了
      let cpuStones = 0, pStones = 0;
      for (let p = 0; p < n * n; p++) { if (b.cells[p] === C) cpuStones++; else if (b.cells[p] === P) pStones++; }
      if (cpuStones === 0 && s.p === n * n && pStones * 2 >= n * n) return { type: "resign", why: "盤のすべてが相手の地" };
      // 盤が十分に埋まっていて、負けている目数が「どちらの地でもない空き点」＋盤の一辺より大きい
      let neutral = 0;
      for (let p = 0; p < n * n; p++) if (b.cells[p] === EMPTY && !s.owner[p]) neutral++;
      if ((cpuStones + pStones) * 5 >= n * n * 2 && s.p - (s.c + game.komi) > neutral + n) return { type: "resign", why: "逆転の見込みがない" };
    }
  }
  const key = slot.s;
  const R = slotIndex === 2 ? game.range3 : null;
  let raw;
  if (slotIndex === 2) raw = placementsIn(b, key, R);
  else {
    // 1・2手目の範囲は予告しないので、範囲の置き場所の候補のどれかに収まる置き方から選ぶ（CPUが置きたい場所が範囲になる）
    const seen = new Set();
    raw = [];
    for (const RR of rangeCandidates(b, slot, game.lastPts)) for (const m of placementsIn(b, key, RR)) {
      const sig = m.pts.slice().sort((a, c) => a - c).join(",");
      if (!seen.has(sig)) { seen.add(sig); raw.push(m); }
    }
  }
  const ban = opts.ban;
  const cands = raw.filter(m => {
    if (m.pts.some(p => isOwnEye(b, p, C))) return false;
    if (ban && m.pts.some(p => ban.has(p))) return false;
    const res = placeStones(b, C, m.pts, game.meta);
    m.res = res;
    return !game.history.has(boardKey(res.board));
  });
  if (cands.length === 0) {
    // 1手目・2手目は予告していない「確実に来る手」なので、形が置けなければ普通の石を置く（3手目は封じられたのでパス）
    if (slotIndex < 2 && key !== "normal") {
      const d = cpuDecide(game, { s: "normal", r: "全" }, slotIndex, noise, rng, opts);
      if (d.type === "place") d.fallbackFrom = key;
      return d;
    }
    return { type: "pass", counted: false, blocked: true, range: R, why: key === "normal" ? "打てる場所がない" : `${SHAPE_NAME[key]}を置けない` };
  }
  const cur = evaluate(b, C);
  // 1手目・2手目は、自分の3手目の範囲を狭めないようにする（自分で封じる手は最後の手段）
  const guard3 = slotIndex < 2 && game.range3 && opts.slot3;
  const before3 = guard3 ? placementsIn(b, opts.slot3, game.range3).length : 0;
  let best = null, bestV = -Infinity, bestRaw = -Infinity;
  for (const m of cands) {
    let v = evaluate(m.res.board, C);
    if (guard3 && before3 > 0) {
      const after3 = placementsIn(m.res.board, opts.slot3, game.range3).length;
      if (after3 === 0) v -= 1000;
      else { m.keeps3 = true; v -= 2 * (before3 - after3); }
    }
    // 罠を見抜いたときは、罠の石を取る手と偽の石につながる手を避ける
    if (opts.trapAvoid) {
      for (const q of m.res.captured) { const rec = game.meta && game.meta.get(q); if (rec && rec.trap) v -= 30; }
      if (m.pts.some(p => nbrs(n, p).some(q => b.cells[q] === C && game.meta && game.meta.get(q) && game.meta.get(q).fake))) v -= 30;
    }
    if (opts.huntBlockers && slotIndex < 2 && game.range3) {
      v += 8 * m.res.captured.filter(p => inRange(n, game.range3, p)).length;
    }
    const raw = v;
    v += rng() * noise;
    if (v > bestV) { bestV = v; best = m; bestRaw = raw; }
  }
  if (bestRaw < cur) return { type: "pass", counted: true, why: "打つと損になる" };
  return { type: "place", key, pts: best.pts, res: best.res, range: R, forcedSelfBlock: guard3 && before3 > 0 && !cands.some(m => m.keeps3) };
}

// 普通の石を1つ打てる点があるか（自分の眼、同じ盤面に戻る点は除く。自殺手はふつう同じ盤面に戻る）
function canPlayAnyStone(game, color) {
  const b = game.board;
  for (let p = 0; p < b.n * b.n; p++) {
    if (b.cells[p] !== EMPTY || isOwnEye(b, p, color)) continue;
    if (!game.history.has(boardKey(placeStones(b, color, [p], game.meta).board))) return true;
  }
  return false;
}

// ---- 乱数 ----
function makeRng(seed) {
  let s = seed >>> 0 || 1;
  return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; };
}
function shuffle(a, rng) {
  for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(rng() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; }
  return a;
}

if (typeof module !== "undefined") module.exports = {
  EMPTY, P, C, SHAPES, SHAPE_NAME, orients, newBoard, cloneBoard, boardKey, group, pointsFor, placeStones,
  allEmpty, areaScore, captureIfDead, mutateAndResolve, isGuarded, isOwnEye, computeRange, rangeCandidates, placementsIn, evaluate, cpuDecide, canPlayAnyStone, EVAL, makeRng, shuffle, inRange, defaultSize,
};
