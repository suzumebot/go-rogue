// 囲碁ローグライト：プレイ記録の受け口
// Apps Script に貼り付けて、ウェブアプリとして公開する（スプレッドシートはIDで指定する）
// 記録の種類（battle / run / consent）ごとにタブを分け、項目ごとに1列。中身の多い項目はJSONのまま1列に入れる

// 2026-12-20：本物の受け口をデプロイし直し、合言葉と記録用シートを新しくした。このファイルは新しい受け口（Unity 版が送る先）を表す。
// ブラウザ試作（Prototype/ui.js など）は、前の受け口（前の合言葉・前のシート）に送るまま残している（作者の判断）。
const TOKEN = "goroguelite-honban"; // 合言葉。ゲームから送るものと同じにする（2026-12-20 に新しい受け口へ変えた。Unity 版の log_endpoint.json と同じ）
const SPREADSHEET_ID = "1npiX_FJ6I-HSCbC8OAiXSwJALaJCQL-g0KtWwSJ58jw";

const COMMON = ["kind", "ver", "pid", "device", "sent_at"];
const COLUMNS = {
  battle: COMMON.concat(["run_id", "chara", "diff", "ch", "floor", "node", "cpu", "size", "komi", "phase2", "result",
    "margin", "p_score", "c_score", "p_moves", "c_moves", "hp_before", "hp_after", "sealed", "passes", "res_used", "secs", "deck", "used"]),
  run: COMMON.concat(["run_id", "chara", "diff", "result", "reach_ch", "reach_floor", "bosses", "wins", "hp_end", "deck_end", "rewards", "rests", "mins"]),
  consent: COMMON.concat(["choice", "when"]),
};

function doPost(e) {
  try {
    const body = JSON.parse(e.postData.contents);
    if (body.token !== TOKEN) return reply({ ok: false, error: "token" });
    const data = body.data || {};
    const kind = String(data.kind || body.kind || "");
    // 知っている種類かは、COLUMNS が自分で持っている名前かで決める（2026-12-11 から）。
    // COLUMNS[kind] だけで決めると、toString・constructor・__proto__ のような、どのオブジェクトにも最初からある名前が
    // 「知っている種類」と誤って判定され、その名前のタブができたうえでエラーになっていた
    const cols = Object.prototype.hasOwnProperty.call(COLUMNS, kind) ? COLUMNS[kind] : null;
    const ss = SpreadsheetApp.openById(SPREADSHEET_ID);
    if (!cols) { // 知らない種類は log タブにそのまま残す
      const sh = ss.getSheetByName("log") || ss.insertSheet("log");
      sh.appendRow([new Date(), toCell(kind), toCell(String(body.from || "")), toCell(JSON.stringify(data))]);
      return reply({ ok: true, sheet: "log" });
    }
    const sh = ss.getSheetByName(kind) || ss.insertSheet(kind);
    if (sh.getLastRow() === 0) { sh.appendRow(["received_at"].concat(cols)); sh.setFrozenRows(1); }
    const row = [new Date()].concat(cols.map(k => toCell(data[k])));
    sh.appendRow(row);
    return reply({ ok: true, sheet: kind, row: sh.getLastRow() });
  } catch (err) {
    return reply({ ok: false, error: String(err) });
  }
}

// シートに入れる値に直す。appendRow は手で入力したときと同じように文字を読み替える
// （「=1+1」が式になる、「0123」が 123 になる、「2026-12-09」が日付になる など）ので、
// 文字は先頭に ' を付けて「文字のまま」入れる（' はシートの値には残らない）。数値・真偽値はそのまま。
// 2026-12-10 から（それより前の行は、文字が読み替えられている場合がある）
function toCell(v) {
  if (v === undefined || v === null) return "";
  if (typeof v === "object") return "'" + JSON.stringify(v);
  if (typeof v === "string") return v === "" ? "" : "'" + v;
  return v; // 数値・真偽値はそのまま
}

function doGet() {
  return reply({ ok: true, msg: "alive" });
}

function reply(obj) {
  return ContentService.createTextOutput(JSON.stringify(obj)).setMimeType(ContentService.MimeType.JSON);
}
