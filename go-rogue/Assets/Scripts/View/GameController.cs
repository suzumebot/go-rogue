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
    /// 対局の画面と、挑戦の流れ（タイトル・マップ・報酬・修行場は GameController.Run.cs）。
    /// ルールはすべて Logic の Run と Match。この画面は状態を描き、押されたことを伝えるだけ。
    /// 画面は縦長 1080×1920 の座標で区画ごとの入れ物に組み、横長（1920×1080）の時は入れ物ごと動かして並べ替える（go-climb と同じ。GameController.Layout.cs）。
    ///
    /// 縦長の区画（上から）: 見出し、CPU の帯（名前・①②③・コミ）、得点の行、盤、手札、ボタン、メッセージ。
    /// 操作: 手札を押して選ぶ（もう一度押すと回転）。マウスは盤の上で予告が出て、クリックで置く。タッチは同じ点をもう一度タップか「置く」。
    /// キー: 1〜7 手札、R 回転、F 反転、Q ゲージ（重ね置き／持ち替え／策）、P パス、Enter 置く、Esc 閉じる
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
        private const float HandInfoHeight = 50f; // 手札の区画のうち、上の行（山・あと○手・貯めるもの・手札の枚数・捨・除）の高さ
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
        private RectTransform _cpuCrest;   // CPU の紋（Icons.Cpu。相手が変わったら描き直す）
        private string _cpuCrestKey;
        private float _cpuCrestY;
        private readonly TextMeshProUGUI[] _slots = new TextMeshProUGUI[3];
        private readonly RectTransform[] _slotShapes = new RectTransform[3];
        private readonly List<Image>[] _slotDots = { new List<Image>(), new List<Image>(), new List<Image>() };
        private readonly string[] _slotShown = new string[3];
        private readonly CanvasGroup[] _slotGroups = new CanvasGroup[3];
        private TextMeshProUGUI _slot3Status;
        private TextMeshProUGUI _score;
        // 手札の上の行（試作と同じ並び）: 左に「山」・あと○手・貯めるもの、右に手札の枚数・「捨」・「除」
        private Button _pileDraw, _pileDiscard, _pileExile;
        private TextMeshProUGUI _leftText, _resText, _handCount;
        private readonly CardTile[] _tiles = new CardTile[Match.HandMax];
        private Button _rotateButton, _flipButton, _gaugeButton, _passButton, _placeButton;
        private TextMeshProUGUI _descText, _statusText;
        private TextMeshProUGUI _callout;
        private Coroutine _calloutRoutine;

        private Match _m;
        private int _hover = -1;
        private int _touchPending = -1;
        private string _descNote;
        private string _hoverDesc;
        private readonly TextMeshProUGUI[] _slotNotes = new TextMeshProUGUI[3];
        private bool _cpuRunning;

        // 挑戦
        private Run _run;
        private BattleSummary _summary;
        private TextMeshProUGUI _hp;
        private Button _menuButton;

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
            Build();
            Arrange(IsLandscape());
            OpenTitle();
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
            BuildFlyLayer(); // 札が飛ぶ層（盤と手札の上、窓の下）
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
            _title = Theme.Text(_headerBox, "Title", "", 36f, Theme.Ink, TextAlignmentOptions.Left);
            UiKit.Place(_title.rectTransform, Center, new Vector2(-250f, cy), new Vector2(540f, HeaderHeight));
            _hp = Theme.Text(_headerBox, "Hp", "", 32f, Theme.You, TextAlignmentOptions.Right);
            UiKit.Place(_hp.rectTransform, Center, new Vector2(140f, cy), new Vector2(300f, HeaderHeight)); // 右端を「メニュー」から 30 あける
            _menuButton = UiKit.CreateButton("Menu", _headerBox, "メニュー", 30f, OpenMenu, "se_button");
            UiKit.Place((RectTransform)_menuButton.transform, Center, new Vector2(420f, cy), new Vector2(200f, 70f));
        }

        private void BuildBar()
        {
            float cy = BandCenter(BarTop, BarHeight);
            var panel = UiKit.CreateImage("BarPanel", _barBox, Theme.CpuSoft);
            Theme.Rounded(panel, Theme.PanelRadius);
            UiKit.Place(panel.rectTransform, Center, new Vector2(0f, cy), new Vector2(RefWidth - 20f, BarHeight - 8f));
            _cpuName = Theme.Text(_barBox, "CpuName", "", 32f, Theme.Cpu, TextAlignmentOptions.Left);
            UiKit.Place(_cpuName.rectTransform, Center, new Vector2(-296f, cy + 30f), new Vector2(312f, 60f)); // 左に CPU の紋の分をあける
            _cpuCrestY = cy + 30f;
            _slot3Status = Theme.Text(_barBox, "Slot3Status", "", 26f, Theme.Sub, TextAlignmentOptions.Left);
            UiKit.Place(_slot3Status.rectTransform, Center, new Vector2(-330f, cy - 30f), new Vector2(380f, 50f));
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var b = UiKit.CreateButton("Slot" + i, _barBox, "", 22f, () => DescribeSlot(index));
                var rt = (RectTransform)b.transform;
                UiKit.Place(rt, Center, new Vector2(40f + i * 170f, cy), new Vector2(160f, BarHeight - 16f));
                _slotGroups[i] = b.gameObject.AddComponent<CanvasGroup>();
                // 上に①②③と石の名前、下に形の図（CPU の石なので白）
                _slots[i] = b.GetComponentInChildren<TextMeshProUGUI>();
                _slots[i].alignment = TextAlignmentOptions.Top;
                _slots[i].rectTransform.offsetMin = new Vector2(6f, 0f);
                _slots[i].rectTransform.offsetMax = new Vector2(-6f, -6f);
                _slots[i].enableAutoSizing = true;
                _slots[i].fontSizeMin = 14f;
                _slots[i].fontSizeMax = 22f;
                _slotShapes[i] = UiKit.CreateRect("Shape", rt);
                UiKit.Place(_slotShapes[i], new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(90f, 56f));
                _slotNotes[i] = Theme.Text(rt, "Note", "", 17f, Theme.Sub);
                UiKit.Place(_slotNotes[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 17f), new Vector2(156f, 28f));
                _slotNotes[i].enableAutoSizing = true;
                _slotNotes[i].fontSizeMin = 11f;
                _slotNotes[i].fontSizeMax = 17f;
            }
        }

        private void BuildScore()
        {
            float cy = BandCenter(ScoreTop, ScoreHeight);
            _score = Theme.Text(_scoreBox, "ScoreText", "", 30f, Theme.Ink);
            UiKit.Place(_score.rectTransform, Center, new Vector2(0f, cy), new Vector2(RefWidth - 40f, ScoreHeight));
            _score.enableAutoSizing = true;
            _score.fontSizeMin = 14f;
            _score.fontSizeMax = 30f;
        }

        private void BuildHand()
        {
            // 手札の区画の上の端に、山・捨て札・除外のボタンと、あと○手・貯めるもの・手札の枚数の行を置き、その下に札を並べる
            float top = BandCenter(HandTop, HandHeight) + HandHeight / 2f;
            float infoY = top - HandInfoHeight / 2f;
            _pileDraw = PileButton("PileDraw", -470f, infoY, 1);
            _leftText = Theme.Text(_handBox, "Left", "", 28f, Theme.You, TextAlignmentOptions.Left);
            UiKit.Place(_leftText.rectTransform, Center, new Vector2(-300f, infoY), new Vector2(200f, HandInfoHeight));
            _resText = Theme.Text(_handBox, "Res", "", 26f, Theme.Ink, TextAlignmentOptions.Left);
            UiKit.Place(_resText.rectTransform, Center, new Vector2(-80f, infoY), new Vector2(240f, HandInfoHeight));
            _handCount = Theme.Text(_handBox, "HandCount", "", 22f, Theme.Sub, TextAlignmentOptions.Right);
            UiKit.Place(_handCount.rectTransform, Center, new Vector2(210f, infoY), new Vector2(160f, HandInfoHeight));
            _pileDiscard = PileButton("PileDiscard", 350f, infoY, 3);
            _pileExile = PileButton("PileExile", 474f, infoY, 4);
            foreach (var t in new[] { _leftText, _resText, _handCount })
            {
                t.enableAutoSizing = true;
                t.fontSizeMin = 14f;
                t.fontSizeMax = t.fontSize;
            }

            float cardH = HandHeight - HandInfoHeight - 10f;
            float cy = top - HandInfoHeight - 4f - cardH / 2f;
            const float w = 146f, gap = 6f;
            float x0 = -(w + gap) * 3f;
            for (int i = 0; i < Match.HandMax; i++)
            {
                _tiles[i] = new CardTile(_handBox, "Card" + i, new Vector2(x0 + i * (w + gap), cy), new Vector2(w, cardH), i, OnTile, OnTileEnter, OnTileExit);
            }
        }

        /// <summary>山・捨て札・除外のボタン。押すと、そのタブを開いた石の一覧を出す（試作と同じ）。</summary>
        private Button PileButton(string name, float x, float y, int tab)
        {
            var b = UiKit.CreateButton(name, _handBox, "", 24f, () => { if (InBattle && !OverlayOpen) { OpenDeckTabs(tab, null); } }, "se_button");
            UiKit.Place((RectTransform)b.transform, Center, new Vector2(x, y), new Vector2(116f, HandInfoHeight - 6f));
            AddPileIcon(b, tab == 4); // 札を重ねた小さな印（除外は灰色）
            return b;
        }

        private void BuildButtons()
        {
            float cy = BandCenter(ButtonsTop, ButtonsHeight);
            const float w = 200f, gap = 12f;
            float x0 = -(w + gap) * 2f;
            var size = new Vector2(w, ButtonsHeight - 14f);
            _rotateButton = UiKit.CreateButton("Rotate", _buttonsBox, "回転 <size=60%>R</size>", 34f, () => { if (_manualWaiting && !OverlayOpen) { ManualRotate(); } else if (Ready) { _m.Rotate(); Refresh(); } }, "se_button");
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

        /// <summary>挑戦の対局を始めたあと: 盤を作り直して、対局の画面にする。</summary>
        private void ShowBattle(Match m)
        {
            CloseOverlay();
            StopAllCoroutines();
            _cpuRunning = false;
            _callout.gameObject.SetActive(false);
            _m = m;
            _summary = null;
            _battleStartUtc = System.DateTime.UtcNow; // プレイ記録：対局の秒数
            _fxDelay = 0f;
            _kusabiShown = false;
            _manualWaiting = false;
            if (_board != null)
            {
                Destroy(_board.gameObject);
            }

            _board = BoardView.Create(_boardBox, new Vector2(0f, BandCenter(BoardTop, BoardSide)), BoardSide, m.N);
            _board.Pressed += OnBoardPressed;
            _board.Hovered += OnBoardHovered;
            _hover = -1;
            _touchPending = -1;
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
            _descNote = null;
            Refresh();
        }

        private void OnTileEnter(int i)
        {
            if (_m != null && i < _m.Hand.Count)
            {
                _hoverDesc = _m.CardDesc(_m.Hand[i], false);
                Refresh();
            }
        }

        private void OnTileExit()
        {
            _hoverDesc = null;
            Refresh();
        }

        private void OnBoardHovered(int p)
        {
            if (_m == null || _touchPending >= 0)
            {
                return;
            }

            _hover = p;
            // 手札を選んでいない時は、乗せた点の説明を出す（PC）
            _hoverDesc = _m.Sel < 0 && _m.Rendan == null && p >= 0 && _m.PointDesc(p) != "" ? _m.PointDesc(p) : null;
            Refresh();
        }

        /// <summary>石のある点を押した時、置く操作ではなく説明にするか（試作の overStone と同じ）</summary>
        private bool OverStone(int p)
        {
            if (_m.Sel < 0)
            {
                return true;
            }

            var pv = _m.Preview(p);
            if (pv != null && (pv.Kuzushi >= 0 || pv.DodaiAt >= 0))
            {
                return false;
            }

            return !(pv != null && pv.Pts.Length > 0 && System.Array.IndexOf(pv.Pts, p) < 0);
        }

        private void OnBoardPressed(int p, bool mouse)
        {
            if (_m == null || OverlayOpen)
            {
                return;
            }

            if (_manualWaiting)
            {
                ManualPress(p, mouse); // テスト用：CPU の石を置く
                return;
            }

            string pd = _m.PointDesc(p);
            if (!Ready)
            {
                if (pd != "")
                {
                    _descNote = pd;
                    Refresh();
                }

                return;
            }

            // 石のある点は置けないので、説明だけ出す（歩石で動かす石を選ぶ時や、オセロの間の点などは除く）
            if (pd != "" && _m.Board[p] != Colors.Empty && _m.Rendan == null && SelectedAction != "ayumi" && OverStone(p))
            {
                _descNote = pd;
                Refresh();
                return;
            }

            if (_m.Sel < 0 && _m.Rendan == null)
            {
                if (pd != "")
                {
                    _descNote = pd;
                }
                else
                {
                    _m.Msg = "先に手札を選ぶ";
                }

                Refresh();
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
            if (_m != null && _m.Over && !OverlayOpen)
            {
                GoNext(); // 終局の盤を見ている時は「次へ」
                return;
            }

            if (_manualWaiting && !OverlayOpen)
            {
                ManualPress(_touchPending >= 0 ? _touchPending : _hover, true); // テスト用：CPU の石を置く
                return;
            }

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

            _descNote = null;
            _m.PlayerPlace();
            AfterStep();
        }

        private void OnPass()
        {
            if (_manualWaiting && !OverlayOpen)
            {
                ManualPass(); // テスト用：CPU のパス
                return;
            }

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
                _m.ToggleKasane();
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
                    StartCoroutine(OpenResultLater()); // 楔石が消えるのを見せてから結果を出す
                    break;
            }
        }

        private IEnumerator CpuLoop()
        {
            _cpuRunning = true;
            Refresh();
            while (_m != null && _m.Next == NextStep.Cpu && !_m.Over)
            {
                // 増えた石を見せている間は、その分だけ余分に待つ（試作の fxDelay）
                float wait = CpuDelay + _fxDelay;
                _fxDelay = 0f;
                yield return new WaitForSeconds(wait);
                // テスト用：CPU の手を代わりに打つモードなら、手を選ぶまで待つ（罠で手番が飛ぶときは待たない）
                if (_cpuManual && _m != null && !_m.Over && _m.SkipCpu <= 0)
                {
                    yield return WaitManualCpu();
                    if (_m == null || _m.Over)
                    {
                        // 待っている間にあきらめた・勝ちにしたなど（終局の処理はそちらで済んでいる）
                        _cpuRunning = false;
                        Refresh();
                        yield break;
                    }
                }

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
            else if (_manualWaiting && !OverlayOpen && p >= 0)
            {
                pv = m.ManualPreview(p, _manualOi); // テスト用：CPU の石の置く前の予告
            }

            _board.Render(m, pv);

            // CPU の帯
            _cpuName.text = $"{m.Cpu.Name}<size=70%>（{m.Cpu.Kind}{(m.Phase2 ? "・第2形態" : "")}）</size>";
            if (_cpuCrestKey != m.CpuKey)
            {
                if (_cpuCrest != null)
                {
                    Destroy(_cpuCrest.gameObject);
                }

                _cpuCrestKey = m.CpuKey;
                _cpuCrest = Icons.Cpu(_barBox, m.CpuKey, new Vector2(0.5f, 0.5f), new Vector2(-484f, _cpuCrestY), 64f);
            }
            for (int i = 0; i < 3; i++)
            {
                var s = m.SlotAt(i);
                string head = new[] { "①", "②", "③" }[i];
                _slots[i].text = head + Match.SlotName(s);
                _slots[i].color = i == m.Slot ? Theme.You : Theme.Cpu;
                _slotGroups[i].alpha = i < m.Slot ? 0.4f : 1f; // 打った手は薄く
                string shape = s.S == "mimic" ? Shapes.Normal : s.S;
                if (_slotShown[i] != shape)
                {
                    _slotShown[i] = shape;
                    ShapeIcon.Clear(_slotDots[i]);
                    ShapeIcon.Draw(_slotShapes[i], shape, 0, UiKit.StoneWhite, _slotDots[i]);
                }
            }

            for (int i = 0; i < 3; i++)
            {
                string note = m.SlotNote(i);
                _slotNotes[i].text = note;
                _slotNotes[i].color = note == "封じた！" || note == "罠で休み" || note == "足止め" || note == "縛り" || note == "乗っ取り予約" ? Theme.You : Theme.Sub;
            }

            _slot3Status.text = $"コミ {m.Komi.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

            // 得点
            var sc = m.ScoreNow();
            string komi = m.Komi.ToString(System.Globalization.CultureInfo.InvariantCulture);
            // 今終わったときの勝ち負け（試作と同じ）
            bool winning = sc.P > sc.C + m.Komi;
            string judge = m.Over && m.Result != null ? (m.Result.Win ? "勝ち" : "負け") : winning ? "勝ち" : "負け";
            string judgeColor = ColorUtility.ToHtmlStringRGB(judge == "勝ち" ? Theme.You : Theme.Cpu);
            _score.text = $"{(m.Over ? "終局" : "今終わると")}　あなた <b>{sc.P}</b> ／ CPU <b>{sc.C}</b>＋コミ{komi}　<color=#{judgeColor}><b>{judge}</b></color>";
            _leftText.text = m.Over ? "" : _cpuRunning ? "<b>CPUが考え中…</b>" : $"<b>あと{m.ActionsLeft}手</b>";
            _pileDraw.GetComponentInChildren<TextMeshProUGUI>().text = $"山 <b>{m.Draw.Count}</b>";
            _pileDiscard.GetComponentInChildren<TextMeshProUGUI>().text = $"捨 <b>{m.Discard.Count}</b>";
            _pileExile.GetComponentInChildren<TextMeshProUGUI>().text = $"除 <b>{m.Exile.Count}</b>";
            _handCount.text = $"手札{m.Hand.Count}/{Match.HandMax}";

            // 手札
            for (int i = 0; i < _tiles.Length; i++)
            {
                bool has = i < m.Hand.Count;
                _tiles[i].Show(has);
                if (has)
                {
                    var c = m.Hand[i];
                    string block = m.CardBlock(c);
                    _tiles[i].Set(c, m.ShapeOfCard(c), i == m.Sel, block == "" || block == "重ね置き可", false, i == m.Sel ? m.Oi : 0, m.CardSub(c, i == m.Sel), block);
                    _tiles[i].Veil(_arriving.Contains(c.Id));
                }
            }

            AnimateHand(); // 手札が変わったら、札が山・盤・捨て札・除外へ動くのを見せる

            // ボタン（使えない時は押せなくする）
            bool ready = Ready;
            int point = _touchPending >= 0 ? _touchPending : _hover;
            bool kumotsu = SelectedAction == "kumotsu" && m.Rendan == null;
            string gauge = m.Chara == "acro" ? "持ち替え" : m.Chara == "tact" ? "策" : (m.Kasane ? "重ね置き中" : "重ね置き");
            // 貯めるものの目盛りは手札の上の行に出し（試作と同じ）、ボタンは名前とキーだけにする
            _resText.text = m.ResLine(); // 目盛りの文字はロジック側（MatchText）で作る
            _gaugeButton.GetComponentInChildren<TextMeshProUGUI>().text = $"{gauge} <size=60%>Q</size>";
            _rotateButton.interactable = (ready && m.Sel >= 0) || _manualWaiting;
            _flipButton.interactable = ready && m.Sel >= 0;
            _gaugeButton.interactable = ready && m.Rendan == null && (m.Reserve > 0 || m.Kasane);
            _passButton.interactable = (ready && m.Rendan == null) || _manualWaiting;
            _placeButton.GetComponentInChildren<TextMeshProUGUI>().text = m.Over ? "次へ <size=60%>Enter</size>" : kumotsu ? "使う <size=60%>Enter</size>" : "置く <size=60%>Enter</size>";
            _placeButton.interactable = (ready && (kumotsu || (point >= 0 && (m.Sel >= 0 || m.Rendan != null)))) || (m.Over && _summary != null) || (_manualWaiting && point >= 0);
            RefreshHeader();

            // メッセージ: 上段は選んだ札や押した点の説明、下段は置く候補の結果か、起きたこと
            string desc = _hoverDesc ?? _descNote;
            if (desc == null)
            {
                desc = m.Rendan == "yoyaku" ? "予約石：予約する空き点を押す" : m.Rendan == "fuji" ? "封じ石：③の範囲の中にもう1つ置く" : m.Rendan == "rendan" ? "連打石：もう1か所に置く" : m.DescLine();
            }

            string info = m.PreviewInfo(pv);
            if (pv != null && pv.Bad != null)
            {
                info = "<color=#B4472C>" + info + "</color>";
            }

            if (_manualWaiting)
            {
                desc = ManualGuide(); // テスト用：CPU の手を待っている
            }

            _descText.text = desc;
            _statusText.text = info != "" ? info : m.Msg;
        }

        private void DescribeSlot(int i)
        {
            if (_m == null)
            {
                return;
            }

            _descNote = _m.CpuSlotDesc(i);
            Refresh();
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
            // 2026-12-14 作者の指摘で、試作（1.3秒）より長く見せる
            const float dur = 2.2f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float a = t < 0.15f ? t / 0.15f : t > dur - 0.4f ? (dur - t) / 0.4f : 1f;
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
                DismissOverlay();
            }

            if (_m != null && _m.Over && !OverlayOpen && _summary != null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                GoNext();
                return;
            }

            // テスト用：CPU の手を待っている間は、R（回転）・P（パス）・Enter（置く）だけ
            if (_manualWaiting && !OverlayOpen)
            {
                if (Input.GetKeyDown(KeyCode.R))
                {
                    ManualRotate();
                }

                if (Input.GetKeyDown(KeyCode.P))
                {
                    ManualPass();
                }

                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    OnPlaceButton();
                }

                return;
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

            // テスト用: Shift＋W でこの局を勝ちにする（エディタと Development Build だけ）
            if (TestTools && Input.GetKeyDown(KeyCode.W) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && _run != null && _m == _run.Match)
            {
                _m.FinishBattle(false, true, false);
                AfterStep();
            }

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnPlaceButton();
            }
        }
    }
}
