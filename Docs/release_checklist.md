# 初回リリース（unityroom）の残作業リスト（2026-12-18 作成）

ゲームの名前は「ローグラ囲碁」（2026-12-17 決定）。go-climb・go-reel の Docs/release_checklist.md と同じ流れで、上から順に進める想定。
今の作りの仕様は Docs/spec_v1.0.md、進み具合は Docs/progress.md、Unity 版で足りないものは Docs/porting_gaps.md。
テストまわりの公開の手順は、転職相談の会話で管理している「自動テストの運用（引き継ぎ）」の 9章・10章。

【決めること】は、作者が決めてから進める。

## 0. 公開前に決めること
- [x] ランキングは入れない（2026-12-18 決定）
- [x] X のポスト（結果をポストするボタン）は入れる（2026-12-18 決定。作るのは 0.5章）
- [x] 石工の重ね置きの釣り合いと HP の厳しさは、リリースしてから試遊とβ版の記録で調整する（2026-12-20 決定。Docs/progress.md）
- [x] セーブ（途中から再開）は入れない（2026-12-16）
- [x] 効果音・BGM は初回リリースでは入れない（2026-12-16。管理表は Docs/sound_assets.csv）
- [x] 日本語フォントの焼き直し（使う文字だけのフォント）は後回し。初回は今の作り（実行中に Noto Sans JP から文字を足す）で出す（2026-12-16）

## 0.5 X のポスト（go-climb の ShareButton と同じ形）
- [x] 結果の画面（ゲームオーバー・踏破）に「結果をXでポスト」のボタンを作る（2026-12-18、go-rogue `f8109ac`。文の最初に #ローグラ囲碁、最後に #unityroom。文面は GameController.Run.cs の ShareText）
- [x] ゲームの URL を入れる：ゲーム固有ID を rogura-igo に決めた（2026-12-20）。`ShareButton.GameUrl` は https://unityroom.com/games/rogura-igo
- [ ] 限定公開で、ポストの文と URL が正しく出るか、ポップアップがブロックされずに開くかを確かめる（WebGL のビルドでだけ確かめられる）

## 1. テスト用の機能を隠す（Docs/porting_gaps.md の「テスト用の機能」。2026-12-14 作者の判断）
2026-12-20 に、テスト用の機能は **Unity エディタと Development Build だけ** で出るようにした（`GameController.Run.cs` の `TestTools`＝`Debug.isDebugBuild`）。Development Build をオフにしてビルドすれば、すべて隠れる。
- [x] Shift＋W でその局を勝ちにする（View/GameController.cs）
- [x] メニューの「テスト用：石を手札に足す」「テスト用：この局を勝ちにする」「テスト用：CPUの手を自分で打つ」（View/GameController.Run.cs。項目がないときはメニューを低くする）
- [x] CPU の手を自分で打つモード（メニューの項目がなければ入れない）
- [x] タイトルの「テスト用：開始する章」（出さないときは、いつも第1章から）
- [ ] Development Build をオフにした WebGL のビルドで通して遊び、どれも出ないこと・効かないことを確かめる（2章のビルドのときに一緒に）

## 2. ビルドの前に（Unity）
- [ ] Player Settings の Product Name を「ローグラ囲碁」にする（今は go-rogue。Editor/ProjectSetup.cs も合わせる）
- [ ] Build Settings の **Development Build をオフ**にする
- [ ] WebGL の設定が go-climb・go-reel と同じか確かめる（圧縮 gzip・Decompression Fallback オフ・Run In Background オン。2026-12-16 に同じだと確かめた）
- [ ] **プレイ記録の送り先を本物にする**：`go-rogue/Assets/Resources/log_endpoint.json` を本物の受け口の URL と合言葉に書き換える（値はチャットに出さない）。**ビルドが終わったら、テスト用に戻す**（Docs/porting_gaps.md の「送り先の設定」）
- [ ] WebGL でビルドし、ブラウザで通して遊ぶ（タイトル → 送るかどうかの確認 → 最初の専用石 → マップ → 対局 → 報酬・修行場 → ボス → 次の章 → ゲームオーバー／踏破。縦長と横長の両方）

## 3. unityroom にゲームを登録（限定公開でテスト）
- [x] ゲームを新規作成（2026-12-20。ゲーム固有ID rogura-igo、https://unityroom.com/games/rogura-igo 。紹介文と想定プレイ時間は Docs/unityroom_page.md）
- [ ] ビルドのファイル（loader.js / data / framework.js / wasm）をアップロード
- [ ] ゲーム画面の表示サイズを **1280×720** にし、フルスクリーン時の動作を **「画面全体に表示」** にする（go-climb と同じ）
- [ ] 限定公開で表示を確かめる：PC（ふつう・全画面）、スマホ縦・横、タブレット
- [ ] **unityroom から本物の受け口へプレイ記録が送れるか、作者が遊んで確かめる**（テストからは送らない）。β版の記録のシートに consent・battle・run の行が入ること。確かめで入った行の扱い（残す・消す）を決める
- [ ] アイコン（サムネイル）を登録（4章）
- [ ] 紹介文・操作方法を書く（5章）

## 4. サムネイルとアイコン
- [ ] サムネイルの絵を作る（go-climb と同じく、生成 AI を使わずにコードで描くか決める）
- [ ] 題名の文字を重ねたサムネイル 1920x1080（git には入れない）
- [ ] unityroom のアイコン（512x512）

## 5. 紹介文とクレジット（Docs/unityroom_page.md を go-climb と同じ形で作る）
- [ ] 紹介文・遊び方・操作方法
- [ ] プレイ記録（β版）を匿名で送ること、送らないも選べること、タイトルで変えられることを書く
- [ ] フォント：Noto Sans JP（SIL Open Font License。Assets/Fonts/NotoSansJP-OFL.txt）
- [ ] 効果音・BGM：初回はなし（入れたら Docs/sound_assets.csv から書く）

## 6. 記録用シートとリポジトリ（公開の日の前後）
- [ ] 記録用シートの片付け（仕様書のとおり、公開前の最後に）：テスト用の行を消し、使っていない GAS のデプロイを整理する
- [ ] go-rogue の README を書き換える：「非公開」の方針を外し、`Common/` は「閲覧用」（ライセンスなし）と書く（2026-12-10 決定）
- [ ] go-rogue-tests の README の数（テストの件数・C# テストの数え方）を、その日の状態にそろえる
- [ ] go-rogue と go-rogue-tests を、ゲームの公開と同時に公開に切り替える（テストだけ先に公開しても動かない）

## 7. 公開
- [ ] 一般公開にする
- [ ] Docs/unityroom_page.md にゲーム固有ID・URL を書き足す
- [ ] git に初回リリースの印（タグ v1.0）を付ける

## リリース後でよいもの
- 試遊での調整（石工の重ね置き、HP の厳しさ、数値、石の強弱、報酬の偏り）。β版の記録を見て決める（2026-12-20 決定）
- 難易度ごとの CPU の探索、本番の画面と演出（2026-12-16 決定：公開後に調整）
- 効果音・BGM（Docs/sound_assets.csv。鳴らすコードも入れる）
- 日本語フォントを、使う文字だけのフォントに替える
- C# テストの自動実行（GitHub Actions）
- お守り・詰碁マスなど（仕様書の「β版のあとに追加・検討すること」）
