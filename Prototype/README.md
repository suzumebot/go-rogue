# 囲碁ローグライト（仮） ブラウザ試作 一式

Unity版に移る前の、ブラウザ試作のソースとテストです。「試作ではどう動いていたか」を確かめる元として使います。

## 遊び方
- `index.html` をブラウザで開く（試作そのもの。公開版と同じ中身）
- `goroguelite_local.html` は同じものの写し。パソコンで開いて遊ぶと、プレイ記録をスプレッドシートへ送れる

## ファイル
| ファイル | 中身 |
|---|---|
| `core.js` | 囲碁のルール（石を置く・取る・コウ・地の計算）、石の形、CPUの手の選び方 |
| `data.js` | データ：特殊石（CARDS）、CPU（CPUS）、章とマップ（CHAPTERS）、キャラクター（CHARACTERS）、難易度（DIFFS） |
| `ui.js` | 画面と進行：対局の流れ、特殊石の効果、演出、マップ・報酬・修行場、プレイ記録の送信 |
| `shell.html` | 画面の見た目（CSS）と土台のHTML |
| `build.py` | 上の4つをつないで `index.html` を作る（`python3 build.py`） |
| `tests/` | 石のテスト（113件）。`python3 tests/run.py` で動く。書き方は `tests/README.md` |
| `bot.js` | 自動で対局する簡単なプレイヤー（バランスの見積もり用） |
| `sim_exp.py` | 自動対局をたくさん回して、キャラ・石・ボスの勝率を見るスクリプト |
| `gas_receiver.gs` | プレイ記録を受け取る Google Apps Script |

## 動かすのに必要なもの
- テストと自動対局：Python 3、Playwright（`pip install playwright`）、Chrome
- `tests/run.py` と `sim_exp.py` は Chrome の場所を `/usr/bin/google-chrome` にしているので、手元の環境に合わせて直す

## 仕様との関係
- ルールと決定事項は「囲碁ローグライト（仮）決定事項のまとめ」（Claude Docs）にまとめてある
- 特殊石の一覧は「囲碁ローグライト 特殊石の一覧」（表）にある
- 食い違いがあれば、決定事項のまとめが正。試作のコードは「そのとき実際にどう動いていたか」の記録
