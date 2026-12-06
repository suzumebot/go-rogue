# Tools（go-rogue 専用のツール）

.NET のツールは、ゲームのロジック（`go-rogue/Assets/Scripts/Logic`）を `GameLogic/` を通してそのまま使います（C# 9 まで。Unity 2022.3 と同じ条件）。

| フォルダ・ファイル | 内容 |
|---|---|
| `GameLogic/` | ゲームのロジックをビルドするライブラリ |
| `LogicTests/` | ロジックのテスト（手で書いたテストと、試作と同じ結果になるかの照合） |
| `Vectors/` | 試作（`Prototype/core.js`）で作った照合用の答え（取りと地: `core_vectors.json`、範囲・CPU の1手・乱数: `cpu_vectors.json`、プレイヤーの手番: `match_vectors.json`）と、それを作るスクリプト（`gen_core.js`・`gen_cpu.js`・`gen_match.py`。gen_match.py は Python の playwright で試作をブラウザで動かす）。試作の data.js から Unity 版のデータ（`Logic/Data/GameData.Generated.cs`）を作るスクリプト（`gen_data.js`） |
| `sync_common.py` | 共通部品（go-common）の版を上げる |

## ロジックのテスト

```
dotnet run --project Tools/LogicTests -c Release
```

最後に「失敗 0」と出れば OK。

- ツールは net10.0。別の版の .NET しかない時は `-p:ToolsTfm=net8.0` を付ける
- 照合用の答えは、試作のルールを直したときだけ `node Tools/Vectors/gen_core.js` で作り直す（Unity 版でルールを変えたときは、照合をやめて手で書いたテストにする）

## データを直す

石・CPU・章の数値や説明文は `Prototype/data.js` を直してから、次を動かす（`GameData.Generated.cs` は手で直さない）。

```
node Tools/Vectors/gen_data.js
```
