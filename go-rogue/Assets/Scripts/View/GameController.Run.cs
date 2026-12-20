using System;
using System.Collections.Generic;
using System.Linq;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 挑戦の流れの画面（試作 ui.js の renderTitle・renderMap・renderReward・restSite・renderEnd など）。
    /// どれも窓（GameController.Overlay.cs）に出す。後ろには対局の画面（前の対局の盤）が見えている。
    /// </summary>
    public sealed partial class GameController
    {
        private int _titleChara;
        private int _titleDiff; // 難易度の初期選択は「入門」（2026-12-17 作者の判断。試作と同じ）
        private int _titleCh;

        /// <summary>
        /// テスト用の機能を使えるか（Shift＋W、メニューの「テスト用：…」、CPU の手を自分で打つモード、タイトルの開始する章）。
        /// Unity エディタと Development Build だけ。公開用のビルド（Development Build をオフ）では出ない（2026-12-20。Docs/release_checklist.md の1章）
        /// </summary>
        private static bool TestTools => Debug.isDebugBuild;

        private void RefreshHeader()
        {
            if (_run == null)
            {
                _title.text = "ローグラ囲碁";
                SetHp(0, 0);
                return;
            }

            string where = _run.AtBoss ? "ボス" : $"{_run.Floor + 1}階";
            _title.text = $"{_run.Chapter.Name}・{where}<size=70%>　{_run.Chara.Name}・{GameData.Diffs[_run.Diff].Name}</size>";
            SetHp(_run.Hp, _run.MaxHp); // 試作と同じく、HP の数だけの目盛り
        }

        // ---------------------------------------------------------------- タイトル

        private void OpenTitle()
        {
            _run = null;
            RefreshHeader();
            float y = BeginOverlay("ローグラ囲碁", 1000f, false); // ゲームの名前（2026-12-17 作者の判断）
            Icons.TitleStones(_panel, new Vector2(0.5f, 1f), new Vector2(0f, y - 14f), 300f); // 題字の下に、黒と白の石の並び
            y -= 40f;
            y = OverlayText(y, "特殊な石を集めて、5路盤から11路盤へ。CPUの③の大技を止めながら勝ち進む。", 26f, 60f);
            y = OverlayText(y, "難易度（囲碁としてのCPUの強さ）", 28f, 50f);
            for (int i = 0; i < GameData.Diffs.Count; i++)
            {
                int index = i;
                OverlayButton(-300f + i * 300f, y, 280f, 76f, GameData.Diffs[i].Name, () => { _titleDiff = index; OpenTitle(); }, false, i == _titleDiff);
            }

            y -= 86f;
            y = OverlayText(y, GameData.Diffs[_titleDiff].Desc, 22f, 44f);
            y = OverlayText(y, "キャラクター", 28f, 50f);
            for (int i = 0; i < GameData.Characters.Count; i++)
            {
                int index = i;
                var c = GameData.Characters[i];
                var cb = OverlayButton(-300f + i * 300f, y, 280f, 76f, c.Name, () => { _titleChara = index; OpenTitle(); }, false, i == _titleChara);
                Icons.Crest(cb.transform, c.Key, new Vector2(0f, 0.5f), new Vector2(42f, 0f), 52f); // キャラクターの紋
                ShiftLabel(cb, 64f);
            }

            y -= 86f;
            var chara = GameData.Characters[_titleChara];
            y = OverlayText(y, $"{chara.Theme}。初期固定：{Match.CardName(chara.FixedCard)}\n{chara.Desc}", 22f, 130f);
            if (TestTools)
            {
                y = OverlayText(y, "テスト用：開始する章", 24f, 44f);
                for (int i = 0; i < GameData.Chapters.Count; i++)
                {
                    int index = i;
                    var ch = GameData.Chapters[i];
                    OverlayButton(-330f + i * 220f, y, 200f, 64f, $"{ch.Name}<size=70%>（{ch.Size}路）</size>", () => { _titleCh = index; OpenTitle(); }, false, i == _titleCh);
                }

                y -= 90f;
            }
            else
            {
                _titleCh = 0; // 公開用のビルドは、いつも第1章から
            }

            OverlayButton(-130f, y, 420f, 100f, "はじめる", StartRun, true);
            OverlayButton(230f, y, 240f, 100f, "遊び方", () => OpenHowTo(OpenTitle));
            y -= 120f;
            OverlayButton(0f, y, 600f, 64f, $"<size=80%>プレイ記録の送信：<b>{ConsentLabel()}</b>　変える</size>", () => ChooseConsent("settings", OpenTitle));
            FitOverlay(y - 64f);
        }

        private void StartRun()
        {
            // 最初の挑戦の前に、プレイ記録を送るかどうかを聞く（試作と同じ）
            if (LogConsent() == null)
            {
                ChooseConsent("first", StartRun);
                return;
            }

            var rng = new Rng((uint)Environment.TickCount);
            _run = Run.Start(GameData.Characters[_titleChara], _titleDiff, _titleCh, rng);
            BeginRunLog(); // 前に途中で閉じた挑戦の記録を送り、この挑戦の記録を始める
            RefreshHeader();
            var starters = _run.Starters();
            float y = BeginOverlay($"{_run.Chara.Name}：最初の専用石を1つ選ぶ", 640f, false);
            y -= 10f;
            for (int i = 0; i < starters.Count; i++)
            {
                string k = starters[i];
                OverlayCard(-300f + i * 300f, y, 284f, 460f, k, () => AddCard(k, OpenMap));
            }
        }

        // ---------------------------------------------------------------- 石を手に入れる

        /// <summary>石を手に入れる。手に入れたときの効果（合体・錬成・捨て石など）の窓を出してから next へ。</summary>
        private void AddCard(string key, Action next)
        {
            switch (_run.AddCard(key))
            {
                case AddCardResult.Gattai:
                    Notice("合体！", "普通の石2枚が合体して、二子石になった。", next);
                    break;
                case AddCardResult.Sanmi:
                    Notice("三位一体！", "普通の石3枚が合わさって、三連石になった。", next);
                    break;
                case AddCardResult.Inkyo:
                    Notice("隠居石", "普通の石を1枚削除した。", next);
                    break;
                case AddCardResult.ChooseRensei:
                {
                    float y = BeginOverlay("錬成：二子石2枚を何に変える？", 360f, false);
                    y -= 20f;
                    OverlayButton(-200f, y, 340f, 96f, "団子石", () => { _run.ChooseRensei("dango"); next(); }, true);
                    OverlayButton(200f, y, 340f, 96f, "十字石", () => { _run.ChooseRensei("juji"); next(); }, true);
                    break;
                }

                case AddCardResult.ChooseDelete:
                {
                    var list = _run.DeleteCandidates();
                    float y = BeginOverlay("捨て石：削除する石を1つ選ぶ", Mathf.Min(1000f, 300f + 90f * ((list.Count + 2) / 3)), false);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var c = list[i];
                        OverlayStoneButton(-300f + (i % 3) * 300f, y - (i / 3) * 90f, 284f, 78f, c, () => { _run.RemoveCard(c.Id); next(); });
                    }

                    y -= ((list.Count + 2) / 3) * 90f + 10f;
                    OverlayButton(0f, y, 360f, 84f, "削除しない", () => next());
                    break;
                }

                default:
                    next();
                    break;
            }
        }

        private void Notice(string title, string body, Action next, string button = "OK")
        {
            float y = BeginOverlay(title, 400f, false);
            y = OverlayText(y, body, 28f, 120f);
            y -= 20f;
            OverlayButton(0f, y, 360f, 96f, button, () => next(), true);
        }

        // ---------------------------------------------------------------- マップ

        private void OpenMap()
        {
            RefreshHeader();
            var ch = _run.Chapter;
            var boss = GameData.Cpu(_run.CurBoss());
            int rows = ch.Floors.Count + 1;
            float y = BeginOverlay($"{ch.Name}<size=70%>　{ch.Size}路盤</size>", Mathf.Min(1000f, 420f + rows * 110f), false);
            y = OverlayText(y, $"HP {_run.Hp}/{_run.MaxHp}・デッキ {_run.Deck.Count}枚　下の階から順に、1つ選んで進む。", 24f, 50f);

            // 上がボス、下が1階
            var bossRow = y;
            bool bossNow = _run.AtBoss;
            Label(-380f, bossRow, "ボス");
            var bb = OverlayButton(60f, bossRow, 560f, 90f, boss.Name, () => EnterNode("boss"), bossNow);
            Theme.Paint(bb, Theme.Cpu, Theme.Cpu, Color.white); // ボスのマスは藍（試作の .node.boss）
            Icons.Cpu(bb.transform, _run.CurBoss(), new Vector2(0f, 0.5f), new Vector2(46f, 0f), 64f); // ボスのマスには、その章のボスの紋
            ShiftLabel(bb, 76f);
            bb.interactable = bossNow;
            if (!bossNow)
            {
                Later(bb); // まだ選べない先の階は薄くする（2026-12-20 作者の指摘）
            }

            y -= 110f;
            for (int f = ch.Floors.Count - 1; f >= 0; f--)
            {
                Label(-380f, y, $"{f + 1}階");
                var opts = ch.Floors[f];
                float w = opts.Count == 1 ? 560f : 270f; // 2つのときは、1つのときと左右の端をそろえる（間は20）
                for (int i = 0; i < opts.Count; i++)
                {
                    string t = opts[i];
                    bool now = f == _run.Floor;
                    bool done = f < _run.Floor && _run.NodeDone.TryGetValue(f, out var d) && d == t;
                    var b = OverlayButton(opts.Count == 1 ? 60f : -85f + i * 290f, y, w, 90f, (done ? "✓ " : "") + GameData.NodeNames[t], () => EnterNode(t), now);
                    if (t == "elite" && b.GetComponent<Outline>() is Outline eo)
                    {
                        eo.effectColor = Theme.Cpu; // 強敵のマスは藍の枠（試作の .node.elite）
                    }

                    NodeIcon(b, t);
                    b.interactable = now;
                    if (f > _run.Floor)
                    {
                        Later(b); // まだ選べない先の階は薄くする（2026-12-20 作者の指摘）
                    }
                }

                y -= 110f;
            }

            y = OverlayText(y - 10f, $"この章のボス：{boss.Name}　{boss.TraitDesc ?? ""}\n{boss.Hint}", 22f, 90f);
            OverlayButton(-200f, y - 10f, 340f, 70f, $"デッキを見る（{_run.Deck.Count}枚）", () => OpenDeckTabs(0, OpenMap));
            OverlayButton(200f, y - 10f, 340f, 70f, "最初からやり直す", () => ConfirmRestart(OpenMap)); // 閉じたらマップに戻る
            FitOverlay(y - 80f); // ボスの説明が長いと窓を伸ばす（2026-12-15 作者の指摘）
        }

        /// <summary>
        /// まだ選べない先の階のマスを、文字が読める程度に薄くする。今の階より上の階とボスに使う
        /// （同じ「押せない」でも、通り過ぎた階はそのままにして、先の階と見分けられるようにする）
        /// </summary>
        private static void Later(Button b)
        {
            var group = b.gameObject.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = b.gameObject.AddComponent<CanvasGroup>();
            }

            group.alpha = 0.4f;
        }

        /// <summary>マップのマスの印を、ボタンの左に描く（文字は印の右から）</summary>
        private static void NodeIcon(Button b, string node)
        {
            Icons.Node(b.transform, node, new Vector2(0f, 0.5f), new Vector2(46f, 0f), 60f);
            ShiftLabel(b, 76f);
        }

        /// <summary>ボタンの文字の左の端を left だけあける（左に印を置くとき）</summary>
        private static void ShiftLabel(Button b, float left)
        {
            var label = b.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (label != null)
            {
                label.rectTransform.offsetMin = new Vector2(left, label.rectTransform.offsetMin.y);
            }
        }

        private void Label(float x, float y, string text)
        {
            var t = Theme.Text(_panel, "Floor", text, 28f, Theme.Sub);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, y - 45f), new Vector2(120f, 90f));
        }

        private void EnterNode(string t)
        {
            var m = _run.EnterNode(t);
            if (m == null)
            {
                OpenRest();
                return;
            }

            ShowBattle(m);
        }

        // back：閉じたときの戻り先（マップから開いたときはマップ。対局のメニューからは null で、対局に戻る）
        private void ConfirmRestart(Action back = null)
        {
            float y = BeginOverlay("最初からやり直す？", 380f, true, back);
            y = OverlayText(y, "今の挑戦をやめて、タイトルに戻る。", 28f, 80f);
            y -= 20f;
            OverlayButton(0f, y, 380f, 96f, "タイトルに戻る", () => { EndRunLog("abandoned"); OpenTitle(); }, true);
        }

        // ---------------------------------------------------------------- 対局のメニューと結果

        private void OpenMenu()
        {
            if (_run == null)
            {
                return;
            }

            if (_m == null || _m.Over || _m != _run.Match)
            {
                OpenDeckTabs(0, null);
                return;
            }

            float y = BeginOverlay("メニュー", TestTools ? 1000f : 640f, true); // テスト用の項目がなければ低くする
            y -= 10f;
            OverlayButton(0f, y, 600f, 80f, "遊び方", () => OpenHowTo(OpenMenu));
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, $"デッキを見る（{_run.Deck.Count}枚）", () => OpenDeckTabs(0, null));
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, "山・捨て札・除外を見る", () => OpenDeckTabs(1, null));
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, "この対局をあきらめる（HP−1）", () => { CloseOverlay(); _m.FinishBattle(true, false, false); AfterStep(); });
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, "最初からやり直す", () => ConfirmRestart());
            if (!TestTools)
            {
                return; // 公開用のビルドでは、テスト用の項目を出さない
            }

            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, "テスト用：石を手札に足す", OpenDebugAdd);
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, "テスト用：この局を勝ちにする（Shift＋W）", () => { CloseOverlay(); _m.FinishBattle(false, true, false); AfterStep(); });
            y -= 92f;
            OverlayButton(0f, y, 600f, 80f, $"テスト用：CPUの手を自分で打つ（今：{(_cpuManual ? "する" : "しない")}）", ToggleCpuManual, false, _cpuManual);
        }

        /// <summary>テスト用：好きな石を、この対局の手札にだけ足す（デッキには入らない）</summary>
        private void OpenDebugAdd()
        {
            var keys = GameData.CardList.Where(c => c.Key != "normal").ToList();
            float y = BeginOverlay("テスト用：手札に足す石", 1000f, true);
            y = OverlayText(y, "デッキには入らない（この対局の手札にだけ足す）。", 22f, 40f);
            const int cols = 5;
            for (int i = 0; i < keys.Count; i++)
            {
                var def = keys[i];
                var b = OverlayButton(-360f + (i % cols) * 180f, y - (i / cols) * 54f, 172f, 48f, def.Name, () =>
                {
                    CloseOverlay();
                    if (_m.Hand.Count >= Match.HandMax)
                    {
                        _m.Msg = $"手札が上限（{Match.HandMax}枚）なので足せない";
                    }
                    else
                    {
                        _m.Hand.Add(new Card { Id = _run.NextId++, Key = def.Key });
                        _m.Msg = $"テスト用：{def.Name}を手札に足した";
                    }

                    Refresh();
                });
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 22f;
            }
        }

        private void OpenHowTo(Action back)
        {
            string[] lines =
            {
                "・あなたは黒（先手）。手札を選んで盤に置く。選んだ手札をもう一度押すと回転。",
                "・手札は5枚引いて<b>3手</b>で使う。残りは捨て札になり、また5枚引く。手札が尽きたら残りの手は強制パス。",
                "・普通の石を2回打つたびに、キャラクターごとの力が1つ貯まる（対局の開始時に1つ、上限3）。石工は<b>気合</b>（形を置くとき、自分の石と重なる点を飛ばして置く「重ね置き」）、軽業師は<b>持ち替え</b>（手札を1枚捨てて1枚引く）、策士は<b>策</b>（CPUの③の範囲を1マスずらす）。パスは手札を1枚捨てる。",
                "・石を置いたら、相手の呼吸点のない石を先に取り、次に自分の呼吸点のない石が取られる。同じ盤面に戻る手は打てない。",
                "・CPUは3手セットのパターンで打つ。<b>③の範囲</b>の中に置ける場所をなくすと、CPUの3手目はパスになる。止めた石が取られると、また置けるようになる。",
                "・両者が続けてパスしたら終局。盤上の石と、自分の石だけで囲んだ空き点を数え、CPUにはコミを足す。",
                "・HPは3。負けると（あきらめたときも）HPが1減り、0でゲームオーバー。ボスに勝つと盤が広がり、HPが全回復。",
                "・効果の残っている石には印（杭・鎧・根・盾・種・矢印など）が付く。手札を選んでいないときに押す（PCはカーソルを乗せる）と説明が出る。",
                "・キー: 1〜7 手札、R 回転、F 反転、Q ゲージ、P パス、Enter 置く",
            };
            float y = BeginOverlay("遊び方", 1000f, back == null);
            var t = Theme.Text(_panel, "Rules", string.Join("\n", lines), 24f, Theme.Ink, TextAlignmentOptions.TopLeft);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - 370f), new Vector2(880f, 740f));
            t.enableAutoSizing = true;
            t.fontSizeMin = 14f;
            t.fontSizeMax = 24f;
            t.lineSpacing = 10f;
            if (back != null)
            {
                OverlayButton(0f, y - 760f, 360f, 84f, "閉じる", () => back(), true);
            }
        }

        // ---------------------------------------------------------------- 石の一覧（試作の deckModal）

        /// <summary>対局中か（対局中は、デッキのほかに山・手札・捨て札・除外のタブを出す）。</summary>
        private bool InBattle => _run != null && _m != null && _m == _run.Match && !_m.Over;

        /// <summary>
        /// 石の一覧の窓。対局中はタブでデッキ・山・手札・捨て札・除外を切り替える（start は最初に開くタブ）。
        /// それ以外（マップ・報酬）はデッキだけ。back は「閉じる」と Esc で戻る先（null なら窓を閉じるだけ）。
        /// </summary>
        private void OpenDeckTabs(int start, Action back)
        {
            var tabs = new List<(string name, List<Card> list, string note)> { ("デッキ", _run.Deck, "持っている石すべて") };
            if (InBattle)
            {
                tabs.Add(("山", _m.Draw, "これから引く石（順番は見えない）"));
                tabs.Add(("手札", _m.Hand, "今の手札"));
                tabs.Add(("捨て札", _m.Discard, "山が尽きたら、混ぜて山に戻る"));
                tabs.Add(("除外", _m.Exile, "この対局の間だけ抜けている石"));
            }

            int cur = Mathf.Clamp(start, 0, tabs.Count - 1);
            const float height = 1000f;
            BeginOverlay("", height, true, back);

            // タブ（閉じるボタンと同じ行。試作と同じく、名前と枚数）
            for (int i = 0; i < tabs.Count; i++)
            {
                int index = i;
                var t = OverlayButton(-342f + i * 144f, -18f, 136f, 58f, $"{tabs[i].name} {tabs[i].list.Count}", () => OpenDeckTabs(index, back), false, i == cur);
                t.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24f;
            }

            float y = OverlayText(-88f, tabs[cur].note, 22f, 40f);
            DeckList(tabs[cur].list, y - 6f, height + y - 26f);
        }

        /// <summary>
        /// 石の一覧（試作の deckList）: 同じ石はまとめて枚数を出す。並びはレア度 → 名前 → ＋なしが先。
        /// 1行に、レア度の色・形の絵・名前・説明（＋の石は＋の効果も）・枚数。行が多いときは、つかんで（ホイールで）動かせる。
        /// </summary>
        private void DeckList(List<Card> list, float top, float viewHeight)
        {
            if (list.Count == 0)
            {
                OverlayText(top, "なし", 26f, 50f);
                return;
            }

            var groups = list.GroupBy(c => (c.Key, c.Plus))
                .OrderBy(g => g.First().Def.Rar)
                .ThenBy(g => g.First().Def.Name, StringComparer.Ordinal)
                .ThenBy(g => g.Key.Plus ? 1 : 0)
                .ToList();

            const float rowH = 96f, rowGap = 8f, width = 900f;
            var view = UiKit.CreateRect("List", _panel);
            UiKit.Place(view, new Vector2(0.5f, 1f), new Vector2(0f, top - viewHeight / 2f), new Vector2(width, viewHeight));
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>(); // 行のすき間でもつかめるように、透明な面を敷く
            hit.color = new Color(0f, 0f, 0f, 0f);
            var content = UiKit.CreateRect("Content", view);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, groups.Count * (rowH + rowGap));
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = view;
            scroll.content = content;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            string plusNote = $"＋：形のまま置くと{ResName()}が1つ貯まる";
            for (int i = 0; i < groups.Count; i++)
            {
                var card = groups[i].First();
                var def = card.Def;
                var row = UiKit.CreateImage("Row", content, Theme.Background);
                Theme.Rounded(row, Theme.ButtonRadius);
                var rt = row.rectTransform;
                UiKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0f, -i * (rowH + rowGap) - rowH / 2f), new Vector2(width - 8f, rowH));
                var bar = UiKit.CreateImage("Rarity", rt, Theme.Rarity[Mathf.Clamp(def.Rar, 0, 4)]);
                UiKit.Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(8f, rowH - Theme.ButtonRadius * 2f)); // 丸い角にかからない長さ
                StoneIcon(rt, def.Shape, new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(60f, 60f));
                var name = Theme.Text(rt, "Name", $"<b>{card.Label}</b>", 26f, Theme.Ink, TextAlignmentOptions.Left);
                UiKit.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(92f + 330f, -22f), new Vector2(660f, 36f));
                var desc = Theme.Text(rt, "Desc", def.Desc + (card.Plus ? "　" + plusNote : ""), 19f, Theme.Sub, TextAlignmentOptions.TopLeft);
                UiKit.Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(92f + 330f, -64f), new Vector2(660f, 50f));
                desc.enableAutoSizing = true;
                desc.fontSizeMin = 12f;
                desc.fontSizeMax = 19f;
                var count = Theme.Text(rt, "Count", $"<b>×{groups[i].Count()}</b>", 28f, Theme.Ink, TextAlignmentOptions.Right);
                UiKit.Place(count.rectTransform, new Vector2(1f, 0.5f), new Vector2(-60f, 0f), new Vector2(100f, 50f));
            }

            Theme.ApplyFont(view);
        }

        private void OpenResult()
        {
            if (_m == null || _m.Result == null || _run == null || _m != _run.Match)
            {
                return;
            }

            if (_summary == null)
            {
                _summary = _run.ApplyResult();
                LogBattle(_summary); // プレイ記録：1局の記録を送り、挑戦の記録を保存しておく
                RefreshHeader();
            }

            var r = _m.Result;
            string komi = _m.Komi.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _overlayShowBoard = true; // 勝敗の窓は、後ろに終局の盤を見せる
            float y = BeginOverlay(r.Win ? "勝ち" : "負け", 480f, false);
            y = OverlayText(y, $"あなた {r.ScoreP} ／ CPU {r.ScoreC}＋コミ {komi}", 30f, 56f);
            y = OverlayText(y, _summary.Line, 28f, 100f);
            y -= 20f;
            OverlayButton(-220f, y, 400f, 96f, "盤を見る", () => { CloseOverlay(); _m.Msg = "終局の盤面。「次へ」で進む"; Refresh(); });
            OverlayButton(220f, y, 400f, 96f, "次へ", GoNext, true);
        }

        private void GoNext()
        {
            if (_summary == null || _run == null)
            {
                return;
            }

            var s = _summary;
            _summary = null;
            switch (_run.AfterBattle(s.Win, s.IsBoss))
            {
                case AfterBattleStep.GameOver:
                    OpenEnd(false);
                    break;
                case AfterBattleStep.Clear:
                    OpenEnd(true);
                    break;
                case AfterBattleStep.RetryBoss:
                    Notice("もう一度", $"{_m.Cpu.Name}に再挑戦する。", () => ShowBattle(_run.StartBattle(_run.CurBoss(), "boss")), "挑む");
                    break;
                case AfterBattleStep.Reward:
                    OpenReward(OpenMap);
                    break;
                case AfterBattleStep.BossReward:
                    OpenReward(() =>
                    {
                        _run.AdvanceChapter();
                        RefreshHeader();
                        Notice("盤が広がった！", $"{_run.Chapter.Name}：{_run.Chapter.Size}路盤へ。HPが全回復した。", OpenMap, "進む");
                    });
                    break;
                default:
                    OpenMap();
                    break;
            }
        }

        // ---------------------------------------------------------------- 報酬

        private void OpenReward(Action next)
        {
            RefreshHeader();
            var cands = _run.RewardCands(_run.RewardType);
            float y = BeginOverlay("報酬：1つ選ぶ", 760f, false);
            y -= 10f;
            for (int i = 0; i < cands.Count; i++)
            {
                string k = cands[i];
                OverlayCard(-300f + i * 300f, y, 284f, 460f, k, () => { LogReward(cands, k); AddCard(k, next); });
            }

            y -= 480f;
            OverlayButton(-200f, y, 340f, 84f, "受け取らない", () => { LogReward(cands, null); next(); });
            OverlayButton(200f, y, 340f, 84f, $"デッキを見る（{_run.Deck.Count}枚）", () => OpenDeckTabs(0, () => OpenReward(next)));
        }

        // ---------------------------------------------------------------- 修行場

        private string ResName()
        {
            return _run.Chara.Key == "acro" ? "持ち替え" : _run.Chara.Key == "tact" ? "策" : "気合";
        }

        private void OpenRest()
        {
            RefreshHeader();
            float y = BeginOverlay("修行場：1つ選ぶ", 640f, false);
            y -= 10f;
            var forge = OverlayButton(-220f, y, 420f, 300f, $"<b>鍛える</b>\n<size=70%>特殊石を1枚選んで強化する。＋：形のまま置くと{ResName()}が1つ貯まる（1枚につき1回まで）</size>", OpenForge);
            forge.interactable = _run.CanForge;
            var combine = OverlayButton(220f, y, 420f, 300f, "<b>組む</b>\n<size=70%>デッキの石を2枚差し出して、3択から新しい石を1枚もらう（受け取らないは選べない）。2枚のレア度が高いほど、よい石が出る</size>", () => OpenCombine(new List<int>()));
            combine.interactable = _run.CanCombine;
            foreach (var b in new[] { forge, combine })
            {
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.rectTransform.offsetMin = new Vector2(20f, 16f);
                label.rectTransform.offsetMax = new Vector2(-20f, -16f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 16f;
                label.fontSizeMax = 32f;
            }

            y -= 330f;
            OverlayButton(0f, y, 420f, 84f, "何もせずに進む", () => { _run.Log?.AddRestSkip(); LeaveRest(); });
        }

        private void LeaveRest()
        {
            _run.LeaveRest();
            OpenMap();
        }

        private void OpenForge()
        {
            var list = _run.ForgeCandidates();
            float y = BeginOverlay("鍛える：強化する石を選ぶ", Mathf.Min(1000f, 320f + 90f * ((list.Count + 2) / 3)), false);
            y = OverlayText(y, $"＋：形のまま置くと{ResName()}が1つ貯まる", 24f, 50f);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                OverlayStoneButton(-300f + (i % 3) * 300f, y - (i / 3) * 90f, 284f, 78f, c, () =>
                {
                    _run.Log?.AddForge(c.Key);
                    _run.Forge(c.Id);
                    Notice("鍛えた！", $"{c.Label}になった。＋：形のまま置くと{ResName()}が1つ貯まる", LeaveRest, "進む");
                });
            }

            y -= ((list.Count + 2) / 3) * 90f + 10f;
            OverlayButton(0f, y, 420f, 84f, "やめる（修行場に戻る）", OpenRest);
        }

        private void OpenCombine(List<int> picked)
        {
            var list = _run.CombineCandidates();
            int rows = (list.Count + 2) / 3;
            float y = BeginOverlay("組む：差し出す石を2枚選ぶ", Mathf.Min(1000f, 420f + 84f * rows), false);
            y = OverlayText(y, "2枚のレア度の合計（普通の石0・普通1・上等2・逸品3・伝説4）が 0→普通、1〜2→上等、3〜5→逸品、6以上→伝説 の石が候補に出る。初期固定の石は差し出せない。", 22f, 80f);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                bool on = picked.Contains(c.Id);
                OverlayStoneButton(-300f + (i % 3) * 300f, y - (i / 3) * 84f, 284f, 74f, c, () =>
                {
                    var next = new List<int>(picked);
                    if (on)
                    {
                        next.Remove(c.Id);
                    }
                    else if (next.Count < 2)
                    {
                        next.Add(c.Id);
                    }

                    OpenCombine(next);
                }, on);
            }

            y -= rows * 84f + 10f;
            if (picked.Count == 2)
            {
                int sum = picked.Sum(id => list.First(d => d.Id == id).Def.Rar);
                y = OverlayText(y, $"候補：{GameData.RarNames[Run.CombineTier(sum)]}の石", 26f, 50f);
                OverlayButton(-220f, y, 400f, 84f, "やめる（修行場に戻る）", OpenRest);
                OverlayButton(220f, y, 400f, 84f, "この2枚で組む", () => OpenCombineOffer(picked), true);
            }
            else
            {
                y = OverlayText(y, $"あと{2 - picked.Count}枚選ぶ", 26f, 50f);
                OverlayButton(0f, y, 420f, 84f, "やめる（修行場に戻る）", OpenRest);
            }
        }

        private void OpenCombineOffer(List<int> picked)
        {
            string gave = string.Join("と", picked.Select(id => _run.Deck.First(d => d.Id == id).Label));
            var gaveKeys = picked.Select(id => _run.Deck.First(d => d.Id == id).Key).ToList(); // プレイ記録（差し出す前に読む）
            var offer = _run.CombineOffer(picked);
            float y = BeginOverlay("組む：新しい石を1つ選ぶ", 700f, false);
            y = OverlayText(y, $"{gave}を差し出した。受け取らないは選べない。", 24f, 50f);
            for (int i = 0; i < offer.Count; i++)
            {
                string k = offer[i];
                OverlayCard(-300f + i * 300f, y, 284f, 460f, k, () => { _run.Log?.AddCombine(gaveKeys, offer, k); AddCard(k, LeaveRest); });
            }
        }

        // ---------------------------------------------------------------- 終わり

        private void OpenEnd(bool clear)
        {
            string share = ShareText(clear, _run.Log?.Wins ?? 0); // 挑戦の記録を閉じる前に、勝った数を読む
            EndRunLog(clear ? "clear" : "gameover"); // プレイ記録：挑戦の記録を送る
            float y = BeginOverlay(clear ? "踏破！" : "ゲームオーバー", 440f, false);
            y = OverlayText(y, clear ? $"最終ボスを倒した！ 難易度：{GameData.Diffs[_run.Diff].Name}" : $"{_run.Chapter.Name}で力尽きた。", 30f, 70f);
            y = OverlayText(y, $"デッキ {_run.Deck.Count}枚", 26f, 50f);
            y -= 20f;
            // 結果を X でポストする（2026-12-18 作者の判断。押した時に予約し、離した時に開く：ShareButton）
            var post = OverlayButton(-210f, y, 380f, 96f, "結果をXでポスト", null);
            post.gameObject.AddComponent<ShareButton>().Text = share;
            OverlayButton(210f, y, 380f, 96f, "タイトルへ", OpenTitle, true);
        }

        /// <summary>X のポストの文（ハッシュタグ #ローグラ囲碁 は最初に入れる。#unityroom と URL は ShareButton が付ける）</summary>
        private string ShareText(bool clear, int wins)
        {
            const string tag = "#ローグラ囲碁 ";
            string diff = GameData.Diffs[_run.Diff].Name;
            string chara = _run.Chara.Name;
            if (clear)
            {
                return tag + "を" + diff + "で踏破！\n" + chara + "・" + wins + "勝・デッキ" + _run.Deck.Count + "枚";
            }

            string where = _run.Chapter.Name + "・" + (_run.AtBoss ? "ボス" : (_run.Floor + 1) + "階");
            return tag + "で" + where + "まで進んだ（" + diff + "・" + chara + "）\n" + wins + "勝・デッキ" + _run.Deck.Count + "枚";
        }
    }
}
