// 囲碁ローグライト：プレイ記録の受け口
// Apps Script に貼り付けて、ウェブアプリとして公開する（スプレッドシートはIDで指定する）
// 記録の種類（battle / run / consent）ごとにタブを分け、項目ごとに1列。中身の多い項目はJSONのまま1列に入れる

const TOKEN = "goroguelite-test"; // 合言葉。ゲームから送るものと同じにする
const SPREADSHEET_ID = "13Gy0s0-dJY-kA-h9pNK2TNhsxpwZg_QvXBMJs_BShqQ";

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
    const cols = COLUMNS[kind];
    const ss = SpreadsheetApp.openById(SPREADSHEET_ID);
    if (!cols) { // 知らない種類は log タブにそのまま残す
      const sh = ss.getSheetByName("log") || ss.insertSheet("log");
      sh.appendRow([new Date(), kind, String(body.from || ""), JSON.stringify(data)]);
      return reply({ ok: true, sheet: "log" });
    }
    const sh = ss.getSheetByName(kind) || ss.insertSheet(kind);
    if (sh.getLastRow() === 0) { sh.appendRow(["received_at"].concat(cols)); sh.setFrozenRows(1); }
    const row = [new Date()].concat(cols.map(k => {
      const v = data[k];
      if (v === undefined || v === null) return "";
      return typeof v === "object" ? JSON.stringify(v) : v;
    }));
    sh.appendRow(row);
    return reply({ ok: true, sheet: kind, row: sh.getLastRow() });
  } catch (err) {
    return reply({ ok: false, error: String(err) });
  }
}

function doGet() {
  return reply({ ok: true, msg: "alive" });
}

function reply(obj) {
  return ContentService.createTextOutput(JSON.stringify(obj)).setMimeType(ContentService.MimeType.JSON);
}
