// ===== 画面と挑戦の流れ =====
{
const $ = s => document.querySelector(s);
let rng = makeRng(Date.now() % 2147483647); // 照合用の答えを作るとき（Tools/Vectors）は種を決めて作り直す
const pick = a => a[Math.floor(rng() * a.length)];
let run = null, game = null;

// ---------- 共通の部品 ----------
function shapeSvg(key, size = 44, color = "var(--stone)") {
  const o = orients(key).all[0], m = Math.max(o.h, o.w, 2), u = size / m;
  const ox = (size - o.w * u) / 2, oy = (size - o.h * u) / 2;
  return `<svg viewBox="0 0 ${size} ${size}" width="${size}" height="${size}" aria-hidden="true">` +
    o.cells.map(([r, c]) => `<circle cx="${ox + (c + .5) * u}" cy="${oy + (r + .5) * u}" r="${u * .42}" fill="${color}"/>`).join("") + `</svg>`;
}
function modal(html, buttons) {
  const m = $("#modal");
  m.innerHTML = `<div class="sheet">${html}${buttons.length ? `<div class="mbtns">` : `<div class="mbtns" hidden>`}${buttons.map((b, i) => `<button data-i="${i}" class="${b.main ? "main" : ""}${b.danger ? " danger" : ""}">${b.label}</button>`).join("")}</div></div>`;
  m.hidden = false;
  m.querySelectorAll(".mbtns button").forEach(el => el.onclick = () => { m.hidden = true; buttons[+el.dataset.i].go && buttons[+el.dataset.i].go(); });
}
function show(id) { ["#title", "#map", "#game", "#reward", "#end"].forEach(s => ($(s).hidden = s !== id)); }
function hpBar() {
  return `<span class="hp" title="HP ${run.hp}/${run.maxHp}">HP ${"<i class=on></i>".repeat(Math.max(0, run.hp))}${"<i></i>".repeat(Math.max(0, run.maxHp - run.hp))}</span>`;
}
const cardName = k => CARDS[k].name;

// ---------- タイトル ----------
let titleDiff = 0, titleChar = 0, titleCh = 0;
// ---------- プレイ記録（β版の試し）：対局と挑戦の結果を匿名でスプレッドシートに送る ----------
const LOG_URL = "https://script.google.com/macros/s/AKfycbwkITzB-xW1Uj5RPJKCV9AGCYb8tKANa3rNNWvWW6I_ocpH1E8Ixj1JoPW_pToIEXgIGQ/exec";
const LOG_TOKEN = "goroguelite-test", LOG_VER = "proto-0.2";
const store = {
  get(k) { try { return localStorage.getItem(k); } catch (e) { return null; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch (e) {} },
  del(k) { try { localStorage.removeItem(k); } catch (e) {} },
};
function playerId() {
  let id = store.get("gr_pid");
  if (!id) { id = "p" + Math.random().toString(36).slice(2, 9); store.set("gr_pid", id); }
  return id;
}
const deviceKind = () => (matchMedia && matchMedia("(pointer:coarse)").matches ? "mobile" : "pc");
// "send" / "nosend" / null（まだ選んでいない）。自動テスト（ブラウザの自動操作）のときは、聞かずに送らない
const logConsent = () => store.get("gr_consent") || (navigator.webdriver ? "nosend" : null);
function sendLog(kind, data, force) {
  if (!force && logConsent() !== "send") return;
  const body = { token: LOG_TOKEN, kind, from: location.origin, data: { kind, ver: LOG_VER, pid: playerId(), device: deviceKind(), sent_at: new Date().toISOString(), ...data } };
  try {
    fetch(LOG_URL, { method: "POST", headers: { "Content-Type": "text/plain;charset=utf-8" }, body: JSON.stringify(body) })
      .then(r => r.text()).then(t => { window.__lastLog = t; }).catch(e => { window.__lastLog = "error " + e; });
  } catch (e) { window.__lastLog = "error " + e; }
}
function chooseConsent(when, after) {
  modal(`<h3>プレイ記録の送信</h3><p>ゲームの調整のため、対局と挑戦の結果（キャラクター、相手、勝敗、使った石など）を匿名で送ります。名前や個人を特定できる情報は送りません。</p>
    <p class="note">「送らない」を選んだ場合も、送らないを選んだことだけは記録します。あとからタイトル画面で変えられます。</p>`,
    [{ label: "送らない", go: () => { store.set("gr_consent", "nosend"); sendLog("consent", { choice: "nosend", when }, true); after && after(); } },
     { label: "送る", main: true, go: () => { store.set("gr_consent", "send"); sendLog("consent", { choice: "send", when }, true); after && after(); } }]);
}
function deckSummary(deck) {
  const o = {};
  deck.forEach(c => { const k = c.key + (c.plus ? "+" : ""); o[k] = (o[k] || 0) + 1; });
  return o;
}
function runRecord(result) {
  const L = run.log;
  return { run_id: L.run_id, chara: run.chara.key, diff: run.diff, result, reach_ch: run.ch, reach_floor: L.lastNode === "boss" ? "boss" : run.floor + 1,
    bosses: run.bosses || {}, wins: L.wins, hp_end: run.hp, deck_end: deckSummary(run.deck), rewards: L.rewards, rests: L.rests,
    mins: Math.round((Date.now() - L.start) / 600) / 100 };
}
// 途中でやめた挑戦に備えて、挑戦の記録を保存しておく（次に開いたときに送る）
function savePendingRun() { if (run && run.log) store.set("gr_pending_run", JSON.stringify(runRecord("abandoned"))); }
function flushPendingRun() {
  const s = store.get("gr_pending_run");
  if (s) { store.del("gr_pending_run"); try { sendLog("run", JSON.parse(s)); } catch (e) {} }
}
function renderTitle() {
  show("#title");
  $("#title").innerHTML = `<div class="tpanel">
    <h1>囲碁ローグライト <small>試作 v0.2</small></h1>
    <p class="lead">特殊な石を集めて、5路盤から11路盤へ。CPUの3手目の大技を止めながら勝ち進む。</p>
    <h2>難易度（囲碁としてのCPUの強さ）</h2>
    <div class="opts">${DIFFS.map((d, i) => `<button class="opt ${i === titleDiff ? "sel" : ""}" data-d="${i}"><b>${d.name}</b><span>${d.desc}</span></button>`).join("")}</div>
    <h2>キャラクター</h2>
    <div class="opts">${CHARACTERS.map((c, i) => `<button class="opt ${i === titleChar ? "sel" : ""}" data-s="${i}" ${c.ready ? "" : "disabled"}><b>${c.name}<small>　${c.theme}</small></b>${c.fixed ? `<span class="mini">初期固定：${shapeSvg(CARDS[c.fixed].shape, 22)}${cardName(c.fixed)}</span>` : ""}<span>${c.desc}</span></button>`).join("")}</div>
    <button class="big main" id="start">はじめる</button>
    <details class="test"><summary>テスト用の設定</summary>
      <p>開始する章：${CHAPTERS.map((c, i) => `<button class="opt mini2 ${i === titleCh ? "sel" : ""}" data-c="${i}">${c.name}（${c.size}路）</button>`).join(" ")}</p>
      <p class="note">途中の章から始めると、デッキは初期デッキのまま。対局中に Shift＋W、または右上のメニューの「テスト用：この局を勝ちにする」で、その対局を勝ちにできる。</p></details>
    <button class="link" id="howto1">遊び方</button>
    <p class="note">プレイ記録の送信：<b>${logConsent() === "send" ? "送る" : logConsent() === "nosend" ? "送らない" : "未設定"}</b> <button class="link" id="consent1">変える</button></p></div>`;
  $("#title").querySelectorAll("[data-d]").forEach(el => el.onclick = () => { titleDiff = +el.dataset.d; renderTitle(); });
  $("#title").querySelectorAll("[data-s]").forEach(el => el.onclick = () => { titleChar = +el.dataset.s; renderTitle(); });
  $("#title").querySelectorAll("[data-c]").forEach(el => el.onclick = () => { titleCh = +el.dataset.c; renderTitle(); $("#title details").open = true; });
  $("#start").onclick = startRun;
  $("#howto1").onclick = howTo;
  $("#consent1").onclick = () => chooseConsent("settings", renderTitle);
}
function howTo() {
  modal(`<h3>遊び方</h3><ul class="rules">
    <li>あなたは黒（先手）。手札を選んで盤に置く。選んだ手札をもう一度押すと回転。</li>
    <li>手札は5枚引いて<b>3手</b>で使う。残りは捨て札になり、また5枚引く。手札が尽きたら残りの手は強制パス。</li>
    <li>普通の石を2回打つたびに、キャラクターごとの力が1つ貯まる（対局の開始時に1つ、上限3）。石工は<b>気合</b>（形を置くとき、自分の石と重なる点を飛ばして置く「重ね置き」）、軽業師は<b>持ち替え</b>（手札を1枚捨てて1枚引く）、策士は<b>策</b>（CPUの③の範囲を1マスずらす）。パスは手札を1枚捨てる。</li>
    <li>石を置いたら、相手の呼吸点のない石を先に取り、次に自分の呼吸点のない石が取られる。同じ盤面に戻る手は打てない。</li>
    <li>CPUは3手セットのパターンで打つ。<b>③の範囲</b>の中に置ける場所をなくすと、CPUの3手目はパスになる。止めた石が取られると、また置けるようになる。</li>
    <li>両者が続けてパスしたら終局。盤上の石と、自分の石だけで囲んだ空き点を数え、CPUにはコミを足す。</li>
    <li>負けると目数差に応じて1〜3ダメージ。大差で勝つとHPが1回復。ボスに勝つと盤が広がり、HPが全回復。</li>
    <li>効果の残っている石には印（杭・鎧・根・盾・種・矢印など）が付く。手札を選んでいないときに押す（PCはカーソルを乗せる）と説明が出る。</li>
    <li>キー: 1〜5 手札、R 回転、F 反転、Q 力を使う（石工は重ね置き）、P パス、Enter 置く</li></ul>`, [{ label: "閉じる", main: true }]);
}

function confirmRestart() {
  modal(`<h3>最初からやり直す</h3><p>今の挑戦をすべて捨てて、タイトルに戻ります。</p>
    <p class="warn">デッキ・HP・進み具合はすべて失われ、元に戻せません。</p>`,
    [{ label: "やめる" }, { label: "やり直す", danger: true, go: () => {
      if (game) { game.over = true; game.busy = true; clearTimeout(game.resultTimer); }
      if (run && run.log) { store.del("gr_pending_run"); sendLog("run", runRecord("abandoned")); }
      game = null; run = null; renderTitle();
    } }]);
}

// ---------- 挑戦 ----------
function startRun() {
  if (logConsent() == null) return chooseConsent("first", startRun);
  flushPendingRun();
  const chara = CHARACTERS[titleChar];
  run = { diff: titleDiff, hp: 10, maxHp: 10, ch: titleCh, floor: 0, deck: [], nextId: 1, seen: new Set(), nodeDone: [], chara };
  const t0 = new Date();
  run.log = { run_id: playerId() + "_" + t0.toISOString().replace(/[-:.]/g, ""), start: t0.getTime(), wins: 0, rewards: [], rests: [], lastNode: "" };
  for (let i = 0; i < 8; i++) addCard("normal", true);
  addCard(chara.fixed, true);
  // 開始時の3択：そのキャラクターの「普通」の専用石からランダムに3つ
  const starters = shuffle(Object.keys(CARDS).filter(k => CARDS[k].owner === chara.key && CARDS[k].rar === 1 && !(CARDS[k].ch > 0)), rng).slice(0, 3);
  modal(`<h3>${chara.name}：最初の専用石を1つ選ぶ</h3><div class="rewards">${starters.map(k => `<button class="rcard r1" data-k="${k}">${shapeSvg(CARDS[k].shape, 48)}<b>${cardName(k)}</b><span>${CARDS[k].desc}</span></button>`).join("")}</div>`, []);
  $("#modal").querySelectorAll("[data-k]").forEach(el => el.onclick = () => { $("#modal").hidden = true; addCard(el.dataset.k, false, renderMap); });
}
function addCard(key, silent, after) {
  const c = { id: run.nextId++, key };
  const def = CARDS[key];
  if (def.acquire === "gattai") {
    for (let k = 0; k < 2; k++) { const i = run.deck.findIndex(d => d.key === "normal"); if (i >= 0) run.deck.splice(i, 1); }
    c.key = "niko";
    run.deck.push(c);
    if (!silent) modal(`<h3>合体！</h3><p>普通の石2枚が合体して、二子石になった。</p>`, [{ label: "OK", main: true, go: after }]);
    else after && after();
    return;
  }
  if (def.acquire === "inkyo") {
    const i = run.deck.findIndex(d => d.key === "normal"); if (i >= 0) run.deck.splice(i, 1);
    run.deck.push(c);
    if (!silent) modal(`<h3>隠居石</h3><p>普通の石を1枚削除した。</p>`, [{ label: "OK", main: true, go: after }]);
    else after && after();
    return;
  }
  if (def.acquire === "sanmi") {
    for (let k = 0; k < 3; k++) { const i = run.deck.findIndex(d => d.key === "normal"); if (i >= 0) run.deck.splice(i, 1); }
    c.key = "sanren";
    run.deck.push(c);
    if (!silent) modal(`<h3>三位一体！</h3><p>普通の石3枚が合わさって、三連石になった。</p>`, [{ label: "OK", main: true, go: after }]);
    else after && after();
    return;
  }
  if (def.acquire === "rensei") {
    for (let k = 0; k < 2; k++) { const i = run.deck.findIndex(d => d.key === "niko"); if (i >= 0) run.deck.splice(i, 1); }
    const done = key => { c.key = key; run.deck.push(c); after && after(); };
    modal(`<h3>錬成：二子石2枚を何に変える？</h3>`, [{ label: "団子石", main: true, go: () => done("dango") }, { label: "十字石", main: true, go: () => done("juji") }]);
    return;
  }
  run.deck.push(c);
  if (def.acquire === "migawari") {
    const others = run.deck.filter(d => d.id !== c.id);
    modal(`<h3>捨て石：削除する石を1つ選ぶ</h3><div class="dellist">${others.map(d => `<button data-id="${d.id}">${shapeSvg(CARDS[d.key].shape, 22)}${cardName(d.key)}</button>`).join("")}</div>`, [{ label: "削除しない" , go: after }]);
    $("#modal").querySelectorAll("[data-id]").forEach(el => el.onclick = () => {
      run.deck = run.deck.filter(d => d.id !== +el.dataset.id);
      $("#modal").hidden = true; after && after();
    });
    return;
  }
  after && after();
}
function deckList(list) {
  const cnt = {};
  list.forEach(d => { const id = d.key + (d.plus ? "+" : ""); cnt[id] = (cnt[id] || 0) + 1; });
  const ids = Object.keys(cnt).sort((a, b) => { const ka = a.replace("+", ""), kb = b.replace("+", ""); return CARDS[ka].rar - CARDS[kb].rar || CARDS[ka].name.localeCompare(CARDS[kb].name, "ja") || a.length - b.length; });
  return ids.length ? `<div class="dlist">${ids.map(id => { const k = id.replace("+", ""), plus = id.endsWith("+"); return `<div class="drow r${CARDS[k].rar}">${shapeSvg(CARDS[k].shape, 30)}<div class="dtxt"><b>${cardName(k)}${plus ? "＋" : ""}</b><span>${CARDS[k].desc}${plus ? "　" + PLUS_NOTE : ""}</span></div><em>×${cnt[id]}</em></div>`; }).join("")}</div>` : `<p class="note">なし</p>`;
}
// tabs: [{ name, list, note }]
function deckModal(tabs, start = 0) {
  const draw = i => {
    // 閉じるボタンはタブと同じ行の右上に置き、スクロールしても見えるようにする
    modal(`<div class="dtop"><div class="tabs">${tabs.map((t, j) => `<button class="tab ${j === i ? "on" : ""}" data-tab="${j}">${t.name} ${t.list.length}</button>`).join("")}</div><button class="main dclose" id="dclose">閉じる</button></div>
      ${tabs[i].note ? `<p class="note">${tabs[i].note}</p>` : ""}${deckList(tabs[i].list)}`, []);
    $("#modal").querySelectorAll("[data-tab]").forEach(el => el.onclick = () => draw(+el.dataset.tab));
    $("#dclose").onclick = () => ($("#modal").hidden = true);
  };
  draw(start);
}
const runDeckTab = () => ({ name: "デッキ", list: run.deck, note: "持っている石すべて" });
function gameDeckModal(start) {
  deckModal([runDeckTab(), { name: "山", list: game.draw, note: "これから引く石（順番は見えない）" },
    { name: "手札", list: game.hand, note: "今の手札" },
    { name: "捨て札", list: game.discard, note: "山が尽きたら、混ぜて山に戻る" },
    { name: "除外", list: game.exile, note: "この対局の間だけ抜けている石" }], start);
}

// ---------- マップ ----------
function renderMap() {
  show("#map");
  const ch = CHAPTERS[run.ch];
  const rows = ch.floors.map((opts, f) => {
    const state = f < run.floor ? "done" : f === run.floor ? "now" : "later";
    return `<div class="floor ${state}"><span class="fl">${f + 1}階</span>${opts.map(t =>
      `<button class="node ${t}" data-t="${t}" ${state === "now" ? "" : "disabled"}>${state === "done" && run.nodeDone[f] === t ? "✓ " : ""}${NODE_NAME[t]}</button>`).join("")}</div>`;
  });
  const bossNow = run.floor >= ch.floors.length;
  const boss = CPUS[curBoss()];
  rows.push(`<div class="floor ${bossNow ? "now" : "later"}"><span class="fl">ボス</span><button class="node boss" data-t="boss" ${bossNow ? "" : "disabled"}>${boss.name}</button></div>`);
  $("#map").innerHTML = `<div class="tpanel">
    <div class="mhd"><h1>${ch.name} <small>${ch.size}路盤</small></h1>${hpBar()}</div>
    <p class="lead">${DIFFS[run.diff].name} ・ デッキ ${run.deck.length}枚 <button class="link" id="viewdeck">デッキを見る</button></p>
    <div class="floors">${rows.reverse().join("")}</div>
    <p class="note bossnote"><b>この章のボス：${boss.name}</b>${boss.traitDesc ? `（${boss.traitDesc}）` : ""}<br>${boss.hint}</p>
    <p class="note">下の階から順に、1つ選んで進む。</p>
    <button class="link restart" id="restart1">最初からやり直す</button></div>`;
  $("#viewdeck").onclick = () => deckModal([runDeckTab()]);
  $("#restart1").onclick = confirmRestart;
  $("#map").querySelectorAll(".node:not([disabled])").forEach(el => el.onclick = () => enterNode(el.dataset.t));
}
function enterNode(t) {
  const ch = CHAPTERS[run.ch];
  if (t === "rest") return restSite();
  let key;
  if (t === "boss") key = curBoss();
  else {
    const pool = (t === "elite" ? ch.elites : ch.normals).filter(k => !run.seen.has(k));
    key = pick(pool.length ? pool : (t === "elite" ? ch.elites : ch.normals));
    run.seen.add(key);
  }
  startBattle(key, t);
}

// ---------- 修行場 ----------
// キャラクターごとの「貯めるもの」（貯め方は共通：普通の石を2回打つと1つ、上限3）
const RES = {
  mason: { name: "気合", short: "気合", btn: "重ね置き", tip: "形を置くとき、自分の石と重なる点を飛ばして置く（重ね置き）のに使う" },
  acro: { name: "持ち替え", short: "持替", btn: "持ち替え", tip: "選んだ手札を1枚捨てて、山から1枚引く（3手のうちに数えない）" },
  tact: { name: "策", short: "策", btn: "策", tip: "CPUの③の範囲を、上下左右に1マスずらす（盤からはみ出した分は範囲から外れる）" },
};
const resInfo = () => RES[(run && run.chara && run.chara.key) || "mason"] || RES.mason;
const isMason = () => resInfo() === RES.mason;
const PLUS_NOTE_OF = () => `＋：置くと${resInfo().name}が1つ貯まる`;
function restSite() {
  const done = () => { run.nodeDone[run.floor] = "rest"; run.floor++; renderMap(); };
  const canForge = run.deck.some(c => c.key !== "normal" && !c.plus);
  const canCombine = run.deck.filter(c => !CARDS[c.key].fixed).length >= 2;
  modal(`<h3>修行場</h3><p>1つ選ぶ。</p><div class="rewards">
    <button class="rcard" data-a="forge" ${canForge ? "" : "disabled"}><b>鍛える</b><span>特殊石を1枚選んで強化する。${PLUS_NOTE_OF()}（1枚につき1回まで）</span></button>
    <button class="rcard" data-a="combine" ${canCombine ? "" : "disabled"}><b>組む</b><span>デッキの石を2枚差し出して、3択から新しい石を1枚もらう（受け取らないは選べない）。2枚のレア度が高いほど、よい石が出る</span></button></div>`,
    [{ label: "何もせずに進む", go: () => { run.log && run.log.rests.push({ act: "skip" }); done(); } }]);
  $("#modal").querySelectorAll("[data-a]").forEach(el => el.onclick = () => {
    $("#modal").hidden = true;
    if (el.dataset.a === "forge") forge(done); else combine(done);
  });
}
function cardLabel(c) { return cardName(c.key) + (c.plus ? "＋" : ""); }
function forge(done) {
  const list = run.deck.filter(c => c.key !== "normal" && !c.plus);
  modal(`<h3>鍛える：強化する石を選ぶ</h3><p class="note">${PLUS_NOTE_OF()}</p><div class="dellist">${list.map(c => `<button data-id="${c.id}">${shapeSvg(CARDS[c.key].shape, 22)}${cardLabel(c)}</button>`).join("")}</div>`, [{ label: "やめる（修行場に戻る）", go: restSite }]);
  $("#modal").querySelectorAll("[data-id]").forEach(el => el.onclick = () => {
    const c = run.deck.find(d => d.id === +el.dataset.id); c.plus = true;
    run.log && run.log.rests.push({ act: "forge", card: c.key });
    $("#modal").hidden = true;
    modal(`<h3>鍛えた！</h3><p>${cardLabel(c)}になった。${PLUS_NOTE_OF()}</p>`, [{ label: "進む", main: true, go: done }]);
  });
}
// 組む：差し出す2枚のレア度の合計で、候補のレア度が決まる（普通の石は0）
function combineTier(sum) { return sum >= 6 ? 4 : sum >= 3 ? 3 : sum >= 1 ? 2 : 1; }
function combine(done) {
  const list = run.deck.filter(c => !CARDS[c.key].fixed);
  const picked = new Set();
  const draw = () => {
    const sum = [...picked].reduce((s, id) => s + (CARDS[run.deck.find(d => d.id === id).key].rar || 0), 0);
    modal(`<h3>組む：差し出す石を2枚選ぶ</h3><p class="note">2枚のレア度の合計（普通の石0・普通1・上等2・逸品3・伝説4）が 0→普通、1〜2→上等、3〜5→逸品、6以上→伝説 の石が候補に出る。初期固定の石は差し出せない。</p>
      <div class="dellist">${list.map(c => `<button data-id="${c.id}" class="${picked.has(c.id) ? "on" : ""}">${shapeSvg(CARDS[c.key].shape, 22)}${cardLabel(c)}</button>`).join("")}</div>
      <p>${picked.size === 2 ? `候補：<b>${RAR_NAME[combineTier(sum)]}</b>の石` : `あと${2 - picked.size}枚選ぶ`}</p>`,
      [{ label: "やめる（修行場に戻る）", go: restSite }, ...(picked.size === 2 ? [{ label: "この2枚で組む", main: true, go: () => combineOffer(done, [...picked], combineTier(sum)) }] : [])]);
    $("#modal").querySelectorAll("[data-id]").forEach(el => el.onclick = () => {
      const id = +el.dataset.id;
      if (picked.has(id)) picked.delete(id); else if (picked.size < 2) picked.add(id);
      draw();
    });
  };
  draw();
}
function combineOffer(done, ids, tier) {
  const removed = ids.map(id => cardLabel(run.deck.find(d => d.id === id)));
  const removedKeys = Object.fromEntries(ids.map(id => [id, run.deck.find(d => d.id === id).key]));
  run.deck = run.deck.filter(d => !ids.includes(d.id));
  const okFor = k => { const d = CARDS[k]; return !d.fixed && !d.acquire && d.rar && (d.ch || 0) <= run.ch; };
  const pickFrom = (owner, n, out) => {
    // そのレア度が足りなければ、近いレア度から補う
    for (const r of [tier, tier - 1, tier + 1, tier - 2, tier - 3]) {
      const pool = shuffle(Object.keys(CARDS).filter(k => CARDS[k].owner === owner && okFor(k) && CARDS[k].rar === r && !out.includes(k)), rng);
      while (pool.length && out.filter(k => CARDS[k].owner === owner).length < n) out.push(pool.pop());
    }
  };
  const out = [];
  pickFrom(run.chara.key, 2, out);
  pickFrom("shared", 1, out);
  modal(`<h3>組む：新しい石を1つ選ぶ</h3><p>${removed.join("と")}を差し出した。受け取らないは選べない。</p><div class="rewards">${out.map(k => `<button class="rcard r${CARDS[k].rar}" data-k="${k}">${shapeSvg(CARDS[k].shape, 48)}<b>${cardName(k)}</b><small>${RAR_NAME[CARDS[k].rar]}</small><span>${CARDS[k].desc}</span></button>`).join("")}</div>`, []);
  $("#modal").querySelectorAll("[data-k]").forEach(el => el.onclick = () => {
    $("#modal").hidden = true;
    run.log && run.log.rests.push({ act: "combine", gave: ids.map(id => (removedKeys[id])), offer: out, pick: el.dataset.k });
    addCard(el.dataset.k, false, done);
  });
}

// ---------- 対局 ----------
function startBattle(cpuKey, nodeType) {
  FX.hide.clear(); FX.pop.clear(); FX.flip.clear(); FX.grow = [];
  const ch = CHAPTERS[run.ch], cpu = CPUS[cpuKey], n = ch.size;
  const board = newBoard(n);
  game = {
    cpuKey, cpu, nodeType, n, board, history: new Set([boardKey(board)]), lastPts: { 1: [], 2: [] }, komi: cpu.komi,
    draw: shuffle(run.deck.map(d => ({ ...d })), rng), discard: [], exile: [], hand: [], actionsLeft: 3,
    passCount: 0, playerPassedCounted: false, moves: 0, over: false, uses: {}, log: { start: Date.now(), hp_before: run.hp, sealed: 0, passes: 0, res_used: 0, used: {} }, sel: -1, oi: 0, kasane: false,
    cursor: -1, msg: "", last: null, reserve: 1, reserveStep: 0, meta: new Map(), pTurn: 0, cTurn: 0, tsumi: 0, pending: [], noEntry: new Set(), seqN: 0, moveFrom: -1, rendan: false, keepN: 0, kept: [], inkyoNote: "", banNext: new Set(), fujiExtra: false, handPending: false, extraTurn: false, nerfNext: false, skipCpu: 0, sealed: false, hijack: false, marks: null, busy: false, patIdx: 0, orderPos: 0, slot: 0, range3: null, blocked3: false,
  };
  drawHand();
  newPattern();
  show("#game");
  if (game.inkyoNote) game.inkyoNote = "";
  game.msg = `${cpu.name}（${cpu.kind}）との対局。コミ ${cpu.komi}。ヒント：${cpu.hint}`;
  renderGame();
  playerTurnStart();
}
function drawHand(kept) {
  refillTo(5);
  for (const c of kept || []) addToHand(c); // 先送り石で持ち越した石（7枚を超える分は捨て札へ）
  game.actionsLeft = 3; game.sel = -1; game.kasane = false;
}
// 手札をn枚まで引く（手数は変えない）
// 手札に1枚加える。上限を超える分は捨て札へ（加えられたら true）
function addToHand(c) {
  if (game.hand.length >= HAND_MAX) { game.discard.push(c); (game.animEvents = game.animEvents || []).push({ type: "overflow", card: c }); game.fullNote = `手札が上限（${HAND_MAX}枚）なので、${cardName(c.key)}は捨て札へ。`; return false; }
  game.hand.push(c); return true;
}
function refillTo(n) {
  while (game.hand.length < n) { const c = drawOne(); if (!c) break; game.hand.push(c); }
}
// 今の形態の行動パターン（最終ボスは、盤上のCPUの石が一定数を超えると第2形態）
const mode = () => (game.phase2 ? game.cpu.phase2 : game.cpu);
function newPattern() {
  const base = game.cpu;
  game.patCount = (game.patCount || 0) + 1;
  if (base.phase2 && !game.phase2) {
    const ph = base.phase2, cells = game.board.cells;
    const cpuN = cells.filter(v => v === C).length, allN = cells.filter(v => v !== EMPTY).length, s = scoreNow();
    let why = "";
    if (ph.when === "round4OrLosing") { if (game.patCount >= 4) why = "CPUの③が3回終わった"; else if (game.patCount > 1 && s.c + game.komi < s.p) why = "劣勢になった"; }
    else if (ph.when === "fill20") { if (allN >= cells.length * 0.2) why = "盤の2割が埋まった"; }
    else if (cpuN >= ph.at) why = `盤上の石が${ph.at}を超えた`;
    if (why) {
      game.phase2 = true; game.orderPos = 0;
      game.msg = `${base.name}が第2形態になった！`;
      setTimeout(() => modal(`<h3>第2形態！</h3><p>${base.name}は${why}。ここから攻め方が変わる。</p>`, [{ label: "受けて立つ", main: true }]), 50);
    }
  }
  // 結界師：CPUが③を打つたびに（と対局の初めに）、あなたの石の隣の空き点から1つを選び、次の③まであなたが置けない点にする
  game.pBanPattern = null;
  if (base.trait === "kekkai") {
    const n = game.n, cand = [];
    for (let p = 0; p < n * n; p++) if (game.board.cells[p] === EMPTY && neighbors(p).some(q => game.board.cells[q] === P)) cand.push(p);
    if (cand.length) game.pBanPattern = cand[Math.floor(rng() * cand.length)];
  }
  const cpu = mode();
  if (cpu.sel === "loop") game.patIdx = 0;
  else if (cpu.sel === "random") game.patIdx = Math.floor(rng() * cpu.patterns.length);
  else game.patIdx = cpu.order[game.orderPos++ % cpu.order.length];
  game.slot = 0;
  game.mimicKey = null; // 物真似師：この模様であなたが使った特殊石の形
  const s3raw = cpu.patterns[game.patIdx][2], s3 = s3raw.s === "mimic" ? N : s3raw;
  const ranged = s3.s !== "normal" || s3.force; // 効果つきの普通の石（杭石・爆弾石）も範囲を予告する
  game.range3 = !ranged || game.sealed ? null : computeRange(game.board, s3, game.lastPts, rng);
  // 置ける位置がどこにもなければ、このラウンドの3手目は普通の石（大技なし）
  game.noRoom3 = !game.sealed && ranged && !game.range3;
  // 策士の読み：③が普通の石でも、2×2の範囲を予告する（CPUが最後に打った石の近く）
  // 大技の置き場所がなくて普通の石になったときも同じ。近くに置ける場所がなければ、盤の中央に近い置ける場所
  // 縛り石のあとは、③は普通の石で、範囲は1×1（1点）
  if (!game.range3 && slot3().s === "normal" && run.chara.key === "tact") game.range3 = readRange(game.sealed ? 1 : 2);
  setRange3(game.range3);
}
// 策士の読み：普通の石の③に、k×k の範囲を付ける（CPUが最後に打った石の近く。なければ中央に近い置ける場所）
function readRange(k) {
  return computeRange(game.board, { s: "normal", r: "自", h: k, w: k, force: true }, game.lastPts, rng)
    || computeRange(game.board, { s: "normal", r: "中", h: k, w: k, force: true }, game.lastPts, rng);
}
// ③の範囲：range3V は盤の外にはみ出してよい本当の位置、range3 はそのうち盤に入っている部分
function clipRange(V) {
  if (!V) return null;
  const n = game.n, r0 = Math.max(0, V.r0), c0 = Math.max(0, V.c0), r1 = Math.min(n, V.r0 + V.h), c1 = Math.min(n, V.c0 + V.w);
  return r1 > r0 && c1 > c0 ? { r0, c0, h: r1 - r0, w: c1 - c0 } : null;
}
function setRange3(V) { game.range3V = V ? { r0: V.r0, c0: V.c0, h: V.h, w: V.w } : null; game.range3 = clipRange(game.range3V); }
const slot3 = () => {
  if (game.noRoom3 || game.sealed) return N;
  const s = mode().patterns[game.patIdx][2];
  if (s.s === "mimic") return game.mimicKey ? { s: game.mimicKey, r: "自" } : N; // 物真似師
  return s;
};
// 石の名前（効果つきの石は効果の名前）
const FX_NAME = { kui: "杭石", bomb: "爆弾石", negaeri: "寝返り石", shirokuro: "白黒二子石", matta: "待った石", kinsoku: "通行止め石", tane: "種まき石", bun: "分裂石" };
// あなたが今置けない点（結界師）
// あなたが置けない理由（結界師の結界か、CPUの待った石・通行止め石か）
const pBanWhy = p => game.pBanPattern === p ? "結界で、CPUの次の③まで、この点には置けない" : "CPUの待った石・通行止め石で、次の1手はこの点に置けない";
function pBan() {
  const s = new Set(game.pBanNext || []);
  if (game.pBanPattern != null) s.add(game.pBanPattern);
  return s;
}
const slotName = s => (s.fx ? FX_NAME[s.fx] : s.s === "normal" ? "普通の石" : SHAPE_NAME[s.s]);
// ボス：章の始めに決めて、マップに名前を出す
function curBoss() {
  if (!run.bosses) run.bosses = {};
  if (!run.bosses[run.ch]) run.bosses[run.ch] = pick(CHAPTERS[run.ch].bosses);
  return run.bosses[run.ch];
}
const slotAt = i => (i === 2 ? slot3() : mode().patterns[game.patIdx][i]);
function remaining3(board) {
  const s = slot3();
  if (!game.range3) return null;
  const ban = cpuBan();
  return placementsIn(board, s.s, game.range3).filter(m => !m.pts.some(q => ban.has(q))).length;
}
function scoreNow() { return areaScore(game.board); }

function playerTurnStart() {
  if (game.over) return;
  game.busy = false;
  if (game.hand.length === 0 && game.actionsLeft > 0) {
    game.msg = "手札がないので強制パス（終局の判定には数えない）";
    boardCallout("強制パス", "手札がない", "sub");
    game.actionsLeft--; game.idle = (game.idle || 0) + 1;
    afterPlayer();
    return;
  }
  renderGame();
}
function shapeOfCard(card) {
  if (card.key === "tsumi") return ["normal", "niko", "dango"][Math.min(game.tsumi, 2)];
  if (card.key === "kagami") return game.cpuLastKey || "normal"; // 鏡写し石：CPUが最後に打った石の形
  return CARDS[card.key].shape;
}
function curKey() {
  if (game.sel < 0) return null;
  const c = game.hand[game.sel];
  return shapeOfCard(c);
}
// 置く候補の判定
const DIRS = [[-1, 0], [0, 1], [1, 0], [0, -1]];
// 向きを示す矢印（白いふち付き）
function arrowSvg(x1, y1, x2, y2) {
  const L = Math.hypot(x2 - x1, y2 - y1) || 1, ux = (x2 - x1) / L, uy = (y2 - y1) / L, h = 20, w = 13;
  const bx = x2 - ux * h, by = y2 - uy * h;
  const head = `${x2},${y2} ${bx - uy * w},${by + ux * w} ${bx + uy * w},${by - ux * w}`;
  return `<g class="arrow"><line x1="${x1}" y1="${y1}" x2="${bx}" y2="${by}" class="aout"/><polygon points="${head}" class="aout"/><line x1="${x1}" y1="${y1}" x2="${bx}" y2="${by}" class="ain"/><polygon points="${head}" class="ain"/></g>`;
}
function step(p, d) {
  const n = game.n, r = Math.floor(p / n) + DIRS[d][0], c = (p % n) + DIRS[d][1];
  return r >= 0 && r < n && c >= 0 && c < n ? r * n + c : -1;
}
// 混ざった形の石の色の並び（pts の順に P / C）
function mixedColors(key, pts) {
  const adj = (a, b) => neighbors(a).includes(b);
  if (key === "shirokuro") return [P, C];
  if (key === "oreo" || key === "gyaku") {
    const mid = pts.find(q => pts.filter(o => o !== q).every(o => adj(q, o)));
    return pts.map(q => (q === mid) === (key === "oreo") ? C : P);
  }
  if (key === "ichimatsu") {
    // 押した点が自分の色（回転するたびに入れ替わる）
    const n = game.n, p0 = game.cursor >= 0 ? game.cursor : pts[0], par = (Math.floor(p0 / n) + p0 % n + game.oi) % 2;
    return pts.map(q => ((Math.floor(q / n) + q % n) % 2 === par ? P : C));
  }
  return pts.map(() => P);
}
// 連打石の2か所目：普通の石1つ（自殺手とコウは不可）
function previewSimple(p) {
  if (pBan().has(p)) return { bad: pBanWhy(p), pts: [p] };
  if (game.rendan === "fuji" && !(game.range3 && inRange(game.n, game.range3, p))) return { bad: "封じ石：2つ目は③の範囲の中に置く", pts: [p] };
  if (game.board.cells[p] !== EMPTY) return { bad: "石が重なる", pts: [p], occ: [p] };
  const res = placeStones(game.board, P, [p], game.meta);
  if (res.lost.includes(p)) return { bad: "置いてもすぐ取られるので打てない（自殺手）", pts: [p] };
  if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts: [p] };
  return { pts: [p], placed: [p], res, rem: remaining3(res.board) };
}
// 歩石：動かす石を選んでから、同じ行か列の空き点へ（間に石があってもよい）
function sameLine(a, p) { const n = game.n; return a !== p && (Math.floor(a / n) === Math.floor(p / n) || a % n === p % n); }
function previewMove(p) {
  if (game.moveFrom < 0 || (game.board.cells[p] === P && p !== game.moveFrom)) {
    if (game.board.cells[p] !== P) return { bad: "動かす自分の石を押す", pts: [] };
    return { pick: p, pts: [] };
  }
  const a = game.moveFrom;
  if (!sameLine(a, p)) return { bad: "動かす石と同じ行か列の空き点を押す", pts: [] };
  if (game.board.cells[p] !== EMPTY) return { bad: "石が重なる", pts: [p], occ: [p] };
  const res = mutateAndResolve(game.board, P, (nb, m) => {
    nb.cells[a] = EMPTY; nb.cells[p] = P;
    if (m && m.has(a)) {
      const rec = { ...m.get(a) };
      if (rec.grow && rec.grow.tip === a) rec.grow = { ...rec.grow, tip: p }; // 伸びる先の起点も一緒に動かす
      m.set(p, rec); m.delete(a);
    }
    return [p];
  }, game.meta);
  if (res.lost.includes(p)) return { bad: "動かすとすぐ取られるので動かせない", pts: [p] };
  if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので動かせない（コウ）", pts: [p] };
  return { pts: [p], placed: [p], res, rem: remaining3(res.board), moveFrom: a };
}
function preview(p) {
  if (p < 0) return null;
  const r0 = previewInner(p);
  if (r0 && !r0.bad && pBan().size) {
    const pts = r0.sandan ? [] : (r0.placed || r0.pts || []);
    if (pts.some(q => pBan().has(q))) return { bad: pBanWhy(pts.find(q => pBan().has(q))), pts };
  }
  return r0;
}
function previewInner(p) {
  if (p < 0) return null;
  if (game.rendan) return previewSimple(p);
  if (game.sel < 0) return null;
  const key = curKey(), n = game.n;
  const r = Math.floor(p / n), c = p % n;
  const card = game.hand[game.sel];
  const def = CARDS[card.key];
  // 石工の重ね置き：使えない石（2026-12-17）
  if (game.kasane) { const why = kasaneBlock(card); if (why) return { bad: why, pts: [] }; }
  if (def.action === "ayumi") return previewMove(p);
  // 崩し石：自分の石を1つ取り除く（取られた扱いにはしない）
  if (def.action === "kuzushi") {
    if (game.board.cells[p] !== P) return { bad: "取り除く自分の石を押す", pts: [] };
    const res = mutateAndResolve(game.board, P, (nb, m) => { nb.cells[p] = EMPTY; if (m) m.delete(p); return []; }, game.meta);
    if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので取り除けない（コウ）", pts: [] };
    return { pts: [], placed: [], res, rem: remaining3(res.board), kuzushi: p, markX: p };
  }
  // 立入禁止石：空き点を1つ、この局の間CPUが置けない点にする
  if (def.action === "kinshi") {
    if (game.board.cells[p] !== EMPTY) return { bad: "空き点を押す", pts: [] };
    if (cpuBan().has(p)) return { bad: "すでにCPUが置けない点", pts: [] };
    const res = { board: cloneBoard(game.board), meta: game.meta, captured: [], lost: [], events: [] };
    return { pts: [], placed: [], res, rem: remaining3(game.board), kinshi: p, markX: p };
  }
  // 土台石に普通の石を重ねる：上下左右の空き点すべてに置く
  if (card.key === "normal" && game.board.cells[p] === P && game.meta.get(p) && game.meta.get(p).dodai) {
    const empt = neighbors(p).filter(q => game.board.cells[q] === EMPTY && !pBan().has(q));
    if (!empt.length) return { bad: "土台石の上下左右に空き点がない", pts: [] };
    const res = mutateAndResolve(game.board, P, (nb, m) => {
      empt.forEach(q => (nb.cells[q] = P));
      if (m) { const r = { ...m.get(p) }; delete r.dodai; r.label = ""; m.set(p, r); }
      return empt;
    }, game.meta);
    if (empt.some(q => res.lost.includes(q))) return { bad: "置くとすぐ取られるので打てない（自殺手）", pts: empt };
    if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts: empt };
    return { pts: empt, placed: empt, res, rem: remaining3(res.board), dodaiAt: p };
  }
  if (def.action === "kumotsu") return { bad: "仕切り直し石は置かない。「使う」を押す", pts: [] };
  if (def.effect === "sandan") {
    const area = [];
    for (let dr = -1; dr <= 1; dr++) for (let dc = -1; dc <= 1; dc++) {
      const rr = r + dr, cc = c + dc;
      if (rr >= 0 && rr < n && cc >= 0 && cc < n && game.board.cells[rr * n + cc] === EMPTY) area.push(rr * n + cc);
    }
    if (!area.length) return { bad: "周りに空き点がない", pts: [] };
    // 空き点が3つ以下なら置く場所は決まるので、コウをここで調べる
    if (area.length <= 3 && game.history.has(boardKey(placeStones(game.board, P, area, game.meta).board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts: area };
    return { pts: [], sandan: area, center: p };
  }
  let pts, skip = [];
  if (card.key === "shirokuro") {
    // 白黒二子石：押した点に黒、回転で選んだ向き（上・右・下・左）の隣に白
    const q = step(p, game.oi % 4);
    if (q < 0) return { bad: "盤からはみ出す", pts: [p] };
    pts = [p, q];
    const occ = pts.filter(x => game.board.cells[x] !== EMPTY);
    if (occ.length) return { bad: "石が重なる", pts, occ };
  } else if (card.key === "tsumi") {
    // 積み石：石がある点と盤の外は飛ばして、置ける点にだけ置く
    const o = orients(key).all[game.oi];
    for (const [dr, dc] of o.cells) {
      const rr = r + dr - o.ar, cc = c + dc - o.ac;
      if (rr < 0 || rr >= n || cc < 0 || cc >= n) continue;
      const q = rr * n + cc;
      if (game.board.cells[q] === EMPTY) (pts = pts || []).push(q); else skip.push(q);
    }
    if (!pts) return { bad: "置ける点がない", pts: [], skip };
  } else {
    pts = pointsFor(n, key, game.oi, r, c);
    if (!pts) return { bad: "盤からはみ出す", pts: [] };
    if (game.kasane) {
      // 重ね置き：自分の石と重なる点は飛ばして、空いている点にだけ置く。相手の石とは重ねられない
      const opp = pts.filter(q => game.board.cells[q] !== EMPTY && game.board.cells[q] !== P);
      if (opp.length) return { bad: "相手の石と重なる（重ね置きは自分の石とだけ重ねられる）", pts, occ: opp };
      skip = pts.filter(q => game.board.cells[q] === P);
      pts = pts.filter(q => game.board.cells[q] === EMPTY);
      if (!pts.length) return { bad: "置ける点がない", pts: [], skip };
    } else {
      const occ = pts.filter(q => game.board.cells[q] !== EMPTY);
      if (occ.length) return { bad: "石が重なる", pts, occ };
    }
  }
  if (game.kasane && game.reserve <= 0) return { bad: "気合がないので「重ね置き」は使えない（普通の石を2回打つと1つ貯まる）", pts };
  if (CARDS[card.key].needNormal && !game.hand.some((h, i) => i !== game.sel && h.key === "normal"))
    return { bad: "手札に普通の石がないと使えない", pts };
  // 盤を書き換える効果（跳ね石・オセロ・寝返り石・入れ替え石・染め石）
  const eff = def.effect;
  if (eff === "mixed") {
    const cols = mixedColors(card.key, pts);
    const mine = pts.filter((q, i) => cols[i] === P);
    const res = mutateAndResolve(game.board, P, (nb, m) => {
      pts.forEach((q, i) => {
        nb.cells[q] = cols[i];
        if (card.key === "gyaku" && cols[i] === C && m) m.set(q, { fake: true, label: "偽" });
      });
      return pts.slice();
    }, game.meta);
    if (mine.every(q => res.lost.includes(q))) return { bad: "置いてもすぐ取られるので打てない（自殺手）", pts };
    if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts };
    return { pts, placed: pts, res, rem: remaining3(res.board), skip, cols };
  }
  if (["hane", "othello", "negaeri", "irekae", "some"].includes(eff)) {
    const d = game.oi % 4, info = { extra: [], conv: [] };
    let placed = pts.slice();
    const res = mutateAndResolve(game.board, P, nb => {
      pts.forEach(q => (nb.cells[q] = P));
      const touched = pts.slice();
      if (eff === "hane") {
        let q = step(pts[0], d), k = 0;
        while (q >= 0 && nb.cells[q] === C) { q = step(q, d); k++; }
        if (k > 0 && q >= 0 && nb.cells[q] === EMPTY) { nb.cells[q] = P; info.extra.push(q); touched.push(q); placed.push(q); }
      } else if (eff === "othello") {
        const mid = (pts[0] + pts[1]) / 2;
        if (nb.cells[mid] === C && !markedAt(mid)) { nb.cells[mid] = P; info.conv.push(mid); touched.push(mid); }
      } else if (eff === "negaeri") {
        const q = step(pts[0], d);
        if (q >= 0 && nb.cells[q] === C && !markedAt(q)) { nb.cells[q] = P; info.conv.push(q); touched.push(q); }
      } else if (eff === "irekae") {
        const q = step(pts[0], d);
        if (q >= 0 && nb.cells[q] === C && !markedAt(q)) { nb.cells[pts[0]] = C; nb.cells[q] = P; info.conv.push(q); touched.push(q); placed = [q]; }
      } else if (eff === "some") {
        const seen = new Set();
        for (const q of neighbors(pts[0])) {
          if (nb.cells[q] !== C || seen.has(q)) continue;
          const g = group(nb, q);
          g.stones.forEach(s => seen.add(s));
          if (g.stones.length <= 2 && !g.stones.some(markedAt)) g.stones.forEach(s => { nb.cells[s] = P; info.conv.push(s); touched.push(s); });
        }
      }
      return touched;
    }, game.meta);
    if (placed.every(q => res.lost.includes(q))) return { bad: "置いてもすぐ取られるので打てない（自殺手）", pts };
    if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts };
    return { pts, placed, res, rem: remaining3(res.board), skip, ...info };
  }
  // 取られない石は、置いた瞬間から守られている（囲まれた点に置いても残る）
  const res = placeStones(game.board, P, pts, withGuards(card, pts));
  if (pts.every(q => res.lost.includes(q))) return { bad: "置いてもすぐ取られるので打てない（自殺手）", pts };
  if (game.history.has(boardKey(res.board))) return { bad: "同じ盤面に戻るので打てない（コウ）", pts };
  return { pts, placed: pts, res, rem: remaining3(res.board), skip };
}
function canPlaceAnywhere(card) {
  const def = CARDS[card.key];
  if (card.key === "tsumi" || def.effect === "sandan") return game.board.cells.some(v => v === EMPTY);
  if (def.action === "kumotsu") return game.hand.length > 1;
  if (def.action === "kuzushi") return game.board.cells.some(v => v === P);
  if (def.action === "kinshi") { const b = cpuBan(); return game.board.cells.some((v, q) => v === EMPTY && !b.has(q)); }
  if (def.action === "ayumi") return game.board.cells.some((v, p) => v === P && game.board.cells.some((w, q) => w === EMPTY && sameLine(p, q)));
  return placementsIn(game.board, shapeOfCard(card), null).length > 0;
}
// 重ね置きなら置ける形があるか（盤の中に収まり、相手の石と重ならず、空いている点が1つはある。石の有無だけで見る）
function canKasaneAnywhere(card) {
  if (kasaneBlock(card)) return false;
  const key = shapeOfCard(card), n = game.n, nOi = key === "taisho" ? 1 : orients(key).all.length;
  for (let oi = 0; oi < nOi; oi++) for (let p = 0; p < n * n; p++) {
    const pts = pointsFor(n, key, oi, Math.floor(p / n), p % n);
    if (!pts || pts.some(q => game.board.cells[q] !== EMPTY && game.board.cells[q] !== P)) continue;
    if (pts.some(q => game.board.cells[q] === EMPTY)) return true;
  }
  return false;
}
function playerPlace() {
  if (game.busy || game.over || game.cursor < 0) return;
  if (game.rendan) return rendanSecond();
  if (game.sel < 0) return;
  const pv0 = preview(game.cursor);
  if (pv0 && pv0.pick !== undefined) { game.moveFrom = pv0.pick; game.cursor = -1; game.msg = "歩石：動かす先（同じ行か列の空き点）を押す。ほかの自分の石を押すと選び直せる"; renderGame(); return; }
  // 散弾石：3×3の空き点からランダムに3つ
  let pv = pv0;
  if (pv && pv.sandan) {
    const chosen = shuffle(pv.sandan.filter(q => !pBan().has(q)), rng).slice(0, 3);
    const res = placeStones(game.board, P, chosen, game.meta);
    pv = game.history.has(boardKey(res.board)) ? { bad: "同じ盤面に戻るので打てない（コウ）" } : { pts: chosen, placed: chosen, res };
  }
  if (!pv || pv.bad) { game.msg = pv ? pv.bad : ""; renderGame(); return; }
  const card = game.hand[game.sel], def = CARDS[card.key];
  game.hand.splice(game.sel, 1);
  let note = "";
  if (def.needNormal) {
    const i = game.hand.findIndex(h => h.key === "normal");
    game.exile.push(game.hand.splice(i, 1)[0]);
    note += "普通の石1枚を生贄にした。";
  }
  if (card.key === "souji") {
    let i = game.draw.findIndex(d => d.key === "normal"), from = game.draw;
    if (i < 0) { i = game.discard.findIndex(d => d.key === "normal"); from = game.discard; }
    // 山にも捨て札にもなければ、手札から（2026-12-15 作者の判断）
    if (i < 0) { i = game.hand.findIndex(d => d.key === "normal"); from = game.hand; }
    if (i >= 0) { game.exile.push(from.splice(i, 1)[0]); note += from === game.hand ? "手札の普通の石を1枚除外した。" : "普通の石を1枚除外した。"; }
  }
  if (card.key === "seicho") game.uses[card.id] = (game.uses[card.id] || 0) + 1;
  { const lk = card.key + (game.kasane ? "(重ね置き)" : ""); game.log.used[lk] = (game.log.used[lk] || 0) + 1; if (game.kasane) game.log.res_used++; }
  if (game.kasane) { game.reserve--; note += "気合を1つ使って、重ね置きした。"; }
  else if (card.key === "normal" && game.reserve < RESERVE_MAX) {
    game.reserveStep++;
    if (game.reserveStep >= RESERVE_STEP) { game.reserveStep = 0; game.reserve++; note += `${resInfo().name}が1つ貯まった。`; }
  }
  if (def.exile) game.exile.push(card); else game.discard.push(card);
  game.animUse = { id: card.id, pts: (pv.placed || pv.pts || []).slice() };
  applyPlace(P, pv.placed || pv.pts, pv.res);
  note += handleEvents(pv.res.events, P);
  note += applyAcroEffect(card, pv);
  note += applyEffect(card, pv.pts, pv.res);
  if (card.plus && game.reserve < RESERVE_MAX) { game.reserve++; note += `＋：${resInfo().name}が1つ貯まった。`; }
  game.msg = (pv.res.captured.length ? `石を${pv.res.captured.length}つ取った。` : "") + (pv.res.lost.length ? `自分の石が${pv.res.lost.length}つ取られた。` : "") + note;
  if (game.cpu.trait === "mimic" && card.key !== "normal") {
    const k = shapeOfCard(card);
    if (k !== "normal" && SHAPES[k]) {
      game.mimicKey = k; game.noRoom3 = false;
      setRange3(computeRange(game.board, { s: k, r: "自" }, game.lastPts, rng));
      if (!game.range3) { game.noRoom3 = true; }
      game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
      game.msg += ` 鏡写し：CPUの③が${SHAPE_NAME[k]}になった！`;
    }
  }
  game.sel = -1; game.kasane = false; game.cursor = -1; game.oi = 0; game.descNote = ""; game.moveFrom = -1;
  // 連打石：続けて2か所目を置く（手数はまだ減らさない）
  if (def.effect === "rendan") {
    game.rendan = "rendan";
    if (game.board.cells.some((v, q) => v === EMPTY && !previewSimple(q).bad)) { game.msg += " 連打石：もう1か所に置く"; renderGame(); return; }
    game.rendan = false;
    game.msg += " 連打石：2か所目に置ける点がない。";
  }
  // 封じ石：③の範囲の中に置いたら、範囲の中にもう1つ
  if (def.effect === "fuji" && game.fujiExtra) {
    game.fujiExtra = false; game.rendan = "fuji";
    if (game.board.cells.some((v, q) => v === EMPTY && !previewSimple(q).bad)) { game.msg += " 封じ石：③の範囲の中に、もう1つ置ける"; renderGame(); return; }
    game.rendan = false;
    game.msg += " 封じ石：範囲の中にもう置ける点がない。";
  }
  // 予約石：続けて予約する点を選ぶ（手数はまだ減らさない）
  if (def.effect === "yoyaku" && game.board.cells[pv.placed[0]] === P) {
    game.rendan = "yoyaku";
    if (game.board.cells.some((v, q) => v === EMPTY && !previewSimple(q).bad)) { game.msg += " 予約石：予約する点（空き点）を押す"; renderGame(); return; }
    game.rendan = false;
    game.msg += " 予約石：予約できる点がない。";
  }
  if (!(def.effect === "hayauchi" || def.action === "ayumi")) game.actionsLeft--;
  afterPlayer();
}
function rendanSecond() {
  const pv = previewSimple(game.cursor);
  if (pv.bad) { game.msg = pv.bad; renderGame(); return; }
  if (game.rendan === "yoyaku") {
    if (game.pending.some(s => s.p === game.cursor)) { game.msg = "その点はもう予約してある"; renderGame(); return; }
    game.pending.push({ p: game.cursor, at: game.pTurn + 1, rsv: true });
    game.msg = "予約石：予約した。次の自分の手番の終わりに、空いていれば石が置かれる。";
    game.rendan = false; game.cursor = -1;
    game.actionsLeft--;
    afterPlayer();
    return;
  }
  applyPlace(P, pv.placed, pv.res);
  const ev = handleEvents(pv.res.events, P);
  game.lastPts[P] = [...(game.lastPts[P] || []), ...pv.placed];
  game.msg = (game.rendan === "fuji" ? "封じ石：範囲の中にもう1つ置いた。" : "連打石：2か所目を置いた。") + (game.blocked3 ? "③を封じた！" : "") + (pv.res.captured.length ? `石を${pv.res.captured.length}つ取った。` : "") + ev;
  game.rendan = false; game.cursor = -1;
  game.actionsLeft--;
  afterPlayer();
}
// 軽業師の石の、置いたあとの効果
function applyAcroEffect(card, pv) {
  const def = CARDS[card.key];
  let note = "";
  if (def.effect === "tobiishi" && game.reserve < 2) { game.reserve++; note += `身軽石：${resInfo().name}が1つ増えた。`; }
  if (def.effect === "draw1") {
    const c = drawOne(); if (c) { if (addToHand(c)) note += `${def.name}：${cardName(c.key)}を1枚引いた。`; else { note += game.fullNote; game.fullNote = ""; } }
  }
  if (def.effect === "hayauchi") { game.hayauchiCont = true; note += "早打ち石：CPUの手番を挟まず、続けてもう1手打てる（この手は3手に数えない）。"; }
  if (def.effect === "sakiokuri") { game.keepN = (game.keepN || 0) + 1; note += game.keepN > 1 ? `先送り石：この手札の終わりに${game.keepN}枚まで持ち越せる。` : "先送り石：この手札の終わりに1枚を持ち越せる。"; }
  if (pv.extra && pv.extra.length) note += "跳ね石：壁を飛び越えて、もう1つ置いた。";
  if (pv.conv && pv.conv.length) fxFlip(pv.conv);
  if (pv.conv && pv.conv.length) note += def.effect === "irekae" ? "相手の石と入れ替えた。" : `相手の石を${pv.conv.length}つ自分の色に変えた。`;
  if (def.effect === "sandan") note += `散弾石：${pv.placed.length}か所に置いた。`;
  if (def.action === "ayumi") { game.hayauchiCont = true; note += "歩石：石を動かした（3手に数えない。続けて打てる）。"; }
  if (pv.kuzushi !== undefined) note += "崩し石：自分の石を1つ取り除いた。";
  if (pv.kinshi !== undefined) { game.noEntry.add(pv.kinshi); note += "立入禁止石：この局の間、CPUはその点に置けない。"; }
  if (pv.dodaiAt !== undefined) note += `土台石：上下左右に${pv.placed.length}つ置いた。`;
  if (game.inkyoNote) { note += game.inkyoNote; game.inkyoNote = ""; }
  note += applyTactEffect(card, pv);
  return note;
}
// 策士の石の、置いたあとの効果
function applyTactEffect(card, pv) {
  const def = CARDS[card.key], n = game.n;
  const alive = (pv.placed || pv.pts || []).filter(q => game.board.cells[q] === P);
  const p = alive[0];
  const in3 = alive.some(q => game.range3 && inRange(n, game.range3, q));
  let note = "";
  switch (def.effect) {
    case "fuji":
      if (in3) game.fujiExtra = true;
      break;
    case "yomisuji":
      if (in3) { const c = drawOne(); if (c) { if (addToHand(c)) note += `読み筋石：${cardName(c.key)}を1枚引いた。`; else { note += game.fullNote; game.fullNote = ""; } } }
      break;
    case "ashidome": game.nerfNext = true; note += "足止め石：CPUの次の1手は普通の石1つになる。"; break;
    case "matta":
      if (p !== undefined) neighbors(p).forEach(q => game.banNext.add(q));
      note += "待った石：CPUの次の手は、この石の上下左右に置けない。"; break;
    case "kinsoku":
      if (p !== undefined) {
        const r = Math.floor(p / n), c = p % n;
        for (let dr = -1; dr <= 1; dr++) for (let dc = -1; dc <= 1; dc++) {
          const rr = r + dr, cc = c + dc;
          if (rr >= 0 && rr < n && cc >= 0 && cc < n) game.banNext.add(rr * n + cc);
        }
      }
      note += "通行止め石：CPUの次の手は、この周り3×3に置けない。"; break;
    case "yudo":
      if (p !== undefined && game.range3) {
        const R = game.range3V || game.range3, r = Math.floor(p / n), c = p % n;
        // この石を中心にする。盤からはみ出す分は範囲から削る（5×5を隅に寄せると3×3になる）
        setRange3({ r0: r - Math.floor((R.h - 1) / 2), c0: c - Math.floor((R.w - 1) / 2), h: R.h, w: R.w });
        game.blocked3 = remaining3(game.board) === 0;
        note += "誘導石：③の範囲を動かした。" + (game.blocked3 ? "③はもう置けない！" : "");
      } else note += "誘導石：動かす③の範囲がない。";
      break;
    case "trap":
      if (p !== undefined) game.meta.set(p, { ...(game.meta.get(p) || {}), trap: def.trap, label: { wana: "罠", jirai: "爆", noroi: "呪", hofuku: "報" }[def.trap], seq: game.seqN++ });
      break;
    case "kekkai":
      if (p !== undefined) game.meta.set(p, { ...(game.meta.get(p) || {}), kekkai: true, label: "聖", seq: game.seqN++ });
      break;
    case "fuin":
      game.sealed = true; game.noRoom3 = false; setRange3(readRange(1));
      game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
      note += "縛り石：この局の間、CPUの③は普通の石になり、範囲は1点だけになる。"; break;
    case "nottori": game.hijack = true; note += "乗っ取り石：CPUの次の③は、あなたの色で置かれる。"; break;
    case "kagami": note += `鏡写し石：${shapeOfCard(card) === "normal" ? "普通の石" : SHAPE_NAME[shapeOfCard(card)]}として置いた。`; break;
  }
  return note;
}
// CPUが今置けない点
function cpuBan() {
  const ban = new Set(game.banNext);
  for (const [p, rec] of game.meta.entries()) if (rec.kekkai && game.board.cells[p] === P) neighbors(p).forEach(q => ban.add(q));
  if (game.board.cursed) game.board.cursed.forEach(q => ban.add(q));
  if (game.noEntry) game.noEntry.forEach(q => ban.add(q));
  return ban;
}
// 爆弾魔：爆弾石が取られたとき、その上下左右のあなたの石を1つ取る（守られた石は除く。連の小さい石から）
// 盤上で印のついている石（特殊石）か。色を変える・入れ替える効果の対象にならない
function markedAt(q) {
  const rec = game.meta.get(q), v = game.board.cells[q];
  if (!rec) return false;
  if (v === C) return !!(rec.fake || rec.label || rec.bomb || rec.perm || rec.cgrow);
  return !!(metaLabel(rec) || rec.shield || rec.armor || rec.perm);
}
// 爆弾石の爆発：取られた点 p の上下左右にある victim の色の石を、1つずつすべて取る（取った石も含む）
// 取られた石の効果（罠・復活・爆弾など）も出るので、爆弾石が隣にあれば連鎖する
function explode(p, victim) {
  const b = game.board, ev = [], removed = [];
  const targets = neighbors(p).filter(q => b.cells[q] === victim);
  const who = victim === P ? "あなた" : "CPU";
  if (!targets.length) return `爆弾石が爆発したが、隣に${who}の石がなかった。`;
  let dollUsed = false;
  for (const q of targets) {
    if (b.cells[q] !== victim) continue;
    let target = q;
    // 身代わり人形のある連なら、人形が身代わりになる（1回の爆発で1回まで）
    if (!dollUsed && !isGuarded(game.meta.get(q))) {
      const doll = group(b, q).stones.find(s => s !== q && game.meta.get(s) && game.meta.get(s).doll && !isGuarded(game.meta.get(s)));
      if (doll !== undefined) { target = doll; dollUsed = true; }
    }
    removed.push(...removeGroup(b, [target], game.meta, ev));
  }
  game.history.add(boardKey(b));
  if (game.marks) game.marks = { ...game.marks, [victim === P ? "lost" : "captured"]: [...(game.marks[victim === P ? "lost" : "captured"] || []), ...removed] };
  fxRing(p, "boom");
  boardCallout("爆発！", removed.length ? `${who}の石が${removed.length}つ取られた` : "", victim === P ? "cpu" : "you");
  return "爆弾石が爆発！" + (removed.length ? `${who}の石が${removed.length}つ取られた。` : "") + handleEvents(ev, victim === P ? C : P);
}
const explodeBomb = p => explode(p, P);
// 罠の石が取られたとき（CPUが取った）
function springTrap(e) {
  const n = game.n, b = game.board;
  if (e.kind === "wana") { game.skipCpu++; fxRing(e.p, "you"); fxText(e.p, "罠", "you"); return "罠石にかかった！ CPUの次の1手が飛ぶ。"; }
  if (e.kind === "noroi") {
    b.cursed = new Set([...(b.cursed || []), e.p]);
    fxRing(e.p, "curse"); boardCallout("呪い！", "その点はあなたの地になった", "you");
    return "呪い石：その点は終局までCPUが置けない、あなたの地になった。";
  }
  // 取ったCPUの石の効果（爆弾石など）も出す
  let after = "";
  const take = pts => {
    const ev = [], removed = [];
    for (const q of pts) if (b.cells[q] === C) removed.push(...removeGroup(b, [q], game.meta, ev));
    game.history.add(boardKey(b));
    after = handleEvents(ev, P);
    return removed.length;
  };
  if (e.kind === "jirai") return explode(e.p, C);
  if (e.kind === "hofuku") {
    let best = null; const seen = new Set();
    for (let q = 0; q < n * n; q++) {
      if (b.cells[q] !== C || seen.has(q)) continue;
      const g = group(b, q); g.stones.forEach(s => seen.add(s));
      if (!best || g.libs < best.libs || (g.libs === best.libs && g.stones.length > best.stones.length)) best = g;
    }
    const k = best ? take(best.stones) : 0;
    fxRing(e.p, "you"); boardCallout("報復！", k ? `CPUの石を${k}つ取った` : "取れる石がなかった", "you");
    return (k ? `報復石！ CPUの石を${k}つ取った。` : "報復石：取れるCPUの石がなかった。") + after;
  }
  return "";
}
// 偽の石（逆オレオ）にCPUの石がつながっていれば、その連（4つ以下）を自分の色に変える
function convertFakes() {
  const b = game.board; let note = "", any = false;
  for (const [p, rec] of [...game.meta.entries()]) {
    if (!rec.fake) continue;
    if (b.cells[p] !== C) { game.meta.delete(p); continue; }
    const g = group(b, p);
    const real = g.stones.filter(s => !(game.meta.get(s) && game.meta.get(s).fake));
    if (!real.length || real.some(markedAt)) continue;
    if (g.stones.length > 4) continue;
    g.stones.forEach(s => { b.cells[s] = P; const r = game.meta.get(s); if (r && r.fake) game.meta.delete(s); });
    fxFlip(g.stones); fxText(g.stones[0], "偽の石", "you");
    note += `偽の石：CPUの石${g.stones.length}つがあなたの色に変わった！`; any = true;
  }
  if (any) {
    // 色が変わって呼吸点のなくなったCPUの連を取る
    const res = mutateAndResolve(b, P, () => [...Array(b.n * b.n).keys()].filter(q => b.cells[q] === P), game.meta);
    game.board = res.board; game.meta = res.meta;
    game.history.add(boardKey(game.board));
    note += handleEvents(res.events, P);
  }
  return note;
}
// 仕切り直し石：手札を1枚除外して、残りを捨てて5枚引き直す
function useKumotsu() {
  const card = game.hand[game.sel];
  const others = game.hand.filter((h, i) => i !== game.sel);
  modal(`<h3>仕切り直し石：除外する石を1つ選ぶ</h3><p class="note">選んだ石はこの局の間だけ除外され、残りの手札は捨てて、新しく5枚引く。</p><div class="dellist">${others.map(h => `<button data-id="${h.id}">${shapeSvg(CARDS[h.key].shape, 22)}${cardLabel(h)}</button>`).join("")}</div>`, [{ label: "やめる" }]);
  $("#modal").querySelectorAll("[data-id]").forEach(el => el.onclick = () => {
    $("#modal").hidden = true;
    const victim = game.hand.find(h => h.id === +el.dataset.id);
    game.hand = game.hand.filter(h => h !== victim && h !== card);
    game.exile.push(victim); game.discard.push(card, ...game.hand); game.hand = [];
    refillTo(5);
    game.msg = `仕切り直し石：${cardLabel(victim)}を除外して、手札を引き直した。` + (game.inkyoNote || ""); game.inkyoNote = "";
    game.sel = -1; game.cursor = -1; game.last = null; game.marks = null;
    // 3手のうちに数えず、CPUも応じない（そのままあなたの番が続く）
    game.msg += " この手は3手に数えない。";
    renderGame();
  });
}
function applyPlace(color, pts, res) {
  game.board = res.board;
  if (res.meta) game.meta = res.meta;
  game.history.add(boardKey(res.board));
  game.lastPts[color] = pts;
  game.last = { color, pts };
  game.marks = { captured: res.captured, lost: res.lost };
  game.passCount = 0; game.idle = 0;
  game.moves++;
  game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
}
// 置く石の守り（取りの判定の前に付ける）
function withGuards(card, pts) {
  const m = new Map(game.meta), eff = CARDS[card.key].effect;
  const add = (p, rec) => m.set(p, { ...(m.get(p) || {}), ...rec });
  if (eff === "perm") pts.forEach(p => add(p, { perm: true, label: card.key === "daikoku" ? "柱" : "杭" }));
  if (eff === "kusabi") pts.forEach(p => add(p, { perm: true, kusabi: true, label: "楔" }));
  if (eff === "yoroi") pts.forEach(p => add(p, { armor: true, label: "鎧" }));
  if (eff === "konjo") pts.forEach(p => add(p, { konjo: true, konjoUntil: game.pTurn + 1, label: "根" }));
  if (eff === "tate") pts.forEach(p => [p, ...neighbors(p).filter(q => game.board.cells[q] === P)].forEach(q => add(q, { shield: true, shieldUntil: game.pTurn + 1 })));
  return m;
}
// 置いた石に効果を付ける（形のまま置いたときだけ）
function applyEffect(card, pts, res) {
  const def = CARDS[card.key], alive = pts.filter(p => game.board.cells[p] === P);
  const set = (p, rec) => game.meta.set(p, { ...(game.meta.get(p) || {}), ...rec, seq: game.seqN++ });
  let note = "";
  if (card.key === "tsumi") { game.tsumi++; note += `積み石：次は${["1つ", "二子", "団子"][Math.min(game.tsumi, 2)]}。`; }
  if (!alive.length) return note;
  const p = alive[0];
  switch (def.effect) {
    case "perm": alive.forEach(q => set(q, { perm: true, label: card.key === "daikoku" ? "柱" : "杭" })); break;
    case "kusabi": set(p, { perm: true, kusabi: true, label: "楔" }); break;
    case "yoroi": set(p, { armor: true, label: "鎧" }); break;
    case "konjo": set(p, { konjo: true, konjoUntil: game.pTurn + 1, label: "根" }); break;
    case "tate": {
      const targets = [p, ...neighbors(p).filter(q => game.board.cells[q] === P)];
      targets.forEach(q => set(q, { shield: true, shieldUntil: game.pTurn + 1 }));
      note += `盾石：${targets.length}つの石を守る。`;
      break;
    }
    case "doll": set(p, { doll: true, label: "身" }); break;
    case "tane": set(p, { seed: true, label: "復" }); break;
    case "tanemaki": set(p, { timer: { type: "tanemaki", placed: game.pTurn } }); break;
    case "dodai": set(p, { dodai: true, label: "土" }); break;
    case "bunretsu": set(p, { timer: { type: "bunretsu", placed: game.pTurn, times: 0 } }); break;
    case "nobi": set(p, { grow: { type: "nobi", dir: game.oi % 4, tip: p, left: 4 } }); break;
    case "tsuru": set(p, { grow: { type: "tsuru", tip: p, left: 4 } }); break;
    case "ishizue": {
      const g = group(game.board, p);
      if (g.stones.length >= 4) { const c = drawOne(); if (c) { if (addToHand(c)) note += `礎石：${cardName(c.key)}を1枚引いた。`; else { note += game.fullNote; game.fullNote = ""; } } }
      break;
    }
  }
  return note;
}
function neighbors(p) {
  const n = game.n, r = Math.floor(p / n), c = p % n, out = [];
  if (r > 0) out.push(p - n); if (r < n - 1) out.push(p + n); if (c > 0) out.push(p - 1); if (c < n - 1) out.push(p + 1);
  return out;
}
function drawOne() {
  for (let guard = 0; guard < 200; guard++) {
    if (!game.draw.length) { if (!game.discard.length) return null; game.draw = shuffle(game.discard, rng); game.discard = []; (game.animEvents = game.animEvents || []).push({ type: "reshuffle" }); }
    const c = game.draw.pop();
    if (c.key === "inkyo") { game.exile.push(c); game.inkyoNote = "隠居石が除外されて、代わりに引いた。"; continue; }
    return c;
  }
  return null;
}
// 取りの判定で起きたこと（守った、鎧が外れた、人形、種）
function handleEvents(events, mover) {
  let note = "";
  for (const e of events || []) {
    if (e.type === "guard") { note += "守った！"; fxText(e.p, "守った", mover === C ? "you" : "cpu"); }
    else if (e.type === "armor") {
      note += "鎧が外れた！"; fxText(e.p, "鎧が外れた", "you"); fxRing(e.p, "you");
      // 2026-12-14：鎧が外れた石は、次の自分の手番の終わりに呼吸点がなければ取られる（囲まれたまま残り続けないように）
      const ar = game.meta.get(e.p); if (ar) game.meta.set(e.p, { ...ar, armorBroken: true });
    }
    else if (e.type === "doll") { note += "身代わり人形が身代わりになった！"; fxText(e.p, "身代わり", "you"); fxRing(e.p, "you"); }
    // 罠・爆弾は、誰に取られても（自分の白黒二子石などで取らせても）発動する
    else if (e.type === "trap") note += springTrap(e);
    else if (e.type === "bomb") note += explodeBomb(e.p);
    else if (e.type === "seed") { game.pending.push({ p: e.p, at: mover === P ? game.pTurn + 1 : game.pTurn }); note += "種が残った。"; fxText(e.p, "復活の種が残った", "you"); }
  }
  if ((events || []).some(e => e.type === "trap")) game.history.add(boardKey(game.board));
  return [...new Set(note.split("！"))].join("！").replace(/！！+/g, "！");
}
// 自動で石を置く（伸び石など）。置けたら true
function autoPlace(p, src, label) {
  if (game.board.cells[p] !== EMPTY) return false;
  const res = placeStones(game.board, P, [p], game.meta);
  if (res.lost.includes(p) || game.history.has(boardKey(res.board))) return false;
  game.board = res.board; game.meta = res.meta;
  game.history.add(boardKey(res.board));
  game.autoPts.push(p);
  fxGrow(p, src, label || "", P);
  if (res.captured.length) game.autoNote += `石を${res.captured.length}つ取った。`;
  game.autoNote += handleEvents(res.events, P);
  return true;
}
// 自分の手番の終わりの処理
function endPlayerTurn() {
  game.pBanNext = null;
  const t = game.pTurn;
  game.autoPts = []; game.autoNote = "";
  // 復活石の芽
  game.pending = game.pending.filter(s => {
    if (s.at > t) return true;
    if (autoPlace(s.p, null, s.rsv ? "予約" : "復活")) game.autoNote += s.rsv ? "予約した点に石が置かれた。" : "復活石から石が生えた。";
    else if (s.rsv) game.autoNote += "予約した点に置けなかった。";
    return false;
  });
  const entries = [...game.meta.entries()].sort((a, b) => (a[1].seq || 0) - (b[1].seq || 0));
  for (const [p, rec0] of entries) {
    const rec = game.meta.get(p);
    if (!rec || game.board.cells[p] !== P) continue;
    if (rec.timer && rec.timer.type === "tanemaki" && t === rec.timer.placed + 2) {
      const cand = neighbors(p).filter(q => game.board.cells[q] === EMPTY);
      if (cand.length && autoPlace(pick(cand), p, "種まき")) game.autoNote += "種まき石から石が生えた。";
      game.meta.set(p, { ...game.meta.get(p), timer: null });
    }
    if (rec.timer && rec.timer.type === "bunretsu" && t > rec.timer.placed && (t - rec.timer.placed) % 3 === 0 && rec.timer.times < 3) {
      const cand = neighbors(p).filter(q => game.board.cells[q] === EMPTY);
      let ok = false;
      if (cand.length) ok = autoPlace(pick(cand), p, "分裂");
      if (ok) game.autoNote += "分裂石が増えた。";
      const r2 = game.meta.get(p);
      if (r2) game.meta.set(p, { ...r2, timer: { ...rec.timer, times: rec.timer.times + 1 } });
    }
    if (rec.grow && rec.grow.left > 0) {
      const g = rec.grow, n = game.n;
      // 一番先の石が取られていたら、元の石から自分の石がつながっている先から伸びる（取られた跡に置かれた相手の石を飛び越えない）
      let tip = g.tip;
      if (game.board.cells[tip] !== P) {
        tip = p;
        if (g.type === "nobi") for (let q = step(p, g.dir); q >= 0 && game.board.cells[q] === P; q = step(q, g.dir)) tip = q;
      }
      let next = -1;
      if (g.type === "nobi") {
        const r = Math.floor(tip / n), c = tip % n;
        const [dr, dc] = [[-1, 0], [0, 1], [1, 0], [0, -1]][g.dir];
        const rr = r + dr, cc = c + dc;
        if (rr >= 0 && rr < n && cc >= 0 && cc < n) next = rr * n + cc;
      } else {
        const cand = neighbors(tip).filter(q => game.board.cells[q] === EMPTY);
        if (cand.length) next = pick(cand);
      }
      // 2026-12-14：回数は「伸びようとした回数」で数える（伸びられなかった手番も1回。4回試したら終わり、矢印も消える）
      const placed = next >= 0 && autoPlace(next, tip, g.type === "nobi" ? "伸び石" : "蔓石");
      const r2 = game.meta.get(p);
      if (r2) game.meta.set(p, { ...r2, grow: { ...g, tip: placed ? next : g.tip, left: g.left - 1 } });
      if (placed) game.autoNote += g.type === "nobi" ? "伸び石が伸びた。" : "蔓石が伸びた。";
    }
  }
  // 根性石と盾の期限（どちらも、置いた次の自分の手番の終わりまで）
  for (const [p, rec] of [...game.meta.entries()]) {
    if (rec.konjo && rec.konjoUntil <= t) game.meta.set(p, { ...game.meta.get(p), konjo: false, label: "" });
    if (rec.shield && rec.shieldUntil <= t) game.meta.set(p, { ...game.meta.get(p), shield: false });
  }
  for (const [p, rec] of [...game.meta.entries()]) {
    // 鎧が外れた石も、ここで呼吸点がなければ取られる（2026-12-14）
    const broken = rec.armorBroken && game.meta.get(p);
    if (broken) game.meta.set(p, { ...game.meta.get(p), armorBroken: false });
    if ((rec.konjoUntil === t || rec.shieldUntil === t || broken) && game.board.cells[p] === P) {
      const r = captureIfDead(game.board, game.meta, p);
      game.board = r.board; game.meta = r.meta;
      if (r.removed.length) { game.autoNote += "守りが切れて取られた。" + handleEvents(r.events, C); fxText(p, "守りが切れた", "cpu"); }
    }
  }
  game.pTurn++;
  if (game.autoNote) game.msg = (game.msg ? game.msg + " " : "") + game.autoNote;
  if (game.autoPts.length) game.last = { color: P, pts: [...((game.last && game.last.color === P) ? game.last.pts : []), ...game.autoPts] };
  game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
  game.fxDelay = fxRevealGrow(); // 増えた石は、ひと呼吸おいて見せる（その分CPUを待たせる）
}
// CPUの手番の終わりの処理
function endCpuTurn() {
  game.cTurn++;
  const t = game.cTurn;
  let grown = 0, note = "";
  for (const [p, rec] of [...game.meta.entries()]) {
    if (!rec.cgrow || game.board.cells[p] !== C) continue;
    const g = rec.cgrow;
    const due = g.type === "tane" ? t === g.at : g.left > 0 && t >= g.next;
    if (!due) continue;
    const ban = new Set([...cpuBan(), ...(game.cpuTurnBan || [])]);
    const empt = neighbors(p).filter(q => game.board.cells[q] === EMPTY && !ban.has(q));
    if (g.type === "tane") { delete rec.cgrow; rec.label = ""; } else { g.next = t + 3; g.left--; if (!g.left) rec.label = ""; }
    if (!empt.length) continue;
    const q = empt[Math.floor(rng() * empt.length)];
    const res = mutateAndResolve(game.board, C, nb => { nb.cells[q] = C; return [q]; }, game.meta);
    if (res.lost.includes(q) || game.history.has(boardKey(res.board))) continue;
    game.board = res.board; game.meta = res.meta; game.history.add(boardKey(game.board)); grown++;
    fxGrow(q, p, g.type === "tane" ? "CPU：種まき" : "CPU：分裂", C);
    if (res.captured.length) note += `あなたの石が${res.captured.length}つ取られた。`;
    note += handleEvents(res.events, C);
  }
  if (grown) game.msg += ` CPUの石が${grown}つ増えた（種まき・分裂）。` + note;
}
function playerPass() {
  if (game.busy || game.over || game.rendan) return;
  if (game.sel < 0) { game.msg = "パスするときは、捨てる手札を選んでから押す"; renderGame(); return; }
  const card = game.hand.splice(game.sel, 1)[0];
  game.discard.push(card);
  game.passCount++; game.playerPassedCounted = true; game.log.passes++; game.idle = (game.idle || 0) + 1;
  game.msg = `パス（${cardName(card.key)}を捨てた）`;
  game.actionsLeft--; game.sel = -1; game.cursor = -1;
  game.last = null; game.marks = null;
  afterPlayer();
}
function afterPlayer() {
  // 早打ち石：CPUの手番を挟まずに続けて打つ（早打ち石とその次の1手で、自分の手番1回分）
  if (game.hayauchiCont) {
    game.hayauchiCont = false;
    if (game.hand.length && game.actionsLeft > 0 && !game.over) { game.busy = false; game.sel = -1; game.cursor = -1; renderGame(); return; }
  }
  endPlayerTurn();
  if (game.actionsLeft <= 0) {
    // 奪った手（策士）：残りの手札で打った1手のあと、手札を補充して、続けてあなたの番
    if (game.extraTurn) {
      game.extraTurn = false; game.handPending = false;
      refreshHand(null);
      if (checkEnd()) return;
      game.msg = (game.msg ? game.msg + " " : "") + "手札を補充した。続けてあなたの番。";
      return playerTurnStart();
    }
    // 策士：CPUの次が③なら、手札の補充を③のあとまで待つ（封じたら残りの手札でもう1手打つため）
    if (run.chara.key === "tact" && game.slot === 2 && game.range3 && game.hand.length) {
      game.handPending = true;
      return toCpu();
    }
    if (game.keepN > 0 && game.hand.length) { game.kept = []; return askKeep(); }
    return endHand(null);
  }
  toCpu();
}
// 先送り石：次の手札に持ち越す石を1つずつ選ぶ。使った先送り石の数まで選べる（2026-12-15 作者の判断。前は何回使っても1枚だった）
function askKeep() {
  const rest = game.hand.filter(h => !game.kept.includes(h));
  if (game.keepN <= 0 || !rest.length) return endHand(game.kept);
  game.busy = true; renderGame();
  const more = game.kept.length > 0;
  modal(`<h3>先送り石：次の手札に持ち越す石を選ぶ（あと${game.keepN}枚）</h3><div class="dellist">${rest.map(h => `<button data-id="${h.id}">${shapeSvg(CARDS[h.key].shape, 22)}${cardLabel(h)}</button>`).join("")}</div>`, [{ label: more ? "これ以上持ち越さない" : "持ち越さない", go: () => endHand(game.kept) }]);
  $("#modal").querySelectorAll("[data-id]").forEach(el => el.onclick = () => { $("#modal").hidden = true; game.kept.push(rest.find(h => h.id === +el.dataset.id)); game.keepN--; askKeep(); });
}
function refreshHand(kept) {
  const keep = (kept || []).slice();
  game.keepN = 0; game.kept = [];
  game.discard.push(...game.hand.filter(h => !keep.includes(h))); game.hand = [];
  drawHand(keep);
  if (game.inkyoNote) { game.msg += " " + game.inkyoNote; game.inkyoNote = ""; }
}
function endHand(kept) {
  refreshHand(kept);
  toCpu();
}
function toCpu() {
  if (checkEnd()) return;

  game.busy = true;
  renderGame();
  setTimeout(cpuTurn, 450 + (game.fxDelay || 0)); game.fxDelay = 0;
}
// ---------- 置いた時以外に効く石の演出 ----------
// hide: まだ見せない石（ひと呼吸おいて出す）、pop: 膨らんで出る石、flip: 色が変わる石（点 → 終わる時刻）
const FX = { hide: new Set(), pop: new Map(), flip: new Map(), grow: [] };
const fxLive = (m, p) => m.has(p) && m.get(p) > performance.now();
function fxEl(cls, html, x, y) {
  const el = document.createElement("div"); el.className = cls; el.innerHTML = html;
  el.style.left = x + "px"; el.style.top = y + "px"; document.body.appendChild(el); return el;
}
// 点の上に短い文字を浮かべる
function fxText(p, text, kind) {
  try {
    const r = pointRect(p); if (!r) return;
    const el = fxEl("fxtext " + (kind || ""), text, r.left + r.width / 2, r.top);
    const a = el.animate([{ opacity: 0, transform: "translate(-50%,-20%)" }, { opacity: 1, transform: "translate(-50%,-70%)", offset: .2 },
      { opacity: 1, transform: "translate(-50%,-90%)", offset: .75 }, { opacity: 0, transform: "translate(-50%,-120%)" }], { duration: 1300, easing: "ease-out" });
    a.onfinish = () => el.remove();
  } catch (e) {}
}
// 点に波紋を出す
function fxRing(p, kind) {
  try {
    const r = pointRect(p); if (!r) return;
    const el = fxEl("fxring " + (kind || ""), "", r.left + r.width / 2, r.top + r.height / 2);
    el.style.width = el.style.height = r.width + "px";
    const a = el.animate([{ opacity: .9, transform: "translate(-50%,-50%) scale(.6)" }, { opacity: 0, transform: "translate(-50%,-50%) scale(1.9)" }], { duration: 700, easing: "ease-out" });
    a.onfinish = () => el.remove();
  } catch (e) {}
}
// 元の石から新しい石へ、光の線を一瞬伸ばす
function fxLine(a, b, kind) {
  try {
    const ra = pointRect(a), rb = pointRect(b); if (!ra || !rb) return;
    const x1 = ra.left + ra.width / 2, y1 = ra.top + ra.height / 2, x2 = rb.left + rb.width / 2, y2 = rb.top + rb.height / 2;
    const len = Math.hypot(x2 - x1, y2 - y1), ang = Math.atan2(y2 - y1, x2 - x1) * 180 / Math.PI;
    const el = fxEl("fxline " + (kind || ""), "", x1, y1);
    el.style.width = len + "px"; el.style.transform = `rotate(${ang}deg)`;
    const an = el.animate([{ opacity: 0, clipPath: "inset(0 100% 0 0)" }, { opacity: 1, clipPath: "inset(0 0 0 0)", offset: .5 }, { opacity: 0, clipPath: "inset(0 0 0 0)" }], { duration: 600, easing: "ease-out" });
    an.onfinish = () => el.remove();
  } catch (e) {}
}
// 増えた石を記録する（手番の終わりにまとめて見せる）
function fxGrow(p, src, label, color) { FX.grow.push({ p, src, label, color }); FX.hide.add(p); }
// 記録した増えた石を、ひと呼吸おいて見せる
const GROW_WAIT = 500;
function fxRevealGrow() {
  if (!FX.grow.length) return 0;
  const list = FX.grow; FX.grow = [];
  setTimeout(() => {
    const until = performance.now() + 600;
    list.forEach(g => { FX.hide.delete(g.p); FX.pop.set(g.p, until); });
    if (!game.over) renderGame();
    list.forEach(g => {
      const kind = g.color === P ? "you" : "cpu";
      fxRing(g.p, kind);
      if (g.src != null && g.src >= 0) fxLine(g.src, g.p, kind);
      fxText(g.p, g.label, kind);
    });
  }, GROW_WAIT);
  return GROW_WAIT + 500;
}
// 色が変わった石（くるっと裏返る）
function fxFlip(pts) { const until = performance.now() + 500; (pts || []).forEach(p => FX.flip.set(p, until)); }
// 盤の真ん中に大きな文字を出す（パス・封じた など。盤を見ていても気づけるように）
function boardCallout(text, sub, kind) {
  try {
    const bd = $("#g-bd"); if (!bd) return;
    const r = bd.getBoundingClientRect(); if (!r.width) return;
    document.querySelectorAll(".callout").forEach(e => e.remove());
    const el = document.createElement("div");
    el.className = "callout " + (kind || "");
    el.innerHTML = `<b>${text}</b>${sub ? `<span>${sub}</span>` : ""}`;
    el.style.left = r.left + r.width / 2 + "px"; el.style.top = r.top + r.height / 2 + "px";
    document.body.appendChild(el);
    const a = el.animate([{ opacity: 0, transform: "translate(-50%,-50%) scale(.7)" }, { opacity: 1, transform: "translate(-50%,-50%) scale(1.06)", offset: .15 },
      { opacity: 1, transform: "translate(-50%,-50%) scale(1)", offset: .25 }, { opacity: 1, transform: "translate(-50%,-50%) scale(1)", offset: .8 },
      { opacity: 0, transform: "translate(-50%,-50%) scale(1)" }], { duration: 1300, easing: "ease-out" });
    a.onfinish = () => el.remove();
  } catch (e) {}
}
function cpuTurn() {
  if (game.over) return;
  // 罠石：CPUの1手が飛ぶ
  if (game.skipCpu > 0) {
    game.skipCpu--;
    game.msg = "CPU：罠にかかって、この1手は打てない（終局の判定には数えない）";
    boardCallout("罠！", "CPUの1手が飛んだ", "you");
    game.last = null; game.marks = null; game.banNext = new Set(); game.nerfNext = false; game.cpuTurnBan = null;
    return cpuAdvance();
  }
  let slot = slotAt(game.slot), slotI = game.slot, opts = { huntBlockers: !!game.cpu.hunt, slot3: slot3().s, ban: cpuBan(), trapAvoid: rng() < (DIFFS[run.diff].trapAvoid || 0) };
  // 足止め石：この1手は普通の石1つ（どこでもよい）
  const nerfed = game.nerfNext && slot.s !== "normal";
  if (game.nerfNext) { game.nerfNext = false; if (nerfed) { slot = N; slotI = 0; opts.slot3 = null; } }
  const d = cpuDecide(game, slot, slotI, DIFFS[run.diff].noise, rng, opts);
  if (nerfed && d.type === "pass" && !d.counted) d.why = "足止めされて打てる場所がない";
  game.cpuTurnBan = opts.ban; game.banNext = new Set();
  const nm = slotName(slot);
  // 乗っ取り石：③の大技を自分の色で置く
  if (d.type === "place" && game.hijack && game.slot === 2) {
    game.hijack = false;
    const res = placeStones(game.board, P, d.pts, game.meta);
    if (!game.history.has(boardKey(res.board)) && !d.pts.every(q => res.lost.includes(q))) {
      game.cpuLastKey = nerfed ? "normal" : slot.s;
      applyPlace(P, d.pts, res);
      game.msg = `乗っ取り石：CPUの③の${nerfed ? "普通の石" : nm}を、あなたの色で置いた！` + (res.captured.length ? `CPUの石を${res.captured.length}つ取った。` : "") + handleEvents(res.events, P);
      return cpuAdvance();
    }
  }
  if (d.type === "resign") {
    game.msg = `CPU：投了（${d.why}）`;
    game.last = null; game.marks = null;
    finishBattle(false, false, true);
    return;
  }
  if (d.type === "place") {
    game.cpuLastKey = d.fallbackFrom || nerfed ? "normal" : slot.s;
    // ボスの効果つきの石：置く前に守りや爆弾を付けてから取りを判定する
    const fx = !nerfed && !d.fallbackFrom ? slot.fx : null;
    if (fx === "kui" || fx === "bomb" || fx === "tane" || fx === "bun") {
      const m0 = new Map(game.meta);
      const rec = fx === "bomb" ? { bomb: true, label: "爆" } : fx === "tane" ? { cgrow: { type: "tane", at: game.cTurn + 2 }, label: "種" } : fx === "bun" ? { cgrow: { type: "bun", next: game.cTurn + 3, left: 3 }, label: "分" } : { perm: true, label: "杭" };
      d.pts.forEach(q => m0.set(q, { ...rec }));
      const r2 = placeStones(game.board, C, d.pts, m0);
      if (!game.history.has(boardKey(r2.board))) d.res = r2;
    }
    if (fx === "negaeri" || fx === "shirokuro") {
      // 一番よくなる向きを選ぶ
      let best = null;
      const opts = [];
      // 寝返り石：あなたの石の隣の空き点すべてから、一番よい置き場所と寝返らせる石を選ぶ
      if (fx === "negaeri") for (let p0 = 0; p0 < game.n * game.n; p0++) {
        if (game.board.cells[p0] !== EMPTY || cpuBan().has(p0)) continue;
        for (const q of neighbors(p0)) if (game.board.cells[q] === P && !markedAt(q)) opts.push([[p0, C], [q, C]]);
      }
      else opts.push([[d.pts[0], C], [d.pts[1], P]], [[d.pts[0], P], [d.pts[1], C]]);
      for (const o of opts) {
        const r2 = mutateAndResolve(game.board, C, nb => { o.forEach(([q, v]) => (nb.cells[q] = v)); return o.map(x => x[0]); }, game.meta);
        if (game.history.has(boardKey(r2.board))) continue;
        if (o.filter(x => x[1] === C).every(x => r2.lost.includes(x[0]))) continue;
        const v = evaluate(r2.board, C);
        if (!best || v > best.v) best = { v, r2, o };
      }
      if (best) { d.res = best.r2; d.pts = [best.o[0][0]]; if (fx === "negaeri") fxFlip(best.o.slice(1).map(x => x[0])); }
    }
    if (fx === "matta" || fx === "kinsoku") {
      const p0 = d.pts[0], n = game.n, r = Math.floor(p0 / n), c = p0 % n, ban = new Set();
      if (fx === "matta") neighbors(p0).forEach(q => ban.add(q));
      else for (let dr = -1; dr <= 1; dr++) for (let dc = -1; dc <= 1; dc++) { const rr = r + dr, cc = c + dc; if (rr >= 0 && rr < n && cc >= 0 && cc < n) ban.add(rr * n + cc); }
      game.pBanNext = ban;
    }
    applyPlace(C, d.pts, d.res);
    const ev = handleEvents(d.res.events, C);
    game.msg = (d.fallbackFrom ? `CPU：${SHAPE_NAME[d.fallbackFrom]}を置ける場所がないので、普通の石を置いた。` : nerfed ? "CPU：足止めされて、普通の石を置いた。" : `CPU：${nm}を置いた。`) + (d.res.captured.length ? `あなたの石が${d.res.captured.length}つ取られた。` : "") + ev;
    // 逆オレオ：CPUの石が偽の石につながったら、すぐに自分の色に変える
    const fk = convertFakes();
    if (fk) { game.msg += fk; game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false; }
  } else if (d.counted) {
    game.passCount++;
    game.msg = `CPU：パス（${d.why}）`;
    boardCallout("パス", "CPU", "cpu");
    game.last = null; game.marks = null;
  } else {
    const sealed3 = game.slot === 2 && game.range3;
    if (sealed3) game.log.sealed++;
    game.msg = sealed3 ? `CPU：③の${nm}を置けない！ 封じた（パス。終局の判定には数えない）` : `CPU：${d.why}のでパス（終局の判定には数えない）`;
    // 策士：③を封じたら、奪った手を使える（この手札の手数＋1）
    // 手札を補充する前に、残りの手札でもう1手打てる
    if (sealed3 && game.handPending && game.hand.length) { game.extraTurn = true; game.actionsLeft = 1; game.msg += " 奪った手：手札を補充する前に、残りの手札でもう1手打てる！"; }
    if (sealed3) boardCallout("封じた！", game.extraTurn ? "CPUの③はパス　奪った手：もう1手" : "CPUの③はパス", "you");
    else boardCallout("パス", "CPU（" + d.why + "）", "cpu");
    game.last = null; game.marks = null;
  }
  cpuAdvance();
}
function cpuAdvance() {
  game.playerPassedCounted = false;
  if (game.last === null) game.idle = (game.idle || 0) + 1; // CPUが石を置かなかった（パス・封じ・罠）
  endCpuTurn();
  fxRevealGrow();
  // 待っていた手札の補充（奪った手がなかったとき）
  if (game.handPending && !game.extraTurn) { game.handPending = false; refreshHand(null); }
  game.slot++;
  if (game.slot >= 3) newPattern();
  game.blocked3 = game.range3 ? remaining3(game.board) === 0 : false;
  if (checkEnd()) return;
  playerTurnStart();
}
function checkEnd() {
  // 安全装置：どちらも石を置かない手番が6回続いたら終局（数えないパスが続いて終わらなくなるのを防ぐ）
  if (game.passCount >= 2 || game.moves >= game.n * game.n * 3 || (game.idle || 0) >= 6) { finishBattle(false); return true; }
  return false;
}
function finishBattle(resigned, forceWin, cpuResigned) {
  game.over = true; game.busy = true;
  const kusabi = [...game.meta.entries()].filter(([p, rec]) => rec.kusabi && game.board.cells[p] === P).map(([p]) => p);
  kusabi.forEach(p => { fxText(p, "楔石が消えた", "sub"); fxRing(p, "sub"); });
  for (const [p, rec] of [...game.meta.entries()]) if (rec.kusabi) { game.board.cells[p] = EMPTY; game.meta.delete(p); }
  const s = scoreNow(), n2 = game.n * game.n;
  const margin = s.p - (s.c + game.komi);
  const win = forceWin || cpuResigned || (!resigned && margin > 0);
  let lines = `<p class="score">あなた <b>${s.p}</b> ／ CPU <b>${s.c}</b>＋コミ ${game.komi} ＝ ${s.c + game.komi}</p>`;
  const hpBefore = run.hp;
  if (win) {
    if (margin >= n2 * 0.25) run.hp = Math.min(run.maxHp, run.hp + 1);
  } else {
    const diff = resigned ? Infinity : -margin;
    const dmg = diff < n2 * 0.1 ? 1 : diff < n2 * 0.25 ? 2 : 3;
    run.hp -= dmg;
  }
  // 成長石
  const grown = [];
  run.deck.forEach(d => { if (d.key === "seicho" && (game.uses[d.id] || 0) >= 3) { d.key = "niko"; grown.push(d); } });
  lines += `<p>${resigned ? "あきらめた。" : forceWin && margin <= 0 ? "テスト用に勝ちにした。" : cpuResigned ? `CPUが投了した。${margin.toFixed(1)}目差で勝ち！` : win ? `${margin.toFixed(1)}目差で勝ち！` : `${(-margin).toFixed(1)}目差で負け…`} HP ${hpBefore} → ${run.hp}</p>`;
  if (grown.length) lines += `<p>成長石が二子石に成長した！</p>`;
  renderGame();
  const isBoss = game.nodeType === "boss";
  if (run.log) {
    if (win) run.log.wins++;
    run.log.lastNode = game.nodeType;
    sendLog("battle", { run_id: run.log.run_id, chara: run.chara.key, diff: run.diff, ch: run.ch, floor: game.nodeType === "boss" ? "boss" : run.floor + 1, node: game.nodeType,
      cpu: game.cpuKey || game.cpu.name, size: game.n, komi: game.komi, phase2: !!game.phase2,
      result: forceWin ? "test_win" : cpuResigned ? "cpu_resign" : resigned ? "resign" : win ? "win" : "lose",
      margin, p_score: s.p, c_score: s.c, p_moves: game.pTurn, c_moves: game.cTurn, hp_before: hpBefore, hp_after: run.hp,
      sealed: game.log.sealed, passes: game.log.passes, res_used: game.log.res_used, secs: Math.round((Date.now() - game.log.start) / 1000),
      deck: deckSummary(run.deck), used: game.log.used });
    savePendingRun();
  }
  game.result = { win, isBoss, used: false };
  game.resultTimer = setTimeout(() => modal(`<h3>${win ? "勝ち" : "負け"}</h3>${lines}`, [{ label: "盤を見る" , go: () => { game.msg = "終局の盤面。右下の「次へ」で進む"; renderGame(true); } }, { label: "次へ", main: true, go: goNext }]), kusabi.length ? 1200 : 300);
}
function afterBattle(win, isBoss) {
  if (run.hp <= 0) return renderEnd(false);
  const ch = CHAPTERS[run.ch];
  if (!win) {
    if (isBoss) { modal(`<h3>もう一度</h3><p>${game.cpu.name}に再挑戦する。</p>`, [{ label: "挑む", main: true, go: () => startBattle(curBoss(), "boss") }]); return; }
    run.nodeDone[run.floor] = game.nodeType; run.floor++;
    return renderMap();
  }
  if (isBoss) {
    if (run.ch + 1 >= CHAPTERS.length) return renderEnd(true);
    return renderReward("boss", () => {
      run.ch++; run.floor = 0; run.nodeDone = []; run.hp = run.maxHp;
      modal(`<h3>盤が広がった！</h3><p>${CHAPTERS[run.ch].name}：${CHAPTERS[run.ch].size}路盤へ。HPが全回復した。</p>`, [{ label: "進む", main: true, go: renderMap }]);
    });
  }
  run.nodeDone[run.floor] = game.nodeType; run.floor++;
  renderReward(game.nodeType, renderMap);
}

// ---------- 報酬 ----------
function rewardOk(k) {
  const d = CARDS[k], cnt = key => run.deck.filter(c => c.key === key).length;
  if (d.fixed || !d.rar || (d.ch || 0) > run.ch) return false;
  if (d.acquire === "gattai") return cnt("normal") >= 2;
  if (d.acquire === "sanmi") return cnt("normal") >= 3;
  if (d.acquire === "rensei") return cnt("niko") >= 2;
  if (d.acquire === "inkyo") return cnt("normal") >= 1;
  return true;
}
function drawFrom(pool, n, out) {
  const W = RAR_WEIGHTS[Math.min(run.ch, RAR_WEIGHTS.length - 1)];
  const res = [];
  for (let guard = 0; res.length < n && guard < 200; guard++) {
    const cand = pool.filter(k => !out.includes(k) && !res.includes(k));
    const tot = cand.reduce((s, k) => s + W[CARDS[k].rar], 0);
    if (tot <= 0) break;
    let x = rng() * tot;
    for (const k of cand) { x -= W[CARDS[k].rar]; if (x <= 0) { res.push(k); break; } }
  }
  return res;
}
// 報酬の3択：キャラクターの専用石2つ＋共有の石1つ（ボスの報酬が決まっていれば、共有の枠はそれ）
function rewardCands(type) {
  const br = type === "boss" && CHAPTERS[run.ch].bossReward;
  // ボスの報酬の石（石垣石は石工の石）が専用の枠と重ならないようにする
  const own = Object.keys(CARDS).filter(k => CARDS[k].owner === run.chara.key && rewardOk(k) && k !== br);
  const shared = Object.keys(CARDS).filter(k => CARDS[k].owner === "shared" && rewardOk(k));
  const out = [];
  out.push(...drawFrom(own, 2, out));
  if (br) out.push(br); else out.push(...drawFrom(shared, 1, out));
  // 強敵は「上等」以上、ボスは「逸品」以上を1つ必ず含める（専用の枠を入れ替える）
  const need = type === "elite" ? 2 : type === "boss" ? 3 : 0;
  if (need && !out.some(k => CARDS[k].rar >= need)) {
    const rare = own.filter(k => CARDS[k].rar >= need && !out.includes(k));
    if (rare.length) out[0] = pick(rare);
  }
  return out;
}
function renderReward(type, next) {
  show("#reward");
  const cands = rewardCands(type);
  $("#reward").innerHTML = `<div class="tpanel"><div class="mhd"><h1>報酬 <small>1つ選ぶ</small></h1>${hpBar()}</div>
    <div class="rewards">${cands.map(k => `<button class="rcard r${CARDS[k].rar}" data-k="${k}">${shapeSvg(CARDS[k].shape, 64)}<b>${cardName(k)}</b><small>${RAR_NAME[CARDS[k].rar]}</small><span>${CARDS[k].desc}</span></button>`).join("")}</div>
    <button class="big" id="skip">受け取らない</button> <button class="link" id="viewdeck2">デッキを見る（${run.deck.length}枚）</button>
    <p><button class="link restart" id="restart2">最初からやり直す</button></p></div>`;
  const logPick = k => { if (run.log) { run.log.rewards.push({ type, offer: cands, pick: k }); savePendingRun(); } };
  $("#reward").querySelectorAll("[data-k]").forEach(el => el.onclick = () => { logPick(el.dataset.k); addCard(el.dataset.k, false, next); });
  $("#skip").onclick = () => { logPick(null); next(); };
  $("#viewdeck2").onclick = () => deckModal([runDeckTab()]);
  $("#restart2").onclick = confirmRestart;
}
function renderEnd(clear) {
  if (run.log) { store.del("gr_pending_run"); sendLog("run", runRecord(clear ? "clear" : "gameover")); run.log = null; }
  show("#end");
  $("#end").innerHTML = `<div class="tpanel center"><h1>${clear ? "踏破！" : "ゲームオーバー"}</h1>
    <p class="lead">${clear ? `最終ボスを倒した！ 難易度：${DIFFS[run.diff].name}` : `${CHAPTERS[run.ch].name}で力尽きた。`}</p>
    <p>デッキ ${run.deck.length}枚</p><button class="big main" id="again">タイトルへ</button></div>`;
  $("#again").onclick = renderTitle;
}

// ---------- 対局画面の描画 ----------
const CELL = 40, PAD = 32, RESERVE_MAX = 3, RESERVE_STEP = 2, HAND_MAX = 7;
// ---- 手札の演出（見た目だけ。操作は止めない） ----
let lastHandIds = null, lastHandGame = null;
const arriving = new Set(); // 飛んでいる途中の札（描き直しても、着くまで隠しておく）
function captureHand() {
  const m = new Map();
  document.querySelectorAll("#g-hand .card[data-id]").forEach(el => m.set(+el.dataset.id, { rect: el.getBoundingClientRect(), html: el.innerHTML, cls: el.className }));
  return m;
}
function flyClone(html, cls, from, to, opt = {}) {
  const el = document.createElement("div");
  el.className = "flycard " + (cls || "");
  el.innerHTML = html + (opt.back ? `<span class="cback"></span>` : "");
  Object.assign(el.style, { left: to.left + "px", top: to.top + "px", width: to.width + "px", height: to.height + "px" });
  document.body.appendChild(el);
  const dx = from.left + from.width / 2 - (to.left + to.width / 2), dy = from.top + from.height / 2 - (to.top + to.height / 2);
  const s0 = opt.s0 != null ? opt.s0 : Math.max(.2, from.width / to.width), dur = opt.dur || 300;
  const frames = opt.frames || [
    { transform: `translate(${dx}px,${dy}px) scale(${s0})`, opacity: opt.o0 != null ? opt.o0 : 1 },
    { transform: "translate(0,0) scale(1)", opacity: 1 }];
  const a = el.animate(frames, { duration: dur, delay: opt.delay || 0, easing: opt.easing || "cubic-bezier(.2,.7,.3,1)", fill: "both" });
  if (opt.back) el.querySelector(".cback").animate([{ opacity: 1 }, { opacity: 1, offset: .5 }, { opacity: 0, offset: .62 }, { opacity: 0 }], { duration: dur, delay: opt.delay || 0, fill: "both" });
  a.onfinish = () => { el.remove(); opt.done && opt.done(); };
  return a;
}
function pointRect(p) {
  const b = $("#board"), svg = b && (b.tagName.toLowerCase() === "svg" ? b : b.querySelector("svg")); if (!svg || !svg.viewBox.baseVal) return null;
  // viewBox は縦横の短いほうに合わせて縮み、余った向きは真ん中に寄る（preserveAspectRatio="xMidYMid meet"）
  const r = svg.getBoundingClientRect(), vb = svg.viewBox.baseVal, k = Math.min(r.width / vb.width, r.height / vb.height), n = game.n;
  const ox = r.left + (r.width - vb.width * k) / 2, oy = r.top + (r.height - vb.height * k) / 2;
  const x = ox + (PAD + (p % n) * CELL - vb.x) * k, y = oy + (PAD + Math.floor(p / n) * CELL - vb.y) * k, s = CELL * k;
  return { left: x - s / 2, top: y - s / 2, width: s, height: s };
}
function animateHand(prev) {
  const g = game;
  const els = [...document.querySelectorAll("#g-hand .card[data-id]")];
  const ids = els.map(el => +el.dataset.id);
  const drawEl = $("#pile-draw"), discEl = $("#pile-disc"), exEl = $("#pile-ex");
  const first = lastHandGame !== g; // 対局の始めは、最初の手札を山から配る
  const before = first ? new Set() : new Set(lastHandIds || []);
  lastHandIds = ids; lastHandGame = g;
  const events = g.animEvents || []; g.animEvents = [];
  if (!drawEl) return;
  els.forEach(el => { if (arriving.has(+el.dataset.id)) el.style.visibility = "hidden"; });
  const R = el => el.getBoundingClientRect();
  let delay = 0;
  if (events.some(e => e.type === "reshuffle")) {
    // 捨て札の束が山へ移る
    flyClone(`<span class="pstack"></span>`, "stack", R(discEl), R(drawEl), { dur: 380, s0: 1, frames: [
      { transform: `translate(${R(discEl).left - R(drawEl).left}px,${R(discEl).top - R(drawEl).top}px)` },
      { transform: "translate(0,0) rotate(-6deg)", offset: .8 }, { transform: "rotate(4deg)", offset: .9 }, { transform: "rotate(0)" }] });
    delay = 300;
  }
  // 手札から消えた札：置いた・捨てた・除外した
  if (!first) for (const [id, info] of prev) {
    if (ids.includes(id)) continue;
    const from = info.rect;
    if (g.animUse && g.animUse.id === id && g.animUse.pts.length) {
      const pr = pointRect(g.animUse.pts[0]);
      if (pr) flyClone(info.html, info.cls, from, pr, { dur: 280, frames: [
        { transform: `translate(${from.left + from.width / 2 - pr.left - pr.width / 2}px,${from.top + from.height / 2 - pr.top - pr.height / 2}px) scale(${from.width / pr.width}) translateY(-10px)`, opacity: 1 },
        { transform: "translate(0,0) scale(.6)", opacity: 0 }] });
    } else if (g.exile.some(c => c.id === id)) {
      flyClone(info.html, info.cls + " gone", from, from, { dur: 420, frames: [
        { transform: "none", opacity: 1, filter: "grayscale(0)" }, { transform: "translateY(-14px)", opacity: .8, filter: "grayscale(1)", offset: .4 }, { transform: "translateY(-40px) scale(.9)", opacity: 0, filter: "grayscale(1)" }] });
    } else {
      const to = R(discEl);
      flyClone(info.html, info.cls, from, from, { dur: 360, delay: delay, frames: [
        { transform: "none" }, { transform: `translate(${to.left + to.width / 2 - from.left - from.width / 2}px,${to.top + to.height / 2 - from.top - from.height / 2}px) scale(.25) rotate(${8 - Math.random() * 16}deg)`, opacity: .6 }] });
      delay += 50;
    }
  }
  g.animUse = null;
  // 手札の上限で捨て札へそれる札
  for (const e of events) if (e.type === "overflow") {
    const to = R(discEl), fr = R(drawEl);
    flyClone(`<b>${CARDS[e.card.key].name}</b>`, "card mini", fr, fr, { dur: 420, frames: [
      { transform: "none", opacity: 1 }, { transform: `translate(${(to.left - fr.left) / 2}px,-40px)`, offset: .5 }, { transform: `translate(${to.left - fr.left}px,${to.top - fr.top}px) scale(.5)`, opacity: .5 }] });
  }
  // 新しく来た札：山から裏向きで飛び出して表に返る
  let k = 0;
  els.forEach(el => {
    const id = +el.dataset.id;
    if (before.has(id)) return;
    el.style.visibility = "hidden"; arriving.add(id);
    flyClone(el.innerHTML, el.className, R(drawEl), el.getBoundingClientRect(), { back: true, dur: 320, delay: delay + k * 80, done: () => {
      arriving.delete(id);
      const cur = document.querySelector(`#g-hand .card[data-id="${id}"]`); if (cur) cur.style.visibility = "";
    } });
    k++;
  });
}
function renderGame(finalView) {
  const g = game, n = g.n, ch = CHAPTERS[run.ch];
  const floorName = g.nodeType === "boss" ? "ボス" : `${run.floor + 1}階`;
  $("#g-hd").innerHTML = `<span class="where">${ch.name} ${floorName} ・ ${n}路</span>${hpBar()}<button id="menu" aria-label="メニュー">≡</button>`;
  // CPU の帯
  const pat = mode().patterns[g.patIdx];
  const rem = g.over ? null : remaining3(g.board);
  $("#g-cpu").innerHTML = `<div class="cname"><b>${g.cpu.name}</b><span class="tag ${g.cpu.kind}">${g.cpu.kind}${g.phase2 ? "・第2形態" : ""}</span><span class="komi">コミ ${g.komi}</span></div>
    <div class="pat">${pat.map((s0, i) => {
      const s = slotAt(i);
      const done = i < g.slot, now = i === g.slot;
      const label = s.fx ? FX_NAME[s.fx].replace("石", "") : s.s === "normal" ? "普通" : SHAPE_NAME[s.s].replace("石", "");
      let extra = "";
      if (now && g.skipCpu > 0) extra = `<em class="sealed">罠で休み</em>`;
      else if (now && g.nerfNext) extra = `<em class="sealed">足止め</em>`;
      else if (i === 2 && g.sealed && !g.range3) extra = `<em class="sealed">縛り</em>`;
      else if (i === 2 && g.hijack) extra = `<em class="sealed">乗っ取り予約</em>`;
      else if (i === 2 && mode().patterns[g.patIdx][2].s === "mimic" && !g.mimicKey) extra = `<em>特殊石を使うと、その形を写す</em>`;
      else if (i === 2) extra = game.noRoom3 && !g.range3 ? `<em>大技なし（置き場所なし）</em>` : s.s === "normal" && !g.range3 ? `<em>大技なし</em>` : g.over ? `<em>&nbsp;</em>` : g.blocked3 ? `<em class="sealed">封じた！</em>` : `<em>残り${rem}通り</em>`;
      return `<div class="chip ${done ? "done" : ""} ${i === 2 ? "third" : ""}" data-i="${i}" role="button" tabindex="0" title="押すと説明"><span class="no">${"①②③"[i]}</span>${shapeSvg(s.s, 24, "var(--cpu)")}<span>${label}</span>${extra}</div>`;
    }).join("")}</div>`;
  const s = scoreNow();
  $("#g-sc").innerHTML = `今終わると　あなた <b>${s.p}</b> ／ CPU <b>${s.c}</b>＋コミ ${g.komi}　<span class="${s.p > s.c + g.komi ? "win" : "lose"}">${s.p > s.c + g.komi ? "勝ち" : "負け"}</span>`;
  // 盤
  const W = PAD * 2 + (n - 1) * CELL, X = c => PAD + c * CELL;
  let svg = `<svg id="board" viewBox="0 0 ${W} ${W}" preserveAspectRatio="xMidYMid meet"><defs>
    <radialGradient id="gb" cx=".35" cy=".3" r=".75"><stop offset="0" stop-color="#5a5a60"/><stop offset="1" stop-color="#0c0c10"/></radialGradient>
    <radialGradient id="gw" cx=".35" cy=".3" r=".8"><stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="#cfcac0"/></radialGradient></defs>
    <rect x="2" y="2" width="${W - 4}" height="${W - 4}" rx="10" fill="var(--wood)" stroke="var(--woodedge)" stroke-width="3"/>`;
  for (let i = 0; i < n; i++) svg += `<line x1="${X(0)}" y1="${X(i)}" x2="${X(n - 1)}" y2="${X(i)}" class="ln"/><line x1="${X(i)}" y1="${X(0)}" x2="${X(i)}" y2="${X(n - 1)}" class="ln"/>`;
  const mid = (n - 1) / 2;
  svg += `<circle cx="${X(mid)}" cy="${X(mid)}" r="4" class="hoshi"/>`;
  if (n >= 7) [2, n - 3].forEach(a => [2, n - 3].forEach(b => (svg += `<circle cx="${X(a)}" cy="${X(b)}" r="3.5" class="hoshi"/>`)));
  // 地（終局後）
  if (finalView || g.over) {
    const own = s.owner;
    for (let p = 0; p < n * n; p++) if (g.board.cells[p] === EMPTY && own[p]) svg += `<rect x="${X(p % n) - 7}" y="${X(Math.floor(p / n)) - 7}" width="14" height="14" fill="${own[p] === P ? "#111" : "#fff"}" stroke="#555" stroke-width="1"/>`;
  }
  // ③の範囲
  if (g.range3 && !g.over) {
    const R = g.range3;
    svg += `<rect x="${X(R.c0) - CELL / 2 + 3}" y="${X(R.r0) - CELL / 2 + 3}" width="${R.w * CELL - 6}" height="${R.h * CELL - 6}" rx="6" class="rng ${g.blocked3 ? "sealed" : ""}"/>
      <circle cx="${X(R.c0) - CELL / 2 + 10}" cy="${X(R.r0) - CELL / 2 + 10}" r="10" class="rngno"/><text x="${X(R.c0) - CELL / 2 + 10}" y="${X(R.r0) - CELL / 2 + 14.5}" class="rngnot">3</text>`;
  }
  // 石
  for (let p = 0; p < n * n; p++) {
    const v = g.board.cells[p];
    if (v && FX.hide.has(p)) continue;
    const fxc = fxLive(FX.pop, p) ? "pop" : fxLive(FX.flip, p) ? "flip" : "";
    if (v) svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .46}" fill="url(#${v === P ? "gb" : "gw"})" stroke="${v === P ? "#000" : "#9a958c"}" stroke-width="1" class="${fxc}"/>`;
  }
  // 効果の残っている石の印
  // あなたが置けない点（結界師）
  if (!g.over) for (const q of pBan()) if (g.board.cells[q] === EMPTY) svg += `<path d="M${X(q % n) - 8} ${X(Math.floor(q / n)) - 8}l16 16M${X(q % n) + 8} ${X(Math.floor(q / n)) - 8}l-16 16" class="xpban"/>`;
  // CPUが置けない点
  if (!g.over) for (const q of cpuBan()) if (g.board.cells[q] === EMPTY) svg += `<path d="M${X(q % n) - 8} ${X(Math.floor(q / n)) - 8}l16 16M${X(q % n) + 8} ${X(Math.floor(q / n)) - 8}l-16 16" class="xban ${g.board.cursed && g.board.cursed.has(q) ? "curse" : g.noEntry && g.noEntry.has(q) ? "kinshi" : ""}"/>`;
  // 予約石：予約した点
  if (!g.over) for (const s of g.pending || []) if (s.rsv && g.board.cells[s.p] === EMPTY) svg += `<circle cx="${X(s.p % n)}" cy="${X(Math.floor(s.p / n))}" r="${CELL * .36}" class="rsv"/><text x="${X(s.p % n)}" y="${X(Math.floor(s.p / n)) + 5}" class="rsvt">予</text>`;
  for (const [p, rec] of g.meta.entries()) {
    if (FX.hide.has(p)) continue;
    if (g.board.cells[p] === C && rec.fake) { svg += `<text x="${X(p % n)}" y="${X(Math.floor(p / n)) + 5}" class="mlab fake">偽</text>`; continue; }
    if (g.board.cells[p] === C && rec.label) { svg += `<text x="${X(p % n)}" y="${X(Math.floor(p / n)) + 5}" class="mlab onw">${rec.label}</text>`; continue; }
    if (g.board.cells[p] !== P) continue;
    const lab = metaLabel(rec);
    if (lab) svg += `<text x="${X(p % n)}" y="${X(Math.floor(p / n)) + 5}" class="mlab">${lab}</text>`;
    if (rec.shield) svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .47}" class="mshield"/>`;
    if (rec.armor || rec.perm) svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .43}" class="${rec.perm ? "mperm" : "marmor"}"/>`;
  }
  if (g.last) g.last.pts.filter(p => !FX.hide.has(p)).forEach(p => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .18}" class="lastm ${g.last.color === P ? "onb" : "onw"}"/>`));
  if (g.marks) g.marks.captured.concat(g.marks.lost).forEach(p => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .3}" class="gone"/>`));
  // 置く候補
  let info = "";
  if (g.moveFrom >= 0) svg += `<circle cx="${X(g.moveFrom % n)}" cy="${X(Math.floor(g.moveFrom / n))}" r="${CELL * .5}" class="conv"/>`;
  if (!g.busy && !g.over && (g.sel >= 0 || g.rendan) && g.cursor >= 0) {
    const pv = preview(g.cursor);
    if (pv) {
      pv.pts.forEach((p, i) => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .44}" class="ghost ${pv.bad ? "bad" : pv.cols && pv.cols[i] === C ? "white" : ""}"/>`));
      if (pv.sandan) svg += `<rect x="${X(pv.center % n) - CELL * 1.5 + 3}" y="${X(Math.floor(pv.center / n)) - CELL * 1.5 + 3}" width="${CELL * 3 - 6}" height="${CELL * 3 - 6}" rx="6" class="sandan"/>`;
      (pv.extra || []).forEach(p => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .44}" class="ghost"/>`));
      (pv.conv || []).forEach(p => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .48}" class="conv"/>`));
      if (pv.markX !== undefined) { const x = X(pv.markX % n), y = X(Math.floor(pv.markX / n)); svg += `<path d="M${x - 10} ${y - 10}l20 20M${x + 10} ${y - 10}l-20 20" class="xmark ${pv.bad ? "bad" : ""}"/>`; }
      if (pv.moveFrom !== undefined) svg += arrowSvg(X(pv.moveFrom % n), X(Math.floor(pv.moveFrom / n)), X(pv.pts[0] % n), X(Math.floor(pv.pts[0] / n)));
      if (pv.pick !== undefined) svg += `<circle cx="${X(pv.pick % n)}" cy="${X(Math.floor(pv.pick / n))}" r="${CELL * .5}" class="conv"/>`;
      if (g.sel >= 0 && (CARDS[g.hand[g.sel].key].effect === "nobi" || CARDS[g.hand[g.sel].key].dir) && pv.pts.length) {
        const p0 = pv.pts[0], [dr, dc] = [[-1, 0], [0, 1], [1, 0], [0, -1]][g.oi % 4];
        // 跳ねた先があればそこまで、なければ1マス半先まで矢印をのばす
        const len = pv.extra && pv.extra.length ? Math.max(Math.abs(pv.extra[0] % n - p0 % n), Math.abs(Math.floor(pv.extra[0] / n) - Math.floor(p0 / n))) - .45 : 1.6;
        svg += arrowSvg(X(p0 % n), X(Math.floor(p0 / n)), X(p0 % n) + dc * CELL * len, X(Math.floor(p0 / n)) + dr * CELL * len);
      }
      (pv.skip || []).forEach(p => (svg += `<path d="M${X(p % n) - 7} ${X(Math.floor(p / n)) - 7}l14 14M${X(p % n) + 7} ${X(Math.floor(p / n)) - 7}l-14 14" class="xskip"/>`));
      (pv.occ || []).forEach(p => (svg += `<circle cx="${X(p % n)}" cy="${X(Math.floor(p / n))}" r="${CELL * .48}" class="occ"/>`));
      if (pv.res) {
        const cr = (p, cls) => `<path d="M${X(p % n) - 9} ${X(Math.floor(p / n)) - 9}l18 18M${X(p % n) + 9} ${X(Math.floor(p / n)) - 9}l-18 18" class="${cls}"/>`;
        pv.res.captured.forEach(p => (svg += cr(p, "xcap")));
        pv.res.lost.forEach(p => (svg += cr(p, "xlost")));
        const parts = [];
        if (pv.skip && pv.skip.length) parts.push(`積み石：${pv.pts.length}つ置く（${pv.skip.length}か所は飛ばす）`);
        if (pv.extra && pv.extra.length) parts.push("跳ねてもう1つ置く");
        else if (g.sel >= 0 && CARDS[g.hand[g.sel].key].effect === "hane") parts.push("矢印の向きに飛び越える相手の石がない（1つだけ置く）");
        if (pv.conv && pv.conv.length) parts.push(CARDS[g.hand[g.sel].key].effect === "irekae" ? "相手の石と入れ替える" : `自分の色に変わる石 ${pv.conv.length}`);
        if (pv.res.captured.length) parts.push(`取れる石 ${pv.res.captured.length}`);
        if (pv.res.lost.length) parts.push(`取られる自分の石 ${pv.res.lost.length}`);
        if (pv.rem !== null && g.range3 && !g.blocked3) parts.push(pv.rem === 0 ? "③を封じる！" : `③の残り ${rem}通り → ${pv.rem}通り`);
        info = parts.join(" ・ ");
      } else info = pv.sandan ? `散弾石：この3×3の空き点（${pv.sandan.length}か所）からランダムに${Math.min(3, pv.sandan.length)}つ置く` : pv.pick !== undefined ? "この石を動かす（押すと選ぶ）" : pv.bad;
    }
  }
  svg += `</svg>`;
  $("#g-bd").innerHTML = svg;
  // 手札
  const left = g.over ? "" : g.busy ? "CPUが考え中…" : `あと${g.actionsLeft}手`;
  const prevHand = captureHand();
  $("#g-hand").innerHTML = `<div class="hinfo"><button class="pile draw" id="pile-draw" title="山（デッキ全体も見られる）"><i></i>山<b>${g.draw.length}</b></button><span class="left">${left}</span><span class="rsv" title="${resInfo().name}：${resInfo().tip}。普通の石を${RESERVE_STEP}回打つと1つ貯まる（上限${RESERVE_MAX}）">${resInfo().short} ${"<i class=on></i>".repeat(g.reserve)}${g.reserve < RESERVE_MAX ? `<i class="half${g.reserveStep ? " on1" : ""}"></i>` : ""}${"<i></i>".repeat(Math.max(0, RESERVE_MAX - g.reserve - 1))}</span><span class="hmax">手札${g.hand.length}/${HAND_MAX}</span><button class="pile" id="pile-disc" title="捨て札を見る"><i></i>捨<b>${g.discard.length}</b></button><button class="pile ex" id="pile-ex" title="除外を見る"><i></i>除<b>${g.exile.length}</b></button></div>
    <div class="cards ${g.hand.length > 5 ? "many" : ""}" style="grid-template-columns:repeat(${Math.max(5, g.hand.length)},minmax(0,1fr))">${g.hand.map((c, i) => {
      const def = CARDS[c.key], ok = canPlaceAnywhere(c), dead = !ok && (!isMason() || g.reserve <= 0 || !canKasaneAnywhere(c));
      const shapeKey = i === g.sel ? curKey() : shapeOfCard(c);
      return `<button class="card ${i === g.sel ? "sel" : ""} ${def.rar ? "sp" : ""} ${ok ? "" : dead ? "cant dead" : "cant"}" data-i="${i}" data-id="${c.id}" ${g.busy || g.over ? "disabled" : ""}>
        <span class="k">${i + 1}</span>${def.effect === "mixed" ? mixedSvg(c.key, i === g.sel ? g.oi : 1) : i === g.sel ? orientSvg(shapeKey) : shapeSvg(shapeKey, 40)}<b>${def.name}${c.plus ? "＋" : ""}${c.key === "tsumi" ? `<small>（${["1つ", "二子", "団子"][Math.min(g.tsumi, 2)]}）</small>` : ""}${c.key === "kagami" ? `<small>（${(SHAPE_NAME[shapeOfCard(c)] || "普通の石").replace("石", "")}）</small>` : ""}${(def.effect === "nobi" || def.dir) && i === g.sel ? `<small>${"↑→↓←"[g.oi % 4]}</small>` : ""}</b>${ok ? "" : dead ? `<small>${def.shape === "normal" ? "置けない" : "使えない"}</small>` : "<small>重ね置き可</small>"}</button>`;
    }).join("") || `<p class="empty">手札なし</p>`}</div>`;
  animateHand(prevHand);
  const dis = g.busy || g.over ? "disabled" : "";
  $("#g-btns").innerHTML = g.over ? `<button class="main" id="b-next">次へ</button>` :
    `<button id="b-rot" ${dis}>回転<i class="kh"> R</i></button><button id="b-flip" ${dis}>反転<i class="kh"> F</i></button><button id="b-single" class="${g.kasane ? "on" : ""}" title="${resInfo().tip}" ${dis || g.rendan || (g.reserve <= 0 && !g.kasane) ? "disabled" : ""}>${resInfo().btn}<i class="kh"> Q</i></button><button id="b-pass" ${dis}>パス<i class="kh"> P</i></button>${g.sel >= 0 && CARDS[g.hand[g.sel].key].action === "kumotsu" ? `<button id="b-place" class="main" ${dis}>使う</button>` : `<button id="b-place" class="main" ${dis || g.cursor < 0 || (g.sel < 0 && !g.rendan) ? "disabled" : ""}>置く</button>`}`;
  $("#g-msg").innerHTML = `<p class="mdesc">${descLine()}</p><p class="mstat">${info || g.msg || ""}</p>`;
  fitDesc();
  bindGame();
}
function metaLabel(rec) {
  const t = game.pTurn;
  if (rec.perm) return rec.label || "杭";
  if (rec.konjo) return "根" + Math.max(0, rec.konjoUntil - t + 1);
  if (rec.armor) return "鎧";
  if (rec.doll) return "身";
  if (rec.seed) return "復";
  if (rec.dodai) return "土";
  if (rec.timer && rec.timer.type === "tanemaki") return "種" + Math.max(0, rec.timer.placed + 2 - t);
  if (rec.timer && rec.timer.type === "bunretsu" && rec.timer.times < 3) return "分" + (3 - ((t - rec.timer.placed) % 3 || 0));
  if (rec.grow && rec.grow.left > 0) return rec.grow.type === "nobi" ? "↑→↓←"[rec.grow.dir] : "蔓";
  if (rec.shield) return "盾" + Math.max(0, rec.shieldUntil - t + 1);
  return rec.label || "";
}
// CPUの効果つきの石の説明
const FX_DESC = {
  kui: "石を1つ置く。この石は取られない", bomb: "石を1つ置く。取ると、その上下左右のあなたの石がすべて1つずつ取られる（取った石も。隣に爆弾石があれば連鎖する）",
  negaeri: "石を1つ置き、隣のあなたの石を1つ白に変える", shirokuro: "二子に置く。片方はあなたの色（不利な点に置かれる）",
  matta: "石を1つ置く。あなたの次の1手は、この石の上下左右に置けない", kinsoku: "石を1つ置く。あなたの次の1手は、この石の周り3×3に置けない",
  tane: "石を1つ置く。2手後に隣に白い石が生える", bun: "石を1つ置く。3手ごとに隣に白い石が増える（3回）",
};
// 盤の点の説明（あなたの石・CPUの石・置けない点）。説明がなければ空
function pointDesc(p) {
  const v = game.board.cells[p], rec = game.meta.get(p);
  if (v === P && rec && metaDesc(rec)) return "<b>あなたの石</b>　" + metaDesc(rec);
  if (v === C && rec) {
    const parts = [];
    if (rec.fake) parts.push("偽の石：CPUの石がつながると、すぐにその連（4つ以下）があなたの色に変わる");
    if (rec.perm) parts.push("杭：この石は取られない");
    if (rec.bomb) parts.push("爆弾石：取ると、その上下左右のあなたの石がすべて1つずつ取られる（取った石も。隣に爆弾石があれば連鎖する）");
    if (rec.cgrow && rec.cgrow.type === "tane") parts.push(`種まき石：あと${Math.max(0, rec.cgrow.at - game.cTurn)}手（CPUの手番）で隣に白い石が生える`);
    if (rec.cgrow && rec.cgrow.type === "bun" && rec.cgrow.left > 0) parts.push(`分裂石：あと${rec.cgrow.left}回、3手ごとに隣に白い石が増える（次はCPUの手番であと${Math.max(0, rec.cgrow.next - game.cTurn)}手）`);
    if (parts.length) return "<b>CPUの石</b>　" + parts.join("　");
  }
  if (v === EMPTY) {
    if (game.board.cursed && game.board.cursed.has(p)) return "<b>呪われた点</b>　終局までCPUは置けず、あなたの地として数える";
    if (game.noEntry && game.noEntry.has(p)) return "<b>立入禁止の点</b>　この局の間、CPUは置けない（あなたは置ける。地としては数えない）";
    if ((game.pending || []).some(s => s.rsv && s.p === p)) return "<b>予約した点</b>　次の自分の手番の終わりに、空いていれば石が置かれる";
    if (game.pBanPattern === p) return "<b>結界</b>　CPUの次の③まで、あなたはこの点に置けない（CPUは置ける）";
    if (pBan().has(p)) return "<b>置けない点</b>　CPUの待った石・通行止め石の効果で、あなたの次の1手はこの点に置けない";
    if (!game.over && cpuBan().has(p)) return "<b>CPUが置けない点</b>　待った石・通行止め石・聖域石・立入禁止石の効果で、CPUはここに置けない";
  }
  return "";
}
function metaDesc(rec) {
  const parts = [];
  if (rec.perm) parts.push(rec.kusabi ? "楔石：ずっと取られない。終局時に消える" : rec.label === "柱" ? "大黒柱：対局の終わりまで取られない" : "杭石：取られない");
  if (rec.konjo) parts.push(`根性石：あと${Math.max(0, rec.konjoUntil - game.pTurn + 1)}手（自分の手番）取られない`);
  if (rec.shield) parts.push(`盾：あと${Math.max(0, rec.shieldUntil - game.pTurn + 1)}手（自分の手番）取られない`);
  if (rec.armor) parts.push("鎧石：1回目に取られるときは残る");
  if (rec.doll) parts.push("身代わり人形：連が取られるとき、これだけが取られる");
  if (rec.seed) parts.push("復活石：取られると、その点に石が生える");
  if (rec.dodai) parts.push("土台石：普通の石を重ねて置くと、上下左右の空き点すべてに石が置かれる");
  if (rec.timer && rec.timer.type === "tanemaki") parts.push(`種まき石：あと${Math.max(0, rec.timer.placed + 2 - game.pTurn)}手で隣に石が生える`);
  if (rec.timer && rec.timer.type === "bunretsu") parts.push(`分裂石：3手ごとに隣に増える（あと${3 - rec.timer.times}回）`);
  if (rec.grow && rec.grow.left > 0) parts.push(`${rec.grow.type === "nobi" ? "伸び石" : "蔓石"}：あと${rec.grow.left}手番、伸びようとする`);
  if (rec.trap) parts.push(CARDS[{ wana: "wana", jirai: "jirai", noroi: "noroi", hofuku: "hofuku" }[rec.trap]].name + "：" + CARDS[rec.trap].desc.replace(/^1つ置く。/, ""));
  if (rec.kekkai) parts.push("聖域石：上下左右の空き点にCPUは置けない");
  if (rec.fake) parts.push("偽の石：CPUの石がつながると、すぐにその連（4つ以下）があなたの色に変わる");
  return parts.join("　");
}
function cardDesc(card, sel) {
  const def = CARDS[card.key];
  const kas = sel && game.kasane ? "（重ね置き：自分の石と重なる点は飛ばして置く。気合を1つ使う）" : "";
  if (card.plus) return `<b>${def.name}＋</b>：${def.short}。${PLUS_NOTE_OF().replace("＋：", "")}${kas}`;
  return `<b>${def.name}</b>：${def.short}${kas}`;
}
function cpuSlotDesc(i) {
  const s = slotAt(i), name = slotName(s);
  let r = "";
  if (s.s === "normal" && !s.force && i === 2 && game.range3) r = `　範囲：策士の読み（CPUが最後に打った石の近く） ${game.range3.h}×${game.range3.w}`;
  else if (s.s !== "normal" || s.force) {
    if (i === 2 && game.range3) r = `　範囲：${RANGE_DESC[s.r]} ${game.range3.h}×${game.range3.w}`;
    else r = `　範囲：${RANGE_DESC[s.r]}（予告なし）`;
  }
  return `<b>CPU${"①②③"[i]} ${name}</b>：${s.fx ? FX_DESC[s.fx] : SHAPE_DESC[s.s]}${r}`;
}
function descLine() {
  if (game.descNote) return game.descNote;
  if (game.sel >= 0 && game.hand[game.sel]) return cardDesc(game.hand[game.sel], true);
  return game.over ? "終局" : "手札を選んで、盤に置く（CPUの①②③を押すと説明）";
}
function setDesc(html) { const el = $("#g-msg .mdesc"); if (el) { el.innerHTML = html; fitDesc(); } }
// 説明が1行に入らないときは折り返す。入りきらなければ文字を小さくし、それでも入らなければ下の行（状況）を隠す
function fitDesc() {
  const box = $("#g-msg"), el = box && box.querySelector(".mdesc"), st = box && box.querySelector(".mstat");
  if (!el) return;
  box.classList.remove("long", "xlong"); el.style.fontSize = "";
  if (el.scrollWidth <= el.clientWidth + 1) return;
  const cs = getComputedStyle(box), room = box.clientHeight - parseFloat(cs.paddingTop) - parseFloat(cs.paddingBottom);
  const over = () => el.scrollHeight + (st && st.offsetParent ? st.offsetHeight + 2 : 0) > room + 1;
  box.classList.add("long");
  for (let fs = 13; fs >= 11 && over(); fs--) el.style.fontSize = fs + "px";
  if (!over()) return;
  box.classList.add("xlong"); el.style.fontSize = "";
  for (let fs = 13; fs >= 11 && over(); fs--) el.style.fontSize = fs + "px";
}
// 混ざった形の石の絵（自分の色は塗り、相手の色は白抜き）。向きは oi
function mixedSvg(key, oi, size = 40) {
  let cells;
  if (key === "shirokuro") { const [dr, dc] = DIRS[oi % 4]; cells = [[0, 0, P], [dr, dc, C]]; }
  else if (key === "oreo" || key === "gyaku") {
    const o = orients("sanren").all[oi % orients("sanren").all.length];
    const mid = o.cells.find(a => o.cells.filter(b => b !== a).every(b => Math.abs(a[0] - b[0]) + Math.abs(a[1] - b[1]) === 1));
    cells = o.cells.map(a => [a[0], a[1], (a === mid) === (key === "oreo") ? C : P]);
  } else {
    const o = orients("dango").all[oi % orients("dango").all.length];
    cells = o.cells.map(([r, c]) => [r, c, ((r - o.ar) + (c - o.ac) + oi) % 2 === 0 ? P : C]);
  }
  const r0 = Math.min(...cells.map(a => a[0])), c0 = Math.min(...cells.map(a => a[1]));
  cells = cells.map(([r, c, v]) => [r - r0, c - c0, v]);
  const h = Math.max(...cells.map(a => a[0])) + 1, w = Math.max(...cells.map(a => a[1])) + 1, m = Math.max(h, w, 2), u = size / m;
  const ox = (size - w * u) / 2, oy = (size - h * u) / 2;
  return `<svg viewBox="0 0 ${size} ${size}" width="${size}" height="${size}" aria-hidden="true">` + cells.map(([r, c, v]) =>
    `<circle cx="${ox + (c + .5) * u}" cy="${oy + (r + .5) * u}" r="${u * .38}" ${v === P ? `fill="var(--stone)"` : `fill="none" stroke="var(--stone)" stroke-width="2"`}/>`).join("") + `</svg>`;
}
function orientSvg(key) {
  const o = orients(key).all[game.oi], size = 40, m = Math.max(o.h, o.w, 2), u = size / m;
  const ox = (size - o.w * u) / 2, oy = (size - o.h * u) / 2;
  return `<svg viewBox="0 0 ${size} ${size}" width="${size}" height="${size}">` + o.cells.map(([r, c]) => `<circle cx="${ox + (c + .5) * u}" cy="${oy + (r + .5) * u}" r="${u * .42}" fill="var(--stone)"/>`).join("") + `</svg>`;
}
function selectCard(i) {
  if (game.busy || game.over || i >= game.hand.length || game.rendan) return;
  game.moveFrom = -1;
  game.descNote = "";
  if (game.sel === i) rotate(); else { game.sel = i; game.oi = 0; game.kasane = false; game.cursor = -1; } // 別の石を選んだら仮置きを外す
  renderGame();
}
// 石工の重ね置きに使えない石なら、その理由（使えるなら ""）。2026-12-17 作者の判断
function kasaneBlock(card) {
  const def = CARDS[card.key];
  if (def.action) return "置かない石は重ね置きできない";
  if (card.key === "tsumi" || def.effect === "sandan") return "積み石・散弾石は重ね置きできない";
  if (def.effect === "mixed" || card.key === "shirokuro") return "白と黒の混ざった石は重ね置きできない";
  if (shapeOfCard(card) === "normal") return "この石は今は1つ置く石";
  return "";
}
// 貯めるもののボタン（Q）：石工は重ね置き、軽業師は持ち替え、策士は策
function pressGauge() {
  if (game.busy || game.over || game.rendan) return;
  if (run.chara.key === "acro") return useSwap();
  if (run.chara.key === "tact") return useSaku();
  if (game.sel < 0) { game.msg = "先に手札を選ぶ"; return renderGame(); }
  if (!game.kasane) {
    const why = kasaneBlock(game.hand[game.sel]);
    if (why) { game.msg = why; return renderGame(); }
    if (game.reserve <= 0) { game.msg = "気合がない（普通の石を2回打つと1つ貯まる）"; return renderGame(); }
  }
  game.kasane = !game.kasane; renderGame();
}
// 軽業師：持ち替え（選んだ手札を捨てて1枚引く。手数は使わない）
function useSwap() {
  if (game.sel < 0) { game.msg = "持ち替え：捨てる手札を選んでから押す"; return renderGame(); }
  if (game.reserve <= 0) { game.msg = "持ち替えがない（普通の石を2回打つと1つ貯まる）"; return renderGame(); }
  const card = game.hand.splice(game.sel, 1)[0];
  game.discard.push(card); game.reserve--; game.log.res_used++;
  const c = drawOne();
  game.msg = `持ち替え：${cardName(card.key)}を捨てて、` + (c ? (addToHand(c), `${cardName(c.key)}を引いた。`) : "引ける石がなかった。") + (game.inkyoNote || "");
  game.inkyoNote = ""; game.sel = -1; game.cursor = -1; game.oi = 0; game.moveFrom = -1;
  renderGame();
}
// 策士：策（CPUの③の範囲を上下左右に1マスずらす）
function useSaku() {
  if (game.reserve <= 0) { game.msg = "策がない（普通の石を2回打つと1つ貯まる）"; return renderGame(); }
  if (!game.range3) { game.msg = "策：ずらす③の範囲がない"; return renderGame(); }
  const R = game.range3V || game.range3;
  const dirs = [["↑ 上", -1, 0], ["→ 右", 0, 1], ["↓ 下", 1, 0], ["← 左", 0, -1]];
  // 盤の外にはみ出してもよいが、盤に1列（1行）は残す
  const moved = d => ({ ...R, r0: R.r0 + d[1], c0: R.c0 + d[2] });
  const ok = d => !!clipRange(moved(d));
  modal(`<h3>策：③の範囲をずらす向き</h3><p class="note">策を1つ使って、③の範囲を1マス動かす。盤からはみ出した分は範囲から外れる（反対に動かせば戻る）。動かした先に③が置けなくなれば封じられる。</p><div class="sakubtns">${dirs.map((d, i) => {
    let note = "";
    if (ok(d)) {
      const R2 = clipRange(moved(d)), ban = cpuBan(), cur = game.range3;
      const k = placementsIn(game.board, slot3().s, R2).filter(m => !m.pts.some(q => ban.has(q))).length;
      const size = R2.h !== cur.h || R2.w !== cur.w ? `${R2.h}×${R2.w}・` : "";
      note = size + (k ? `残り${k}通り` : "封じる！");
    }
    return `<button data-d="${i}" ${ok(d) ? "" : "disabled"}>${d[0]}<small>${ok(d) ? note : "これ以上動かせない"}</small></button>`;
  }).join("")}</div>`, [{ label: "やめる" }]);
  $("#modal").querySelectorAll("[data-d]").forEach(el => el.onclick = () => {
    $("#modal").hidden = true;
    const d = dirs[+el.dataset.d];
    setRange3(moved(d));
    game.reserve--; game.log.res_used++;
    game.blocked3 = remaining3(game.board) === 0;
    game.msg = `策：③の範囲を${d[0].slice(2)}へ1マスずらした。` + (game.blocked3 ? "③を封じた！" : "");
    renderGame();
  });
}
function rotate() { game.oi = (game.oi % 4 + 1) % 4 + (game.oi >= 4 ? 4 : 0); }
function flip() { game.oi = game.oi ^ 4; }
function pointFromEvent(e) {
  const svg = $("#board"), rect = svg.getBoundingClientRect(), n = game.n;
  const W = PAD * 2 + (n - 1) * CELL, scale = Math.min(rect.width, rect.height) / W;
  const ox = rect.left + (rect.width - W * scale) / 2, oy = rect.top + (rect.height - W * scale) / 2;
  const c = Math.round(((e.clientX - ox) / scale - PAD) / CELL), r = Math.round(((e.clientY - oy) / scale - PAD) / CELL);
  return r >= 0 && r < n && c >= 0 && c < n ? r * n + c : -1;
}
function bindGame() {
  $("#menu").onclick = () => modal(`<h3>メニュー</h3>`, [{ label: "遊び方", go: howTo }, { label: "この対局をあきらめる（3ダメージ）", go: () => { if (!game.over) finishBattle(true); } }, { label: "最初からやり直す", go: confirmRestart }, { label: "テスト用：石を手札に足す", go: debugAddStone }, { label: "テスト用：この局を勝ちにする", go: () => { if (!game.over) finishBattle(false, true); } }, { label: "閉じる", main: true }]);
  $("#pile-draw").onclick = () => gameDeckModal(1);
  $("#pile-disc").onclick = () => gameDeckModal(3);
  $("#pile-ex").onclick = () => gameDeckModal(4);
  document.querySelectorAll("#g-hand .card").forEach(el => {
    el.onpointerenter = e => { if (e.pointerType === "mouse") setDesc(cardDesc(game.hand[+el.dataset.i], false)); };
    el.onpointerleave = e => { if (e.pointerType === "mouse") setDesc(descLine()); };
  });
  document.querySelectorAll("#g-cpu .chip").forEach(el => el.onclick = () => { game.descNote = cpuSlotDesc(+el.dataset.i); setDesc(game.descNote); });
  document.querySelectorAll("#g-hand .card").forEach(el => el.onclick = () => selectCard(+el.dataset.i));
  if (game.over) { $("#b-next").onclick = goNext; return; }
  $("#b-rot").onclick = () => { if (game.sel >= 0) { rotate(); renderGame(); } };
  $("#b-flip").onclick = () => { if (game.sel >= 0) { flip(); renderGame(); } };
  $("#b-single").onclick = pressGauge;
  $("#b-pass").onclick = playerPass;
  $("#b-place").onclick = () => (game.sel >= 0 && CARDS[game.hand[game.sel].key].action === "kumotsu" ? useKumotsu() : playerPlace());
  const svg = $("#board");
  svg.onpointermove = e => {
    if (e.pointerType !== "mouse") return;
    const p = pointFromEvent(e);
    if (game.rendan) { if (p !== game.cursor) { game.cursor = p; renderGame(); } return; }
    if (game.sel < 0) { const d = p >= 0 ? pointDesc(p) : ""; setDesc(d || descLine()); return; }
    if (p !== game.cursor) { game.cursor = p; renderGame(); }
  };
  svg.onpointerleave = e => { if (e.pointerType === "mouse" && game.cursor >= 0) { game.cursor = -1; renderGame(); } };
  svg.onpointerdown = e => {
    const p = pointFromEvent(e);
    if (p < 0) return;
    const pd = pointDesc(p);
    if (game.busy || game.over) { if (pd) { game.descNote = pd; setDesc(pd); } return; }
    // 石のある点：選んだ石の形がその点を使わない（オセロの間の点など）なら、ふつうに置く操作にする
    const overStone = () => { if (game.sel < 0) return true; const pv = preview(p); if (pv && (pv.kuzushi !== undefined || pv.dodaiAt !== undefined)) return false; return !(pv && pv.pts && pv.pts.length && !pv.pts.includes(p)); };
    if (pd && game.board.cells[p] !== EMPTY && !game.rendan && (game.sel < 0 || (CARDS[game.hand[game.sel].key].action !== "ayumi")) && overStone()) { game.descNote = pd; setDesc(pd); return; } // 石のある点は置けないので、説明だけ出す
    if (game.rendan) { if (e.pointerType === "mouse" || p === game.cursor) { game.cursor = p; playerPlace(); } else { game.cursor = p; renderGame(); } return; }
    if (game.sel < 0) { if (pd) { game.descNote = pd; setDesc(pd); return; } game.msg = "先に手札を選ぶ"; renderGame(); return; }
    if (e.pointerType === "mouse" || p === game.cursor) { game.cursor = p; playerPlace(); }
    else { game.cursor = p; renderGame(); }
  };
}
function debugAddStone() {
  const keys = Object.keys(CARDS).filter(k => k !== "normal");
  modal(`<h3>テスト用：手札に足す石</h3><p class="note">デッキには入らない（この対局の手札にだけ足す）。</p><div class="dellist">${keys.map(k => `<button data-k="${k}">${shapeSvg(CARDS[k].shape, 22)}${cardName(k)}</button>`).join("")}</div>`, [{ label: "閉じる", main: true }]);
  $("#modal").querySelectorAll("[data-k]").forEach(el => el.onclick = () => {
    if (game.hand.length >= HAND_MAX) { game.msg = `手札が上限（${HAND_MAX}枚）なので足せない`; $("#modal").hidden = true; renderGame(); return; }
    game.hand.push({ id: run.nextId++, key: el.dataset.k, temp: true });
    game.msg = `テスト用：${cardName(el.dataset.k)}を手札に足した`;
    $("#modal").hidden = true; renderGame();
  });
}
function goNext() {
  if (!game.result || game.result.used) return;
  game.result.used = true;
  clearTimeout(game.resultTimer);
  $("#modal").hidden = true;
  afterBattle(game.result.win, game.result.isBoss);
}
document.addEventListener("keydown", e => {
  if ($("#game").hidden || !game || !$("#modal").hidden) return;
  const k = e.key.toLowerCase();
  if (k >= "1" && k <= String(HAND_MAX)) selectCard(+k - 1);
  else if (k === "r" && game.sel >= 0) { rotate(); renderGame(); }
  else if (k === "f" && game.sel >= 0) { flip(); renderGame(); }
  else if (k === "q") pressGauge();
  else if (k === "p") playerPass();
  else if (k === "enter") playerPlace();
  else if (e.key === "W" && e.shiftKey && !game.over) finishBattle(false, true); // 試作用: その対局を勝ちにする
});
window.__ev = s => eval(s); // 試作の自動テスト用
flushPendingRun();
renderTitle();
}
