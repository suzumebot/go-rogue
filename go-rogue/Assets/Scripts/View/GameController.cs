using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 1局を遊ぶ画面（移植ステップ4。まだ挑戦の流れはなく、「対局の設定」でキャラ・相手・難易度を選んで1局ずつ遊ぶ）。
    /// ルールはすべて Logic の Match。この画面は Match の状態を描き、押されたことを Match に伝えるだけ。
    /// 画面は縦長 1080×1920 の座標で区画ごとの入れ物に組み、横長（1920×1080）の時は入れ物ごと動かして並べ替える（go-climb と同じ。GameController.Layout.cs）。
    ///
    /// 縦長の区画（上から）: 見出し、CPU の帯（名前・①②③・コミ）、得点の行、盤、手札、ボタン、メッセージ。
    /// 操作: 手札を押して選ぶ（もう一度押すと回転）。マウスは盤の上で予告が出て、クリックで置く。タッチは同じ点をもう一度タップか「置く」。
    /// キー: 1〜7 手札、R 回転、F 反転、Q ゲージ（1つだけ／持ち替え／策）、P パス、Enter 置く、Esc 閉じる
    /// </summary>
    public sealed partial class GameController : MonoBehaviour
    {
        private const float RefWidth = 1080f;
        private const float RefHeight = 1920f;
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private const float HeaderTop = 0f, HeaderHeight = 90f;
        private const float BarTop = 96f, BarHeight = 150f;
        private const float ScoreTop = 252f, ScoreHeight = 70f;
        private const float BoardTop = 328f, BoardSide = 1040f;
        private const float HandTop = 1378f, HandHeight = 236f;
        private const float ButtonsTop = 1622f, ButtonsHeight = 116f;
        private const float MessageTop = 1746f, MessageHeight = 166f;

        private const float CpuDelay = 0.55f;

        private GameObject _canvas;
        private CanvasScaler _scaler;
        private RectTransform _screen;
        private RectTransform _headerBox, _barBox, _scoreBox, _boardBox, _handBox, _buttonsBox, _messageBox;
        private bool _landscape;

        private BoardView _board;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _cpuName;
        private readonly TextMeshProUGUI[] _slots = new TextMeshProUGUI[3];
        private TextMeshProUGUI _slot3Status;
        private TextMeshProUGUI _score;
        private TextMeshProUGUI _piles;
        private readonly CardTile[] _tiles = new CardTile[Match.HandMax];
        private Button _rotateButton, _flipButton, _gaugeButton, _passButton, _placeButton;
        private TextMeshProUGUI _descText, _statusText;
        private TextMeshProUGUI _callout;
        private Coroutine _calloutRoutine;

        private Match _m;
        private int _hover = -1;
        private int _touchPending = -1;
        private bool _cpuRunning;

        // 対局の設定
        private int _charaIndex;
        private int _cpuIndex;
        private int _diffIndex = 1;
        private uint _seed = 1;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Sound.KeyPrefix = "GoRogue.";
            Sound.Create(transform);
            if (FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Theme.Background;
            }

            Theme.SetupFonts();
            _seed = (uint)System.Environment.TickCount;
            Build();
            Arrange(IsLandscape());
            OpenSetup();
        }

        private static float BandCenter(float top, float height)
        {
            return RefHeight / 2f - top - height / 2f;
        }

        // ---------------------------------------------------------------- 組み立て

        private void Build()
        {
            _canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas.transform.SetParent(transform, false);
            var canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            _scaler = _canvas.GetComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var background = UiKit.CreateImage("Background", _canvas.transform, Theme.Background);
            UiKit.Stretch(background.rectTransform);
            _screen = UiKit.CreateRect("Screen", _canvas.transform);
            UiKit.Place(_screen, Center, Vector2.zero, new Vector2(RefWidth, RefHeight));

            _headerBox = Box("Header");
            _barBox = Box("Bar");
            _scoreBox = Box("Score");
            _boardBox = Box("BoardBox");
            _handBox = Box("Hand");
            _buttonsBox = Box("Buttons");
            _messageBox = Box("Message");

            BuildHeader();
            BuildBar();
            BuildScore();
            BuildHand();
            BuildButtons();
            BuildMessage();
            BuildOverlay();

            _callout = Theme.Text(_screen, "Callout", "", 96f, Theme.You);
            _callout.fontStyle = FontStyles.Bold;
            _callout.outlineWidth = 0.18f;
            _callout.outlineColor = new Color32(255, 255, 255, 230);
            UiKit.Place(_callout.rectTransform, Center, Vector2.zero, new Vector2(1000f, 300f));
            _callout.gameObject.SetActive(false);

            Theme.StyleButtons(_canvas.transform);
            Theme.Primary(_placeButton);
            Theme.ApplyFont(_canvas.transform);
        }

        private void BuildHeader()
        {
            float cy = BandCenter(HeaderTop, HeaderHeight);
            _title = Theme.Text(_headerBox, "Title", "囲碁ローグライト（Unity 試作）", 38f, Theme.Ink, TextAlignmentOptions.Left);
            UiKit.Place(_title.rectTransform, Center, new Vector2(-160f, cy), new Vector2(720f, HeaderHeight));
            var setup = UiKit.CreateButton("Setup", _headerBox, "対局の設定", 30f, OpenSetup, "se_button");
            UiKit.Place((RectTransform)setup.transform, Center, new Vector2(400f, cy), new Vector2(240f, 70f));
        }

        private void BuildBar()
        {
            float cy = BandCenter(BarTop, BarHeight);
            var panel = UiKit.CreateImage("BarPanel", _barBox, Theme.CpuSoft);
            UiKit.Place(panel.rectTransform, Center, new Vector2(0f, cy), new Vector2(RefWidth - 20f, BarHeight - 8f));
            _cpuName = Theme.Text(_barBox, "CpuName", "", 32f, Theme.Cpu, TextAlignmentOptions.Left);
            UiKit.Place(_cpuName.rectTransform, Center, new Vector2(-330f, cy + 30f), new Vector2(380f, 60f));
            _slot3Status = Theme.Text(_barBox, "Slot3Status", "", 26f, Theme.Sub, TextAlignmentOptions.Left);
            UiKit.Place(_slot3Status.rectTransform, Center, new Vector2(-330f, cy - 30f), new Vector2(380f, 50f));
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var b = UiKit.CreateButton("Slot" + i, _barBox, "", 26f, () => DescribeSlot(index));
                UiKit.Place((RectTransform)b.transform, Center, new Vector2(40f + i * 170f, cy), new Vector2(160f, BarHeight - 30f));
                _slots[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                _slots[i].enableAutoSizing = true;
                _slots[i].fontSizeMin = 16f;
                _slots[i].fontSizeMax = 26f;
            }
        }

        private void BuildScore()
        {
            float cy = BandCenter(ScoreTop, ScoreHeight);
            _score = Theme.Text(_scoreBox, "ScoreText", "", 30f, Theme.Ink, TextAlignmentOptions.Left);
            UiKit.Place(_score.rectTransform, Center, new Vector2(-180f, cy), new Vector2(680f, ScoreHeight));
            _piles = Theme.Text(_scoreBox, "Piles", "", 24f, Theme.Sub, TextAlignmentOptions.Right);
            UiKit.Place(_piles.rectTransform, Center, new Vector2(330f, cy), new Vector2(380f, ScoreHeight));
        }

        private void BuildHand()
        {
            float cy = BandCenter(HandTop, HandHeight);
            const float w = 146f, gap = 6f;
            float x0 = -(w + gap) * 3f;
            for (int i = 0; i < Match.HandMax; i++)
            {
                _tiles[i] = new CardTile(_handBox, "Card" + i, new Vector2(x0 + i * (w + gap), cy), new Vector2(w, HandHeight - 12f), i, OnTile);
            }
        }

        private void BuildButtons()
        {
            float cy = BandCenter(ButtonsTop, ButtonsHeight);
            const float w = 200f, gap = 12f;
            float x0 = -(w + gap) * 2f;
            var size = new Vector2(w, ButtonsHeight - 14f);
            _rotateButton = UiKit.CreateButton("Rotate", _buttonsBox, "回転 <size=60%>R</size>", 34f, () => { if (Ready) { _m.Rotate(); Refresh(); } }, "se_button");
            _flipButton = UiKit.CreateButton("Flip", _buttonsBox, "反転 <size=60%>F</size>", 34f, () => { if (Ready) { _m.Flip(); Refresh(); } }, "se_button");
            _gaugeButton = UiKit.CreateButton("Gauge", _buttonsBox, "", 30f, OnGauge, "se_button");
            _passButton = UiKit.CreateButton("Pass", _buttonsBox, "パス <size=60%>P</size>", 34f, OnPass, "se_button");
            _placeButton = UiKit.CreateButton("Place", _buttonsBox, "置く <size=60%>Enter</size>", 34f, OnPlaceButton);
            var buttons = new[] { _rotateButton, _flipButton, _gaugeButton, _passButton, _placeButton };
            for (int i = 0; i < buttons.Length; i++)
            {
                UiKit.Place((RectTransform)buttons[i].transform, Center, new Vector2(x0 + i * (w + gap), cy), size);
            }
        }

        private void BuildMessage()
        {
            float cy = BandCenter(MessageTop, MessageHeight);
            var panel = UiKit.CreateImage("MessagePanel", _messageBox, Theme.Card);
            Theme.Panel(panel);
            UiKit.Place(panel.rectTransform, Center, new Vector2(0f, cy), new Vector2(RefWidth - 20f, MessageHeight - 10f));
            _descText = Theme.Text(_messageBox, "Desc", "", 28f, Theme.Sub, TextAlignmentOptions.TopLeft);
            UiKit.Place(_descText.rectTransform, Center, new Vector2(0f, cy + 36f), new Vector2(RefWidth - 60f, 70f));
            _statusText = Theme.Text(_messageBox, "Status", "", 28f, Theme.Ink, TextAlignmentOptions.TopLeft);
            UiKit.Place(_statusText.rectTransform, Center, new Vector2(0f, cy - 36f), new Vector2(RefWidth - 60f, 76f));
            foreach (var t in new[] { _descText, _statusText })
            {
                t.enableAutoSizing = true;
                t.fontSizeMin = 16f;
                t.fontSizeMax = 28f;
            }
        }

        // ---------------------------------------------------------------- 対局

        private bool Ready
        {
            get { return _m != null && !_m.Over && _m.Next == NextStep.Player && !_cpuRunning && !OverlayOpen; }
        }

        private void StartBattle()
        {
            CloseOverlay();
            StopAllCoroutines();
            _cpuRunning = false;
            _callout.gameObject.SetActive(false);
            var chara = GameData.Characters[_charaIndex];
            var cpu = GameData.CpuList[_cpuIndex];
            int size = GameData.Chapters.First(ch => ch.Normals.Concat(ch.Elites).Concat(ch.Bosses).Contains(cpu.Key)).Size;
            var rng = new Rng(_seed++);
            // 試しの山: 普通の石8枚、キャラの固定の石、キャラの石と共有の石からランダムに6枚
            var deck = new List<Card>();
            int id = 1;
            for (int i = 0; i < 8; i++)
            {
                deck.Add(new Card { Id = id++, Key = "normal" });
            }

            deck.Add(new Card { Id = id++, Key = chara.FixedCard });
            var pool = GameData.CardList.Where(c => (c.Owner == chara.Key || c.Owner == "shared") && !c.Fixed && c.Acquire == null).ToList();
            for (int i = 0; i < 6; i++)
            {
                deck.Add(new Card { Id = id++, Key = pool[rng.Int(pool.Count)].Key });
            }

            _m = Match.Create(cpu.Key, chara.Key, size, deck, rng);
            _m.Diff = _diffIndex;
            if (_board != null)
            {
                Destroy(_board.gameObject);
            }

            _board = BoardView.Create(_boardBox, new Vector2(0f, BandCenter(BoardTop, BoardSide)), BoardSide, size);
            _board.Pressed += OnBoardPressed;
            _board.Hovered += OnBoardHovered;
            _hover = -1;
            _touchPending = -1;
            _m.Start();
            AfterStep();
        }

        private void OnTile(int i)
        {
            if (!Ready || i >= _m.Hand.Count)
            {
                return;
            }

            _m.SelectCard(i);
            _touchPending = -1;
            Refresh();
        }

        private void OnBoardHovered(int p)
        {
            if (_m == null || _touchPending >= 0)
            {
                return;
            }

            _hover = p;
            Refresh();
        }

        private void OnBoardPressed(int p, bool mouse)
        {
            if (!Ready)
            {
                return;
            }

            if (mouse || _touchPending == p)
            {
                _m.Cursor = p;
                _touchPending = -1;
                Place();
                return;
            }

            _touchPending = p;
            _hover = p;
            Refresh();
        }

        private void OnPlaceButton()
        {
            if (!Ready)
            {
                return;
            }

            if (SelectedAction == "kumotsu")
            {
                OpenKumotsu();
                return;
            }

            int p = _touchPending >= 0 ? _touchPending : _hover;
            if (p < 0)
            {
                _m.Msg = "置く点を押す";
                Refresh();
                return;
            }

            _m.Cursor = p;
            _touchPending = -1;
            Place();
        }

        private string SelectedAction
        {
            get { return _m != null && _m.Sel >= 0 && _m.Sel < _m.Hand.Count ? _m.Hand[_m.Sel].Def.Action : null; }
        }

        private void Place()
        {
            if (SelectedAction == "kumotsu" && _m.Rendan == null)
            {
                OpenKumotsu();
                return;
            }

            _m.PlayerPlace();
            AfterStep();
        }

        private void OnPass()
        {
            if (!Ready)
            {
                return;
            }

            _m.PlayerPass();
            AfterStep();
        }

        private void OnGauge()
        {
            if (!Ready)
            {
                return;
            }

            if (_m.Chara == "acro")
            {
                _m.UseSwap();
            }
            else if (_m.Chara == "tact")
            {
                OpenSaku();
                return;
            }
            else
            {
                _m.ToggleSingle();
            }

            Refresh();
        }

        /// <summary>Match が進んだあと: 演出を出し、CPU の番なら CPU を動かし、先送り石や終局なら画面を出す。</summary>
        private void AfterStep()
        {
            ShowFx();
            _hover = -1;
            Refresh();
            switch (_m.Next)
            {
                case NextStep.Cpu:
                    if (!_cpuRunning)
                    {
                        StartCoroutine(CpuLoop());
                    }

                    break;
                case NextStep.ChooseKeep:
                    OpenKeep();
                    break;
                case NextStep.Over:
                    OpenResult();
                    break;
            }
        }

        private IEnumerator CpuLoop()
        {
            _cpuRunning = true;
            Refresh();
            while (_m != null && _m.Next == NextStep.Cpu && !_m.Over)
            {
                yield return new WaitForSeconds(CpuDelay);
                _m.CpuTurn();
                ShowFx();
                Refresh();
            }

            _cpuRunning = false;
            if (_m == null)
            {
                yield break;
            }

            AfterStep();
        }

        // ---------------------------------------------------------------- 表示

        private void Refresh()
        {
            if (_m == null)
            {
                return;
            }

            var m = _m;
            MovePreview pv = null;
            int p = _touchPending >= 0 ? _touchPending : _hover;
            if (Ready && p >= 0 && (m.Sel >= 0 || m.Rendan != null))
            {
                m.Cursor = p;
                pv = m.Preview(p);
            }

            _board.Render(m, pv);

            // CPU の帯
            _cpuName.text = $"{m.Cpu.Name}<size=70%>（{m.Cpu.Kind}{(m.Phase2 ? "・第2形態" : "")}）</size>";
            for (int i = 0; i < 3; i++)
            {
                var s = m.SlotAt(i);
                string head = new[] { "①", "②", "③" }[i];
                _slots[i].text = head + "\n" + Match.SlotName(s);
                _slots[i].color = i < m.Slot ? new Color(Theme.Cpu.r, Theme.Cpu.g, Theme.Cpu.b, 0.35f) : i == m.Slot ? Theme.You : Theme.Cpu;
            }

            int? rem = m.Remaining3(m.Board);
            _slot3Status.text = m.Blocked3 ? "③を封じた！" : m.NoRoom3 ? "③は大技なし" : rem != null ? $"③の残り {rem}通り" : "";

            // 得点
            var sc = m.ScoreNow();
            string komi = m.Komi.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _score.text = $"あなた <b>{sc.P}</b>　CPU <b>{sc.C}</b>＋コミ{komi}　<size=80%>あと{m.ActionsLeft}手</size>";
            _piles.text = $"山{m.Draw.Count}・捨て{m.Discard.Count}・除外{m.Exile.Count}　手札{m.Hand.Count}/{Match.HandMax}";

            // 手札
            for (int i = 0; i < _tiles.Length; i++)
            {
                bool has = i < m.Hand.Count;
                _tiles[i].Show(has);
                if (has)
                {
                    var c = m.Hand[i];
                    _tiles[i].Set(c, m.ShapeOfCard(c), i == m.Sel, m.CanPlaceAnywhere(c), i == m.Sel && m.Single, i == m.Sel ? m.Oi : 0);
                }
            }

            // ボタン
            bool ready = Ready;
            string gauge = m.Chara == "acro" ? "持ち替え" : m.Chara == "tact" ? "策" : (m.Single ? "1つだけ中" : "1つだけ");
            _gaugeButton.GetComponentInChildren<TextMeshProUGUI>().text = $"{gauge} {m.Reserve}<size=60%>/{Match.ReserveMax} Q</size>";
            foreach (var b in new[] { _rotateButton, _flipButton, _gaugeButton, _passButton, _placeButton })
            {
                b.interactable = ready;
            }

            _placeButton.GetComponentInChildren<TextMeshProUGUI>().text = SelectedAction == "kumotsu" && m.Rendan == null ? "使う <size=60%>Enter</size>" : "置く <size=60%>Enter</size>";

            // メッセージ: 上段は選んだ石や予告、下段は起きたこと
            string desc = "";
            if (m.Rendan != null)
            {
                desc = m.Rendan == "yoyaku" ? "予約石：予約する空き点を押す" : m.Rendan == "fuji" ? "封じ石：③の範囲の中にもう1つ置く" : "連打石：もう1か所に置く";
            }
            else if (m.Sel >= 0 && m.Sel < m.Hand.Count)
            {
                var c = m.Hand[m.Sel];
                desc = $"<b>{c.Label}</b>：{(m.Single ? "1つだけ（普通の石1つとして置く）" : c.Def.Desc)}";
            }

            if (pv != null)
            {
                if (pv.Bad != null)
                {
                    desc = "<color=#B4472C>" + pv.Bad + "</color>";
                }
                else if (pv.Res != null)
                {
                    int? before = m.Remaining3(m.Board);
                    string info = (pv.Res.Captured.Count > 0 ? $"{pv.Res.Captured.Count}つ取れる。" : "") + (pv.Res.Lost.Count > 0 ? $"自分の石が{pv.Res.Lost.Count}つ取られる。" : "");
                    if (before != null && pv.Rem != null && before != pv.Rem)
                    {
                        info += pv.Rem == 0 ? "③を封じる！" : $"③の残り {before} → {pv.Rem}通り。";
                    }

                    if (info != "")
                    {
                        desc = info;
                    }
                }
            }

            _descText.text = desc;
            _statusText.text = _cpuRunning ? "CPU の番…" : m.Msg;
        }

        private void DescribeSlot(int i)
        {
            if (_m == null)
            {
                return;
            }

            var s = _m.SlotAt(i);
            string d = GameData.ShapeDesc.TryGetValue(s.Fx ?? s.S, out var t) ? t : Match.SlotName(s);
            _descText.text = $"<b>{new[] { "①", "②", "③" }[i]} {Match.SlotName(s)}</b>：{d}";
        }

        private void ShowFx()
        {
            foreach (var e in _m.Fx)
            {
                if (e.Type == "callout")
                {
                    ShowCallout(e.Text, e.Sub, e.Kind);
                }
            }

            _m.Fx.Clear();
        }

        private void ShowCallout(string text, string sub, string kind)
        {
            _callout.text = text + (string.IsNullOrEmpty(sub) ? "" : "\n<size=40%>" + sub + "</size>");
            _callout.color = kind == "you" ? Theme.You : kind == "cpu" ? Theme.Cpu : Theme.Sub;
            if (_calloutRoutine != null)
            {
                StopCoroutine(_calloutRoutine);
            }

            _calloutRoutine = StartCoroutine(CalloutRoutine());
        }

        private IEnumerator CalloutRoutine()
        {
            _callout.gameObject.SetActive(true);
            _callout.transform.SetAsLastSibling();
            float t = 0f;
            while (t < 1.3f)
            {
                t += Time.deltaTime;
                float a = t < 0.15f ? t / 0.15f : t > 1.0f ? (1.3f - t) / 0.3f : 1f;
                _callout.alpha = Mathf.Clamp01(a);
                float s = t < 0.2f ? Mathf.Lerp(0.7f, 1f, t / 0.2f) : 1f;
                _callout.transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            _callout.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- キー

        private void Update()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            if (IsLandscape() != _landscape)
            {
                Arrange(IsLandscape());
            }

            if (Input.GetKeyDown(KeyCode.Escape) && OverlayOpen && _overlayClosable)
            {
                CloseOverlay();
            }

            if (!Ready)
            {
                return;
            }

            for (int i = 0; i < Match.HandMax; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    OnTile(i);
                }
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _m.Rotate();
                Refresh();
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                _m.Flip();
                Refresh();
            }

            if (Input.GetKeyDown(KeyCode.Q))
            {
                OnGauge();
            }

            if (Input.GetKeyDown(KeyCode.P))
            {
                OnPass();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnPlaceButton();
            }
        }
    }
}
