// 試作（Prototype/core.js）の範囲・置き方・評価・CPU の1手・乱数を乱数の盤で動かし、結果を cpu_vectors.json に書き出す。
// C# 版（Tools/LogicTests）が同じ結果になるかを確かめるための「答え」。
//   node Tools/Vectors/gen_cpu.js
// 試作のルールを直したときだけ作り直す（ふだんは作り直さない）。
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const root = path.resolve(__dirname, "../..");
const ctx = {};
vm.createContext(ctx);
vm.runInContext(fs.readFileSync(path.join(root, "Prototype/core.js"), "utf8") +
  "\n;this.api={SHAPES,newBoard,placeStones,areaScore,placementsIn,rangeCandidates,computeRange,evaluate,cpuDecide,makeRng,shuffle,boardKey};", ctx);
const A = ctx.api;

let seed = 1204;
function rnd() { // mulberry32（問題を作る乱数。試作の乱数とは別）
  seed |= 0; seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}
const ri = k => Math.floor(rnd() * k);
const pick = a => a[ri(a.length)];
const SIZES = [5, 7, 9, 11];
const KEYS = Object.keys(A.SHAPES);
const TYPES = ["自", "相", "隅", "中", "全", "乱"];

function randBoard(n, density) {
  const b = A.newBoard(n);
  for (let p = 0; p < n * n; p++) if (rnd() < density) b.cells[p] = 1 + ri(2);
  return b;
}
function randMeta(b, rate) {
  const m = new Map();
  for (let p = 0; p < b.n * b.n; p++) {
    if (!b.cells[p] || rnd() >= rate) continue;
    const k = ri(6);
    const rec = k === 0 ? { perm: true } : k === 1 ? { trap: pick(["wana", "jirai", "noroi", "hofuku"]) } : k === 2 ? { fake: true } : k === 3 ? { armor: true } : k === 4 ? { doll: true } : { bomb: true };
    rec.seq = 0;
    m.set(p, rec);
  }
  return m;
}
const metaOut = m => [...m.entries()].map(([p, r]) => ({ p, rec: { ...r } }));
const lastOf = (b, color) => {
  const pts = [];
  for (let p = 0; p < b.n * b.n; p++) if (b.cells[p] === color && rnd() < 0.15) pts.push(p);
  return pts.slice(0, 1 + ri(4));
};
const randSlot = () => {
  const s = rnd() < 0.25 ? "normal" : pick(KEYS);
  const slot = { s, r: pick(TYPES) };
  if (rnd() < 0.5) { slot.h = 1 + ri(6); slot.w = 1 + ri(6); }
  if (s === "normal" && rnd() < 0.6) slot.force = true;
  return slot;
};

const out = { rng: [], shuffle: [], placements: [], ranges: [], evaluate: [], decide: [] };

for (const s of [1, 2, 12345, 2147483646, 4294967295, 0, 987654321]) {
  const r = A.makeRng(s);
  out.rng.push({ seed: s, values: Array.from({ length: 12 }, () => r()) });
}
for (let i = 0; i < 20; i++) {
  const s = 1 + ri(1e9), len = 1 + ri(30);
  out.shuffle.push({ seed: s, len, result: A.shuffle(Array.from({ length: len }, (_, k) => k), A.makeRng(s)) });
}
while (out.placements.length < 150) {
  const n = pick(SIZES), b = randBoard(n, rnd() * 0.6), key = pick(KEYS);
  let R = null;
  if (rnd() < 0.7) { const h = 1 + ri(n), w = 1 + ri(n); R = { r0: ri(n - h + 1), c0: ri(n - w + 1), h, w }; }
  out.placements.push({ n, board: b.cells.join(""), key, range: R, result: A.placementsIn(b, key, R).map(m => [m.oi, m.r, m.c, ...m.pts]) });
}
while (out.ranges.length < 300) {
  const n = pick(SIZES), b = randBoard(n, rnd() * 0.6), slot = randSlot();
  const lastPts = { 1: lastOf(b, 1), 2: lastOf(b, 2) };
  const rs = 1 + ri(1e9), rng = A.makeRng(rs);
  const cands = A.rangeCandidates(b, slot, lastPts).map(R => (R ? [R.r0, R.c0, R.h, R.w] : null));
  const R = A.computeRange(b, slot, lastPts, rng);
  out.ranges.push({ n, board: b.cells.join(""), slot, lastPts: [[], lastPts[1], lastPts[2]], seed: rs, cands, result: R ? [R.r0, R.c0, R.h, R.w] : null, after: rng() });
}
while (out.evaluate.length < 150) {
  const n = pick(SIZES), b = randBoard(n, rnd() * 0.8);
  out.evaluate.push({ n, board: b.cells.join(""), p: A.evaluate(b, 1), c: A.evaluate(b, 2) });
}
while (out.decide.length < 250) {
  const n = pick([5, 5, 7, 7, 9]), b = randBoard(n, 0.15 + rnd() * 0.6);
  const meta = randMeta(b, 0.2);
  const lastPts = { 1: lastOf(b, 1), 2: lastOf(b, 2) };
  const slotIndex = ri(3), slot = randSlot();
  const rs = 1 + ri(1e9), rng = A.makeRng(rs);
  const range3 = rnd() < 0.7 ? A.computeRange(b, slotIndex === 2 ? slot : { ...randSlot(), force: true }, lastPts, A.makeRng(rs + 1)) : null;
  const history = new Set([A.boardKey(b)]);
  const game = { board: b, history, lastPts, meta, range3, komi: pick([3.5, 6.5, 11.5]), playerPassedCounted: rnd() < 0.2 };
  const ban = rnd() < 0.3 ? new Set(Array.from({ length: 1 + ri(6) }, () => ri(n * n))) : undefined;
  const opts = { ban, slot3: rnd() < 0.6 ? pick(KEYS) : undefined, trapAvoid: rnd() < 0.5, huntBlockers: rnd() < 0.5 };
  const noise = pick([0, 6, 18, 45]);
  const d = A.cpuDecide(game, slot, slotIndex, noise, rng, opts);
  out.decide.push({
    n, board: b.cells.join(""), meta: metaOut(meta), lastPts: [[], lastPts[1], lastPts[2]], range3: range3 ? [range3.r0, range3.c0, range3.h, range3.w] : null,
    komi: game.komi, passed: game.playerPassedCounted, slot, slotIndex, noise, seed: rs,
    opts: { ban: ban ? [...ban] : null, slot3: opts.slot3 || null, trapAvoid: opts.trapAvoid, huntBlockers: opts.huntBlockers },
    result: { type: d.type, counted: !!d.counted, blocked: !!d.blocked, why: d.why || null, key: d.key || null, pts: d.pts || null,
      board: d.res ? d.res.board.cells.join("") : null, range: d.range ? [d.range.r0, d.range.c0, d.range.h, d.range.w] : null,
      forced: !!d.forcedSelfBlock, fallbackFrom: d.fallbackFrom || null, after: rng() },
  });
}

fs.writeFileSync(path.join(__dirname, "cpu_vectors.json"), JSON.stringify(out));
const types = {};
out.decide.forEach(d => (types[d.result.type + (d.result.fallbackFrom ? "+fb" : "") + (d.result.forced ? "+forced" : "")] = (types[d.result.type] || 0) + 1));
console.log(`placements ${out.placements.length}, ranges ${out.ranges.length}, evaluate ${out.evaluate.length}, decide ${out.decide.length}`, JSON.stringify(types));
