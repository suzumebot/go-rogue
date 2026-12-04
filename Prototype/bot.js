// 自動対局用の簡単なプレイヤー（ブラウザの試作の中で __ev から動かす）
// 盤面の評価（evaluate）＋効果ごとのおおまかな加点で、一番よさそうな手を選ぶ
(function () {
  const Q = [];
  window.setTimeout = (f) => { Q.push(f); return Q.length; };
  window.clearTimeout = () => {};
  renderGame = () => {};
  let RESULT = null, USED = {};
  finishBattle = function (resigned, forceWin, cpuResigned) {
    game.over = true; game.busy = true;
    for (const [p, rec] of [...game.meta.entries()]) if (rec.kusabi) { game.board.cells[p] = EMPTY; game.meta.delete(p); }
    const s = scoreNow(), margin = s.p - (s.c + game.komi);
    RESULT = { win: !!(forceWin || cpuResigned || (!resigned && margin > 0)), margin, cpuResigned: !!cpuResigned, moves: game.moves };
  };
  const GEN = { seicho: 5, tanemaki: 6, ishizue: 5, tate: 8, yoroi: 6, konjo: 6, nobi: 7, tane: 6, doll: 6, bunretsu: 7, tsuru: 8, perm: 7, kusabi: 6, souji: 3, migawari: 4 };
  function size(key) { return SHAPES[key] ? orients(key).all[0].cells.length : 1; }
  function bonus(card, pv) {
    const def = CARDS[card.key], g = game;
    let b = 0;
    if (g.range3 && !g.blocked3 && pv.rem === 0) b += 12 + (run.chara.key === "tact" ? 12 : 0);
    if (g.single) return b - 6;
    const e = def.effect;
    const inR = (pv.placed || pv.pts || []).some(q => g.range3 && inRange(g.n, g.range3, q));
    switch (e) {
      case "draw1": b += 8; break;
      case "hayauchi": b += 18; break;
      case "tobiishi": b += g.reserve < 2 ? 4 : 0; break;
      case "sakiokuri": b += 5; break;
      case "fuji": b += inR ? 8 : 0; break;
      case "yomisuji": b += inR ? 8 : 0; break;
      case "ashidome": b += (size(slotAt(g.slot).s) - 1) * 8; break;
      case "matta": b += 4; break;
      case "kinsoku": b += 7; break;
      case "yudo": b += g.range3 ? 6 : 0; break;
      case "trap": b += 5; break;
      case "kekkai": b += 7; break;
      case "fuin": b += 20; break;
      case "nottori": b += size(slot3().s) * 12; break;
      case "rendan": b += 8; break;
      default: if (GEN[e] !== undefined) b += GEN[e];
    }
    return b;
  }
  const val = (board) => evaluate(board, P);
  function cands() {
    const g = game, n = g.n, out = [];
    for (let i = 0; i < g.hand.length; i++) {
      const card = g.hand[i], def = CARDS[card.key];
      const singles = [false];
      if (run.chara.key === "mason" && g.reserve > 0 && card.key !== "normal") singles.push(true);
      for (const single of singles) {
        g.sel = i; g.single = single; g.moveFrom = -1;
        if (!single && def.action === "kumotsu") { if (g.hand.length < 2) continue; out.push({ i, single, kumotsu: true, v: val(g.board) + 4 }); continue; }
        if (!single && def.action === "ayumi") {
          for (let a = 0; a < n * n; a++) if (g.board.cells[a] === P) for (const p of neighbors(a)) {
            g.moveFrom = a; const pv = preview(p);
            if (pv && !pv.bad && pv.res) out.push({ i, single, oi: 0, p, a, v: val(pv.res.board) + bonus(card, pv) });
          }
          g.moveFrom = -1; continue;
        }
        const key = single ? "normal" : shapeOfCard(card);
        let nOi = SHAPES[key] ? orients(key).all.length : 1;
        if (!single && (def.dir || card.key === "shirokuro")) nOi = 4;
        if (!single && def.effect === "mixed") nOi = Math.max(nOi, 2);
        for (let oi = 0; oi < nOi; oi++) {
          g.oi = oi;
          for (let p = 0; p < n * n; p++) {
            const pv = preview(p);
            if (!pv || pv.bad) continue;
            if (pv.sandan) {
              const pts = shuffle(pv.sandan.slice(), rng).slice(0, 3);
              const res = placeStones(g.board, P, pts, g.meta);
              out.push({ i, single, oi, p, v: val(res.board) + bonus(card, { pts }) });
              continue;
            }
            if (!pv.res) continue;
            out.push({ i, single, oi, p, v: val(pv.res.board) + bonus(card, pv) });
          }
        }
      }
    }
    g.sel = -1; g.single = false; g.oi = 0; g.moveFrom = -1;
    return out;
  }
  function useTools() {
    const g = game;
    // 軽業師：置けない札を持ち替える
    if (run.chara.key === "acro" && g.reserve > 0) {
      const i = g.hand.findIndex(c => !canPlaceAnywhere(c));
      if (i >= 0) { g.sel = i; useSwap(); USED["(持ち替え)"] = (USED["(持ち替え)"] || 0) + 1; }
    }
    // 策士：策で③を封じられるなら使う
    if (run.chara.key === "tact" && g.reserve > 0 && g.range3 && !g.blocked3 && slotAt(g.slot) && g.slot <= 2) {
      const R = g.range3V || g.range3, ban = cpuBan();
      for (const [dr, dc] of [[-1, 0], [0, 1], [1, 0], [0, -1]]) {
        const V = { ...R, r0: R.r0 + dr, c0: R.c0 + dc }, C2 = clipRange(V);
        if (!C2) continue;
        if (placementsIn(g.board, slot3().s, C2).filter(m => !m.pts.some(q => ban.has(q))).length === 0) {
          setRange3(V); g.reserve--; g.blocked3 = true; USED["(策)"] = (USED["(策)"] || 0) + 1; break;
        }
      }
    }
  }
  let BL = new Set(), blKey = "";
  function act() {
    const g = game;
    const k0 = g.actionsLeft + "/" + g.hand.length + "/" + g.moves;
    if (k0 !== blKey) { BL = new Set(); blKey = k0; }
    if (g.rendan) {
      let best = null;
      for (let p = 0; p < g.n * g.n; p++) { const pv = previewSimple(p); if (pv.bad) continue; const v = val(pv.res.board) + (g.range3 && pv.rem === 0 && !g.blocked3 ? 12 : 0); if (!best || v > best.v) best = { p, v }; }
      if (!best) { g.rendan = false; g.actionsLeft--; afterPlayer(); return; }
      g.cursor = best.p; playerPlace(); return;
    }
    useTools();
    const cs = cands();
    const cur = val(g.board);
    let best = null;
    for (const c of cs) { if (BL.has(c.i + ":" + c.p + ":" + c.oi + ":" + c.single)) continue; const v = c.v + rng() * 0.5; if (!best || v > best.vv) best = { ...c, vv: v }; }
    if (!best || best.vv < cur - 25) {
      // パス：普通の石を優先して捨てる
      let i = g.hand.findIndex(c => c.key === "normal"); if (i < 0) i = 0;
      if (!g.hand.length) { g.actionsLeft--; afterPlayer(); return; }
      g.sel = i; USED["(パス)"] = (USED["(パス)"] || 0) + 1; playerPass(); return;
    }
    const card = g.hand[best.i];
    const k = best.single ? card.key + "(1つだけ)" : card.key;
    USED[k] = (USED[k] || 0) + 1;
    g.sel = best.i; g.single = best.single; g.oi = best.oi || 0; g.cursor = best.p; g.moveFrom = best.a !== undefined ? best.a : -1;
    if (best.kumotsu) { useKumotsu(); return; }
    playerPlace();
    if (g.sel === best.i && !g.rendan && g.moveFrom < 0) BL.add(best.i + ":" + best.p + ":" + best.oi + ":" + best.single); // 置けなかった手は、この手のあいだ候補から外す
  }
  function onModal() {
    const m = $("#modal"), h = (m.querySelector("h3") || {}).textContent || "";
    const ids = [...m.querySelectorAll("[data-id]")];
    if (ids.length) {
      const hand = ids.map(el => game.hand.find(x => x.id === +el.dataset.id));
      let pick;
      if (h.includes("供物")) pick = hand.findIndex(c => c && c.key === "normal");
      else pick = hand.findIndex(c => c && c.key !== "normal");
      ids[pick >= 0 ? pick : 0].click(); return;
    }
    const b = m.querySelector(".mbtns button.main") || m.querySelector(".mbtns button");
    if (b) b.click(); else m.hidden = true;
  }
  window.botBattle = function (o) {
    // o = { chara, deck:[keys], cpu, ch, diff }
    const chara = CHARACTERS.find(c => c.key === o.chara);
    run = { diff: o.diff, hp: 10, maxHp: 10, ch: o.ch, floor: 0, deck: [], nextId: 1, seen: new Set(), nodeDone: [], chara };
    for (const k of o.deck) addCard(k, true);
    $("#modal").hidden = true;
    RESULT = null; USED = {}; Q.length = 0;
    startBattle(o.cpu, "normal");
    let guard = 0;
    while (!RESULT && guard++ < 3000) {
      while (Q.length && !RESULT) Q.shift()();
      if (RESULT) break;
      if (!$("#modal").hidden) { onModal(); continue; }
      if (game.over) break;
      if (!game.busy) { act(); if (guard === 2900) window.__stuckMsg = game.msg + " | sel=" + game.sel + " cursor=" + game.cursor + " hand=" + game.hand.map(c=>c.key).join(","); }
      else if (!Q.length) { game.busy = false; }
    }
    $("#modal").hidden = true;
    return { ...(RESULT || { win: false, margin: -999, stuck: true, why: window.__stuckMsg }), used: USED, guard };
  };
})();
