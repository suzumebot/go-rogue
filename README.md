# go-rogue（ローグラ囲碁）

勝つたびに特殊な石を手に入れ、デッキを育てながら 5路から11路まで登っていく、1人用の「囲碁 × ローグライト」。CPU も特殊な石を使い、予告された「③の大技」をどう止めるかが勝負どころ。
unityroom で公開中（Unity / WebGL）：https://unityroom.com/games/rogura-igo （リポジトリ名などの英字名は go-rogue）。

今の作りの仕様は `Docs/spec_v1.0.md`、進み具合は `Docs/progress.md`。

## フォルダ構成

| フォルダ | 内容 |
|---|---|
| `Docs/` | 仕様書（最新版は番号が一番大きい `spec_v*.md`）、作業の進み具合（`progress.md`） |
| `Common/` | 共通部品（go-common）のコピー。どの版かは `Common/COMMON_VERSION.txt`。**ここは直接直さない** |
| `Tools/` | このゲーム用のツール。`sync_common.py` で共通部品の版を上げる |
| `Prototype/` | ブラウザ試作（2026-12-04 版）。ルールの手触りを確かめた元。石のテスト（`Prototype/tests/`、126件）は Unity 版でも同じ結果になるかの確認に使う。直すのは、HTML 版で見つかった不具合を直すときだけ（直したら `python3 build.py` と `python3 tests/run.py`。Unity 版の照合用の答えも `node Tools/Vectors/gen_core.js` で作り直す） |
| `go-rogue/` | Unity プロジェクト本体（Unity 2022.3.62f3、URP 2D、WebGL）。Unity Hub で開くときはこのフォルダを指定する |

## テスト

- ゲームのロジックのテスト（C#）：`Tools/LogicTests/`。ブラウザ試作と同じ動きをするかを照合する
- 試作の石のテスト：`Prototype/tests/`
- 画面のテストとプレイ記録の受け口の API テスト（Playwright）は、別のリポジトリ [go-rogue-tests](https://github.com/suzumebot/go-rogue-tests) にある。テストの全体像と役割分担もそちらの README に書いている

## 共通部品の版を上げる

```
python3 Tools/sync_common.py
```

隣の `go-common` の `Packages/` を `Common/` にコピーし、`Common/COMMON_VERSION.txt` を書き換える。

## 参考にするプロジェクト

| プロジェクト | 使うもの |
|---|---|
| go-drop | 3×3 の枠の形と向き（Piece・MoveGen）、複数石を置いたあとの取り（DropBoard.Place）、複数石の手の評価（CpuSearch・Evaluator）、置く前の予告、タッチの2段階の確定、色を1か所にまとめる Theme |
| go-common（GoCore） | 盤、超コウ、死活判定なしの地の計算（AreaScore）、MCTS・LiveSearch |
| go-climb | 候補手の決め方とパスの判断（NpcThinking）、強さの表（NpcLevels）、自動対局（BattleSim）、unityroom のランキング・X 投稿・音の管理表 |

## 方針

- 素材（効果音・BGM・画像）は git に入れない。ゲームに使うものだけを `go-rogue/Assets/Resources/Audio/SE`・`BGM` にコピーし、管理表（`Docs/sound_assets.csv`）に記録する。初回リリースは効果音なし（2026-12-16 作者の判断）
- GitHub のリポジトリは公開（2026-12-21、ゲームの公開と同時）。ライセンスは付けていない（閲覧用）
- `Common/` は他のゲームと共有する部品（go-common）のコピーで、閲覧用として公開している（ライセンスなし）
- unityroom の HMAC 認証キーは git に入れない
- 実装は、Unity で確認して OK が出てからコミットする
- 色と表示の言い回しは、それぞれ1か所にまとめる（後でまとめて差し替えるため）
