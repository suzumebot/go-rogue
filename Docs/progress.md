# 作業の進み具合

今の作りの仕様は Docs/spec_v1.0.md（2026-12-04）。

## これまで

- 2026-12-04 **リポジトリを作成**: go-drop・go-climb と同じ構成（Docs・Common・Tools・Unity プロジェクト go-rogue/）。Unity 2022.3.62f3、URP 2D（Universal 2D テンプレート）
  - 共通部品 go-common を Common/ にコピーし、Unity の Packages/manifest.json から読むようにした（com.goslot.gocore・com.gocommon.fx）
  - ブラウザ試作（2026-12-04 版）を Prototype/ に入れた。石のテスト 104件、3キャラ×全24体のCPUと自動で144局打って、エラーと止まる場面がないことを確かめた版
  - 仕様書 v1.0 を Docs/spec_v1.0.md に書き出した
- 2026-11-27〜12-04 ブラウザ試作でルールを決めた（経緯は Claude Docs の「囲碁ローグライト（仮）決定事項のまとめ v0.1」）

## これから

- Unity 版で決めること（spec_v1.0.md の最後の章）: フォント、セーブ、絵と音、データの持ち方、石のテストの移植、難易度ごとの探索
- ロジックの移植: 盤と取り（go-drop の DropBoard、GoCore）→ 特殊石の効果 → CPU の①②③と予告 → 1回の挑戦の流れ
