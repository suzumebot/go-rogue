// 試作（Prototype/core.js）の取りと地の計算を乱数の盤で動かし、結果を core_vectors.json に書き出す。
// C# 版（Tools/LogicTests）が同じ結果になるかを確かめるための「答え」。
//   node Tools/Vectors/gen_core.js
// 試作のルールを直したときだけ作り直す（ふだんは作り直さない）。
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const root = path.resolve(__dirname, "../..");
const ctx = {};
vm.createContext(ctx);
vm.runInContext(fs.readFileSync(path.join(root, "Prototype/core.js"), "utf8") + "\n;this.api={orients,pointsFor,SHAPES,newBoard,placeStones,mutateAndResolve,captureIfDead,areaScore,isOwnEye};", ctx);
const A = ctx.api;

let seed = 20261204;
function rnd() { // mulberry32
  seed |= 0; seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}
const ri = k => Math.floor(rnd() * k);
const pick = a => a[ri(a.length)];

const FIELDS = ["perm", "kusabi", "armor", "konjo", "shield", "doll", "seed", "bomb", "kekkai", "dodai"];
function randRec() {
  const rec = {};
  const k = ri(12);
  if (k === 0) rec.perm = true;
  else if (k === 1) { rec.armor = true; rec.label = "鎧"; }
  else if (k === 2) { rec.konjo = true; rec.konjoUntil = 3; }
  else if (k === 3) { rec.shield = true; rec.shieldUntil = 4; }
  else if (k === 4) rec.doll = true;
  else if (k === 5) rec.seed = true;
  else if (k === 6) rec.trap = pick(["wana", "jirai", "noroi", "hofuku"]);
  else if (k === 7) rec.bomb = true;
  else if (k === 8) { rec.armor = true; rec.label = "X"; }
  else if (k === 9) { rec.perm = true; rec.kusabi = true; }
  else if (k === 10) rec.dodai = true;
  else rec.kekkai = true;
  rec.seq = ri(50);
  return rec;
}
function recOut(r) {
  const o = {};
  for (const f of FIELDS) if (r[f]) o[f] = true;
  if (r.trap) o.trap = r.trap;
  if (r.label) o.label = r.label;
  o.seq = r.seq || 0;
  o.konjoUntil = r.konjoUntil || 0;
  o.shieldUntil = r.shieldUntil || 0;
  return o;
}
function metaOut(m) {
  return [...m.entries()].sort((a, b) => a[0] - b[0]).map(([p, r]) => ({ p, rec: recOut(r) }));
}
const EV = { doll: "Doll", guard: "Guard", armor: "Armor", seed: "Seed", trap: "Trap", bomb: "Bomb" };
function evOut(e) { return e.kind ? `${EV[e.type]}:${e.kind}@${e.p}` : `${EV[e.type]}@${e.p}`; }
function resOut(r) {
  return { board: r.board.cells.join(""), captured: r.captured, lost: r.lost, meta: r.meta ? metaOut(r.meta) : null, events: r.events.map(evOut) };
}

function randBoard(n, density) {
  const b = A.newBoard(n);
  for (let p = 0; p < n * n; p++) if (rnd() < density) b.cells[p] = 1 + ri(2);
  return b;
}
function randMeta(b, rate) {
  const m = new Map();
  for (let p = 0; p < b.n * b.n; p++) if (b.cells[p] && rnd() < rate) m.set(p, randRec());
  return m;
}

const out = { orients: {}, place: [], mutate: [], dead: [], area: [] };

for (const key of Object.keys(A.SHAPES)) {
  const o = A.orients(key);
  out.orients[key] = { all: o.all.map(x => ({ cells: x.cells, ar: x.ar, ac: x.ac })), unique: o.unique.length };
}

const SIZES = [5, 7, 9, 11];
const KEYS = Object.keys(A.SHAPES);
// 石を置く
while (out.place.length < 500) {
  const n = pick(SIZES), b = randBoard(n, 0.3 + rnd() * 0.5);
  const key = rnd() < 0.4 ? "normal" : pick(KEYS);
  const oi = ri(8), r = ri(n), c = ri(n);
  const pts = A.pointsFor(n, key, oi, r, c);
  if (!pts) continue;
  if (!pts.every(p => b.cells[p] === 0)) continue;
  const useMeta = rnd() < 0.8;
  const meta = useMeta ? randMeta(b, 0.35) : null;
  const color = 1 + ri(2);
  const before = { n, board: b.cells.join(""), meta: meta ? metaOut(meta) : null };
  const res = A.placeStones(b, color, pts, meta);
  // 何も起きない手は少しだけ残す（取り・守り・人形などが起きる手を多くする）
  if (!res.captured.length && !res.lost.length && !res.events.length && rnd() < 0.85) continue;
  out.place.push({ ...before, key, oi, r, c, pts, color, result: resOut(res) });
}
// 盤を書き換える（いくつかの点の色を変える）
while (out.mutate.length < 250) {
  const n = pick(SIZES), b = randBoard(n, 0.5 + rnd() * 0.4);
  const meta = rnd() < 0.8 ? randMeta(b, 0.3) : null;
  const k = 1 + ri(4), changes = [];
  for (let i = 0; i < k; i++) changes.push([ri(n * n), ri(3)]);
  const color = 1 + ri(2);
  const before = { n, board: b.cells.join(""), meta: meta ? metaOut(meta) : null };
  const res = A.mutateAndResolve(b, color, (nb, m) => {
    const t = [];
    for (const [p, v] of changes) { nb.cells[p] = v; if (m && v === 0) m.delete(p); t.push(p); }
    return t;
  }, meta);
  if (!res.captured.length && !res.lost.length && !res.events.length && rnd() < 0.85) continue;
  out.mutate.push({ ...before, changes, color, result: resOut(res) });
}
// 守りが切れた石を取る
while (out.dead.length < 150) {
  const n = pick(SIZES), b = randBoard(n, 0.6 + rnd() * 0.35);
  const meta = randMeta(b, 0.3);
  const p = ri(n * n);
  const before = { n, board: b.cells.join(""), meta: metaOut(meta) };
  const r = A.captureIfDead(b, meta, p);
  if (!r.removed.length && !r.events.length && rnd() < 0.85) continue;
  out.dead.push({ ...before, p, result: { board: r.board.cells.join(""), captured: r.removed, lost: [], meta: metaOut(r.meta), events: r.events.map(evOut) } });
}
// 地の計算
while (out.area.length < 200) {
  const n = pick(SIZES), b = randBoard(n, rnd() * 0.7);
  const cursed = [];
  if (rnd() < 0.4) for (let i = 0; i < 1 + ri(4); i++) { const p = ri(n * n); if (b.cells[p] === 0 && !cursed.includes(p)) cursed.push(p); }
  if (cursed.length) b.cursed = new Set(cursed);
  const s = A.areaScore(b);
  out.area.push({ n, board: b.cells.join(""), cursed, p: s.p, c: s.c, owner: [...s.owner].join("") });
}

fs.writeFileSync(path.join(__dirname, "core_vectors.json"), JSON.stringify(out));
console.log(`place ${out.place.length}, mutate ${out.mutate.length}, dead ${out.dead.length}, area ${out.area.length}`);
