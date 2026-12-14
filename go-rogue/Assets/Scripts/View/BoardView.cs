using System;
using System.Collections.Generic;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 盤の表示（5路〜11路）: 盤、石と盤の印、直前の手、③の範囲の枠、置けない点の×、予約した点、置く前の予告（半透明の石と、取れる石・取られる石の×）。
    /// 石や印は最初にすべて作っておき、見せる・隠すだけにする。対局ごとに盤の大きさが変わるので、対局の始めに作り直す。
    /// 点の番号はロジックと同じ（行 * n + 列。行は上から）。
    /// </summary>
    internal sealed class BoardView : MonoBehaviour, IPointerDownHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private int _n;
        private float _spacing;
        private RectTransform _rect;

        /// <summary>まだ見せない石（増えた石は、ひと呼吸おいてから見せる。試作の FX.hide）</summary>
        public readonly HashSet<int> Hidden = new HashSet<int>();

        /// <summary>演出（石の上の文字・波紋・光の線）を置く層。石や印より上</summary>
        public RectTransform FxLayer { get; private set; }

        /// <summary>裏返っている途中で、まだ元の色で見せる石（オセロなど。裏返りの半分で今の色に変える）</summary>
        public readonly HashSet<int> FlipOld = new HashSet<int>();

        public float Spacing => _spacing;

        /// <summary>石の色の絵を、色 v（P は黒、それ以外は白）にする</summary>
        public void SetStoneColor(int p, int v)
        {
            _stones[p].sprite = v == Colors.P ? UiKit.StoneBlack : UiKit.StoneWhite;
        }

        public RectTransform StoneRect(int p)
        {
            return _stones[p].rectTransform;
        }
        private Image[] _stones;
        private TextMeshProUGUI[] _labels;
        private TextMeshProUGUI[] _marks;
        private Image[] _ghosts;
        private Image[] _areas;
        private TextMeshProUGUI[] _previewMarks;
        private Image[] _lastDots;
        private Image[] _rings;
        private Image[] _gone;
        private Image[] _convs;
        private Image _moveFrom;
        private readonly Image[] _sandan = new Image[4];
        private Image _arrowLine;
        private TextMeshProUGUI _arrowHead;
        private readonly Image[] _frame = new Image[4];
        private TextMeshProUGUI _frameTag;
        private Image _frameTagBack;
        private readonly List<Image> _lines = new List<Image>();
        private float _lineScale = -1f;

        /// <summary>盤を押した時: 点の番号と、マウスで押したか（false ならタッチ）。</summary>
        public event Action<int, bool> Pressed;

        /// <summary>マウスが盤の上で動いた時: 点の番号（盤の外に出たら -1）。</summary>
        public event Action<int> Hovered;

        public int N
        {
            get { return _n; }
        }

        public static BoardView Create(Transform parent, Vector2 position, float side, int n)
        {
            var wood = UiKit.CreateImage("Board", parent, Theme.Wood);
            wood.raycastTarget = true;
            UiKit.Place(wood.rectTransform, new Vector2(0.5f, 0.5f), position, new Vector2(side, side));
            UiKit.Glow(wood, Theme.WoodEdge, 3f);

            var view = wood.gameObject.AddComponent<BoardView>();
            view._rect = wood.rectTransform;
            view._n = n;
            view._spacing = side / (n + 0.4f);

            for (int i = 0; i < n; i++)
            {
                view._lines.Add(UiKit.CreateImage("LineH" + i, wood.transform, Theme.Grid));
                view._lines.Add(UiKit.CreateImage("LineV" + i, wood.transform, Theme.Grid));
            }

            view.LayoutLines(1f);
            // 星: 真ん中と、7路以上は四隅（3線目）
            var stars = new List<int>();
            if (n % 2 == 1)
            {
                stars.Add(n * n / 2);
            }

            if (n >= 7)
            {
                foreach (int a in new[] { 2, n - 3 })
                {
                    foreach (int b in new[] { 2, n - 3 })
                    {
                        stars.Add(a * n + b);
                    }
                }
            }

            foreach (int sp in stars)
            {
                var dot = UiKit.CreateImage("Star", wood.transform, Theme.Grid, UiKit.Circle);
                float d = view._spacing * 0.13f;
                UiKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(sp), new Vector2(d, d));
            }

            int area = n * n;
            float stoneSize = view._spacing * 0.94f;

            // ③の範囲の枠（4本の線）と、③の印
            for (int i = 0; i < 4; i++)
            {
                view._frame[i] = UiKit.CreateImage("Frame" + i, wood.transform, Theme.Cpu);
                view._frame[i].gameObject.SetActive(false);
            }

            view._frameTagBack = UiKit.CreateImage("FrameTag", wood.transform, Theme.Cpu, UiKit.Circle);
            view._frameTagBack.rectTransform.sizeDelta = new Vector2(view._spacing * 0.42f, view._spacing * 0.42f);
            view._frameTag = Theme.Text(view._frameTagBack.transform, "Label", "③", view._spacing * 0.32f, Color.white);
            UiKit.Stretch(view._frameTag.rectTransform);
            view._frameTagBack.gameObject.SetActive(false);

            var stoneLayer = UiKit.CreateRect("Stones", wood.transform);
            UiKit.Stretch(stoneLayer);
            view._stones = new Image[area];
            view._rings = new Image[area];
            view._lastDots = new Image[area];
            view._labels = new TextMeshProUGUI[area];
            view._marks = new TextMeshProUGUI[area];
            for (int i = 0; i < area; i++)
            {
                var stone = UiKit.CreateImage("Stone" + i, stoneLayer, Color.white, UiKit.StoneBlack);
                UiKit.Place(stone.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(stoneSize, stoneSize));
                stone.gameObject.SetActive(false);
                view._stones[i] = stone;
                var ring = UiKit.CreateImage("Ring", stone.transform, Color.white, UiKit.Ring);
                UiKit.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(stoneSize * 0.92f, stoneSize * 0.92f));
                ring.gameObject.SetActive(false);
                view._rings[i] = ring;
                var label = Theme.Text(stone.transform, "Label", "", stoneSize * 0.5f, Color.white);
                UiKit.Stretch(label.rectTransform);
                label.fontStyle = FontStyles.Bold;
                view._labels[i] = label;
                var lastDot = UiKit.CreateImage("LastDot", stone.transform, Theme.You, UiKit.Circle);
                UiKit.Place(lastDot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(stoneSize * 0.34f, stoneSize * 0.34f));
                lastDot.gameObject.SetActive(false);
                view._lastDots[i] = lastDot;
            }

            // 終局のあとの地の印（空き点に小さな四角。黒の地は黒、白の地は白）
            var areaLayer = UiKit.CreateRect("Areas", wood.transform);
            UiKit.Stretch(areaLayer);
            view._areas = new Image[area];
            for (int i = 0; i < area; i++)
            {
                var sq = UiKit.CreateImage("Area" + i, areaLayer, Color.black);
                UiKit.Place(sq.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(view._spacing * 0.32f, view._spacing * 0.32f));
                UiKit.Glow(sq, new Color(0.33f, 0.33f, 0.33f), 1.5f);
                sq.gameObject.SetActive(false);
                view._areas[i] = sq;
            }

            // 直前の手で取られて消えた石の跡
            view._gone = new Image[area];
            for (int i = 0; i < area; i++)
            {
                var g = UiKit.CreateImage("Gone" + i, areaLayer, new Color(0.45f, 0.3f, 0.2f, 0.55f), UiKit.Ring);
                UiKit.Place(g.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(stoneSize * 0.6f, stoneSize * 0.6f));
                g.gameObject.SetActive(false);
                view._gone[i] = g;
            }

            var markLayer = UiKit.CreateRect("Marks", wood.transform);
            UiKit.Stretch(markLayer);
            for (int i = 0; i < area; i++)
            {
                var mark = Theme.Text(markLayer, "Mark" + i, "", view._spacing * 0.6f, Theme.BanCpu);
                UiKit.Place(mark.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(view._spacing, view._spacing));
                mark.fontStyle = FontStyles.Bold;
                view._marks[i] = mark;
            }

            view._moveFrom = UiKit.CreateImage("MoveFrom", wood.transform, Theme.You, UiKit.Ring);
            view._moveFrom.rectTransform.sizeDelta = new Vector2(stoneSize * 1.2f, stoneSize * 1.2f);
            view._moveFrom.gameObject.SetActive(false);

            var ghostLayer = UiKit.CreateRect("Ghosts", wood.transform);
            UiKit.Stretch(ghostLayer);
            view._ghosts = new Image[area];
            view._previewMarks = new TextMeshProUGUI[area];
            for (int i = 0; i < area; i++)
            {
                var ghost = UiKit.CreateImage("Ghost" + i, ghostLayer, new Color(1f, 1f, 1f, Theme.GhostAlpha), UiKit.StoneBlack);
                UiKit.Place(ghost.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(stoneSize, stoneSize));
                ghost.gameObject.SetActive(false);
                view._ghosts[i] = ghost;
                var pm = Theme.Text(ghostLayer, "PreviewMark" + i, "×", view._spacing * 0.75f, Theme.CaptureMark);
                UiKit.Place(pm.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(view._spacing, view._spacing));
                pm.fontStyle = FontStyles.Bold;
                pm.gameObject.SetActive(false);
                view._previewMarks[i] = pm;
            }

            // 予告: 色が変わる石の輪、散弾石の 3×3 の枠、向きの矢印
            view._convs = new Image[area];
            for (int i = 0; i < area; i++)
            {
                var c = UiKit.CreateImage("Conv" + i, ghostLayer, Theme.You, UiKit.Ring);
                UiKit.Place(c.rectTransform, new Vector2(0.5f, 0.5f), view.PointPosition(i), new Vector2(stoneSize * 1.08f, stoneSize * 1.08f));
                c.gameObject.SetActive(false);
                view._convs[i] = c;
            }

            for (int i = 0; i < 4; i++)
            {
                view._sandan[i] = UiKit.CreateImage("Sandan" + i, ghostLayer, Theme.You);
                view._sandan[i].gameObject.SetActive(false);
            }

            view._arrowLine = UiKit.CreateImage("ArrowLine", ghostLayer, Theme.You);
            view._arrowLine.gameObject.SetActive(false);
            view._arrowHead = Theme.Text(ghostLayer, "ArrowHead", "▲", view._spacing * 0.42f, Theme.You);
            view._arrowHead.rectTransform.sizeDelta = new Vector2(view._spacing * 0.5f, view._spacing * 0.5f);
            view._arrowHead.gameObject.SetActive(false);

            view.FxLayer = UiKit.CreateRect("Fx", wood.transform);
            UiKit.Stretch(view.FxLayer);
            return view;
        }

        private void LateUpdate()
        {
            float scale = transform.lossyScale.x; // 画面の拡大率 × 入れ物の拡大率（横長の配置）
            if (scale > 0f && !Mathf.Approximately(scale, _lineScale))
            {
                LayoutLines(scale);
            }
        }

        // 線の太さはちょうどのピクセル数にする（go-climb と同じ）
        private void LayoutLines(float scale)
        {
            _lineScale = scale;
            float innerBase = Mathf.Max(2.5f, _spacing * 0.03f);
            float inner = Mathf.Max(1, Mathf.RoundToInt(innerBase * scale)) / scale;
            float outer = Mathf.Max(2, Mathf.RoundToInt(innerBase * 1.8f * scale)) / scale;
            float span = _spacing * (_n - 1);
            for (int i = 0; i < _n; i++)
            {
                float t = -span / 2f + i * _spacing;
                float width = i == 0 || i == _n - 1 ? outer : inner;
                UiKit.Place(_lines[i * 2].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, t), new Vector2(span + outer, width));
                UiKit.Place(_lines[i * 2 + 1].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(t, 0f), new Vector2(width, span + outer));
            }
        }

        public Vector2 PointPosition(int p)
        {
            int x = p % _n, y = p / _n;
            float span = _spacing * (_n - 1);
            return new Vector2(-span / 2f + x * _spacing, span / 2f - y * _spacing);
        }

        public Vector3 PointWorld(int p)
        {
            return _rect.TransformPoint(PointPosition(p));
        }

        public void OnPointerDown(PointerEventData e)
        {
            int p = PointAt(e.position, e.pressEventCamera);
            if (p >= 0 && Pressed != null)
            {
                Pressed(p, e.pointerId < 0);
            }
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (Hovered != null && e.pointerId < 0)
            {
                Hovered(PointAt(e.position, e.enterEventCamera));
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (Hovered != null && e.pointerId < 0)
            {
                Hovered(-1);
            }
        }

        private int PointAt(Vector2 screen, Camera cam)
        {
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, cam, out local))
            {
                return -1;
            }

            float span = _spacing * (_n - 1);
            float fx = (local.x + span / 2f) / _spacing, fy = (span / 2f - local.y) / _spacing;
            if (fx < -0.5f || fy < -0.5f || fx > _n - 0.5f || fy > _n - 0.5f)
            {
                return -1;
            }

            int x = Mathf.Clamp(Mathf.RoundToInt(fx), 0, _n - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(fy), 0, _n - 1);
            return y * _n + x;
        }

        /// <summary>盤を今の対局の状態に合わせる。pv は置く前の予告（なければ null）。</summary>
        public void Render(Match m, MovePreview pv)
        {
            var b = m.Board;
            var cpuBan = m.CpuBan();
            var pBan = m.PBan();
            var owner = m.Over ? Capture.AreaScore(b).Owner : null;
            for (int p = 0; p < b.Area; p++)
            {
                int v = b[p];
                var stone = _stones[p];
                stone.gameObject.SetActive(v != Colors.Empty && !Hidden.Contains(p));
                if (v != Colors.Empty)
                {
                    // 裏返っている途中の石は、半分までは元の色（今と反対の色）で見せる
                    bool black = (v == Colors.P) != FlipOld.Contains(p);
                    stone.sprite = black ? UiKit.StoneBlack : UiKit.StoneWhite;
                    var rec = m.Meta.Get(p);
                    string label = "";
                    if (rec != null)
                    {
                        label = v == Colors.P ? m.MetaLabel(rec) : (rec.Fake ? "偽" : rec.Label ?? "");
                    }

                    // 守りの輪: 盾は藍、杭は焦げ茶、鎧は灰（あなたの石だけ）
                    var ringColor = Color.clear;
                    if (v == Colors.P && rec != null)
                    {
                        ringColor = rec.Shield ? Theme.Cpu : rec.Perm ? Theme.Hex(0x5B3F14) : rec.Armor ? Theme.Hex(0x9A958C) : Color.clear;
                    }

                    _rings[p].gameObject.SetActive(ringColor.a > 0f);
                    _rings[p].color = ringColor;
                    _labels[p].text = label;
                    _labels[p].color = v == Colors.P ? Color.white : Theme.Ink;
                    _labels[p].fontSize = (label.Length >= 2 ? 0.36f : 0.5f) * _spacing * 0.94f;
                }

                // 空き点の印: 呪い・立入禁止・あなたが置けない・CPU が置けない・予約
                string mark = "";
                Color color = Theme.BanCpu;
                if (v == Colors.Empty)
                {
                    bool rsv = false;
                    foreach (var s in m.Pending)
                    {
                        rsv |= s.P == p && s.Rsv;
                    }

                    if (b.Cursed != null && b.Cursed.Contains(p))
                    {
                        mark = "×";
                        color = Theme.Curse;
                    }
                    else if (m.NoEntry.Contains(p))
                    {
                        mark = "×";
                        color = Theme.NoEntry;
                    }
                    else if (pBan.Contains(p))
                    {
                        mark = "×";
                        color = Theme.BanYou;
                    }
                    else if (cpuBan.Contains(p))
                    {
                        mark = "×";
                        color = Theme.BanCpu;
                    }
                    else if (rsv)
                    {
                        mark = "予";
                        color = Theme.Sub;
                    }
                }

                _marks[p].text = m.Over ? "" : mark;
                _marks[p].color = color;
                bool showArea = owner != null && v == Colors.Empty && owner[p] != 0;
                _areas[p].gameObject.SetActive(showArea);
                if (showArea)
                {
                    _areas[p].color = owner[p] == Colors.P ? new Color(0.07f, 0.07f, 0.09f) : Color.white;
                }
                _ghosts[p].gameObject.SetActive(false);
                _previewMarks[p].gameObject.SetActive(false);
                _convs[p].gameObject.SetActive(false);
                _lastDots[p].gameObject.SetActive(false);
                _gone[p].gameObject.SetActive(!m.Over && v == Colors.Empty && m.Marks != null && (m.Marks.Captured.Contains(p) || m.Marks.Lost.Contains(p)));
            }

            // 直前の手（置いた石すべてに小さな点）
            if (m.Last != null)
            {
                foreach (int lp in m.Last.Pts)
                {
                    if (b[lp] != Colors.Empty)
                    {
                        _lastDots[lp].gameObject.SetActive(true);
                        _lastDots[lp].color = b[lp] == Colors.P ? Theme.Hex(0xE8604A) : Theme.You;
                    }
                }
            }

            foreach (var f in _sandan)
            {
                f.gameObject.SetActive(false);
            }

            _arrowLine.gameObject.SetActive(false);
            _arrowHead.gameObject.SetActive(false);

            _moveFrom.gameObject.SetActive(m.MoveFrom >= 0);
            if (m.MoveFrom >= 0)
            {
                _moveFrom.rectTransform.anchoredPosition = PointPosition(m.MoveFrom);
            }

            RenderFrame(m);
            if (pv != null)
            {
                RenderPreview(m, pv);
            }
        }

        private void RenderFrame(Match m)
        {
            var r = m.Range3;
            bool show = r != null && !m.Over;
            foreach (var f in _frame)
            {
                f.gameObject.SetActive(show);
            }

            _frameTagBack.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            float half = _spacing / 2f;
            var tl = PointPosition(r.R0 * _n + r.C0) + new Vector2(-half, half);
            var br = PointPosition((r.R0 + r.H - 1) * _n + r.C0 + r.W - 1) + new Vector2(half, -half);
            float w = br.x - tl.x, h = tl.y - br.y;
            float t = m.Blocked3 ? Mathf.Max(4f, _spacing * 0.07f) : Mathf.Max(3f, _spacing * 0.045f);
            var c = m.Blocked3 ? Theme.You : Theme.Cpu;
            var center = new Vector2((tl.x + br.x) / 2f, (tl.y + br.y) / 2f);
            Place(_frame[0], new Vector2(center.x, tl.y), new Vector2(w + t, t), c);
            Place(_frame[1], new Vector2(center.x, br.y), new Vector2(w + t, t), c);
            Place(_frame[2], new Vector2(tl.x, center.y), new Vector2(t, h + t), c);
            Place(_frame[3], new Vector2(br.x, center.y), new Vector2(t, h + t), c);
            _frameTagBack.rectTransform.anchoredPosition = tl;
            _frameTagBack.color = c;
        }

        private static void Place(Image img, Vector2 pos, Vector2 size, Color c)
        {
            UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
            img.color = c;
        }

        private void RenderPreview(Match m, MovePreview pv)
        {
            bool bad = pv.Bad != null;
            if (pv.Sandan != null)
            {
                foreach (int q in pv.Sandan)
                {
                    Ghost(q, Colors.P, 0.25f);
                }

                int cr = pv.Center / _n, cc = pv.Center % _n;
                FrameRect(_sandan, cr - 1, cc - 1, 3, 3, Theme.You, Mathf.Max(3f, _spacing * 0.04f));
                return;
            }

            if (pv.Pick >= 0)
            {
                Conv(pv.Pick);
            }

            var pts = pv.Placed ?? pv.Pts;
            for (int i = 0; i < pts.Length; i++)
            {
                int q = pts[i];
                if (m.Board[q] != Colors.Empty && pv.DodaiAt < 0 && pv.MoveFrom < 0 && !bad)
                {
                    continue;
                }

                int color = pv.Cols != null && i < pv.Cols.Length ? pv.Cols[i] : Colors.P;
                Ghost(q, color, bad ? 0.25f : Theme.GhostAlpha);
            }

            foreach (int q in pv.Conv)
            {
                Conv(q);
            }

            if (pv.Skip != null)
            {
                foreach (int q in pv.Skip)
                {
                    Mark(q, Theme.Sub, 0.5f);
                }
            }

            if (pv.Occ != null)
            {
                foreach (int q in pv.Occ)
                {
                    Mark(q, Theme.LostMark, 1f);
                }
            }

            if (pv.MarkX >= 0)
            {
                Mark(pv.MarkX, bad ? Theme.Sub : Theme.You, 1f);
            }

            // 歩石: 動かす石から行き先への矢印
            if (pv.MoveFrom >= 0 && pv.Pts.Length > 0)
            {
                Arrow(PointPosition(pv.MoveFrom), PointPosition(pv.Pts[0]));
            }

            // 向きのある石（伸び石・跳ね石・寝返り石・入れ替え石・白黒二子石）: 跳ねた先があればそこまで、なければ1マス半先まで
            if (m.Sel >= 0 && m.Sel < m.Hand.Count && !m.Single && pv.Pts.Length > 0)
            {
                var def = m.Hand[m.Sel].Def;
                if (def.Effect == "nobi" || def.Dir)
                {
                    int p0 = pv.Pts[0], d = m.Oi % 4;
                    int[] dr = { -1, 0, 1, 0 }, dc = { 0, 1, 0, -1 };
                    float len = 1.6f;
                    if (pv.Extra.Count > 0)
                    {
                        int e = pv.Extra[0];
                        len = Mathf.Max(Mathf.Abs(e % _n - p0 % _n), Mathf.Abs(e / _n - p0 / _n)) - 0.45f;
                    }

                    var from = PointPosition(p0);
                    Arrow(from, from + new Vector2(dc[d], -dr[d]) * _spacing * len);
                }
            }

            if (pv.Res != null && !bad)
            {
                foreach (int q in pv.Res.Captured)
                {
                    Mark(q, Theme.CaptureMark, 1f);
                }

                foreach (int q in pv.Res.Lost)
                {
                    Mark(q, Theme.LostMark, 1f);
                }
            }
        }

        private void Conv(int q)
        {
            _convs[q].gameObject.SetActive(true);
        }

        private void Arrow(Vector2 from, Vector2 to)
        {
            var dir = to - from;
            float len = dir.magnitude;
            if (len < 1f)
            {
                return;
            }

            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float t = Mathf.Max(4f, _spacing * 0.07f);
            UiKit.Place(_arrowLine.rectTransform, new Vector2(0.5f, 0.5f), (from + to) / 2f, new Vector2(len, t));
            _arrowLine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            _arrowLine.gameObject.SetActive(true);
            _arrowHead.rectTransform.anchoredPosition = to;
            _arrowHead.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
            _arrowHead.gameObject.SetActive(true);
        }

        /// <summary>r0, c0 から h 行 w 列の枠を4本の線で描く（盤の外にはみ出してもよい）</summary>
        private void FrameRect(Image[] lines, int r0, int c0, int h, int w, Color c, float t)
        {
            float half = _spacing / 2f, span = _spacing * (_n - 1);
            float left = -span / 2f + c0 * _spacing - half, right = -span / 2f + (c0 + w - 1) * _spacing + half;
            float top = span / 2f - r0 * _spacing + half, bottom = span / 2f - (r0 + h - 1) * _spacing - half;
            float cx = (left + right) / 2f, cy = (top + bottom) / 2f, ww = right - left, hh = top - bottom;
            Place(lines[0], new Vector2(cx, top), new Vector2(ww + t, t), c);
            Place(lines[1], new Vector2(cx, bottom), new Vector2(ww + t, t), c);
            Place(lines[2], new Vector2(left, cy), new Vector2(t, hh + t), c);
            Place(lines[3], new Vector2(right, cy), new Vector2(t, hh + t), c);
            foreach (var l in lines)
            {
                l.gameObject.SetActive(true);
            }
        }

        private void Ghost(int q, int color, float alpha)
        {
            var g = _ghosts[q];
            g.sprite = color == Colors.P ? UiKit.StoneBlack : UiKit.StoneWhite;
            g.color = new Color(1f, 1f, 1f, alpha);
            g.gameObject.SetActive(true);
        }

        private void Mark(int q, Color c, float scale)
        {
            _previewMarks[q].color = c;
            _previewMarks[q].fontSize = _spacing * 0.75f * scale;
            _previewMarks[q].gameObject.SetActive(true);
        }
    }
}
