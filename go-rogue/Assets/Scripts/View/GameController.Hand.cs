using System;
using System.Collections;
using System.Collections.Generic;
using GoCommon.Fx;
using UnityEngine;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 手札の札の動き（試作の animateHand と同じ見せ方）。見た目だけで、操作は止めない。
    /// - 使った札は盤の置いた点へ飛んで消える。除外された札は灰色になって上へ消える。それ以外で手札から消えた札は捨て札へ飛ぶ
    /// - 新しく来た札は、山から裏向きで飛び出して表に返る（着くまで手札の札は隠しておく）
    /// - 山がなくなって混ぜ直すときは、捨て札の束が山へ移る。手札が上限のときに引いた札は、山から捨て札へそれる
    /// 試作の画面の大きさ（px）は、Unity 版の基準の大きさに合わせて約2倍にしている。
    /// </summary>
    public sealed partial class GameController
    {
        private const float PxScale = 2f; // 試作の px → Unity 版の基準の大きさ

        private RectTransform _flyLayer;
        private Match _handMatch;                                   // 前に描いた手札の対局（変わったら、最初の手札を山から配る）
        private readonly List<Card> _handShown = new List<Card>();  // 前に描いた手札
        private readonly HashSet<int> _arriving = new HashSet<int>(); // 飛んでいる途中の札（着くまで隠す）
        private bool _handReshuffle;
        private readonly List<Card> _handOverflow = new List<Card>();
        private readonly Coroutine[] _tileSlides = new Coroutine[Match.HandMax];
        private const float SlideTime = 0.18f; // 手札が左に詰まる動きの時間

        private void BuildFlyLayer()
        {
            _flyLayer = UiKit.CreateRect("FlyLayer", _screen);
            UiKit.Stretch(_flyLayer);
        }

        /// <summary>手札が前に描いたときから変わっていたら、札の動きを始める（Refresh から呼ぶ）。</summary>
        private void AnimateHand()
        {
            var m = _m;
            if (m == null || _flyLayer == null)
            {
                return;
            }

            bool first = _handMatch != m;
            bool same = !first && _handShown.Count == m.Hand.Count;
            for (int i = 0; same && i < m.Hand.Count; i++)
            {
                same = _handShown[i].Id == m.Hand[i].Id;
            }

            if (same && !_handReshuffle && _handOverflow.Count == 0)
            {
                return;
            }

            var prev = first ? new List<Card>() : new List<Card>(_handShown);
            var before = new HashSet<int>();
            foreach (var c in prev)
            {
                before.Add(c.Id);
            }

            var now = new HashSet<int>();
            foreach (var c in m.Hand)
            {
                now.Add(c.Id);
            }

            if (first)
            {
                _arriving.Clear();
            }

            _handShown.Clear();
            _handShown.AddRange(m.Hand);
            _handMatch = m;

            var drawRt = (RectTransform)_pileDraw.transform;
            var discRt = (RectTransform)_pileDiscard.transform;
            float delay = 0f;
            if (_handReshuffle)
            {
                // 捨て札の束が山へ移る
                StartCoroutine(FlyStack(WorldCenter(discRt), WorldCenter(drawRt)));
                delay = 0.3f;
            }

            _handReshuffle = false;

            // 手札から消えた札：置いた・除外した・捨てた。消える動きが終わるまで、残りの札は元の位置に置いておく（hold）
            float hold = 0f;
            for (int i = 0; i < prev.Count; i++)
            {
                var c = prev[i];
                if (now.Contains(c.Id) || i >= _tiles.Length)
                {
                    continue;
                }

                var from = _tiles[i].Rect;
                if (m.AnimUseId == c.Id && m.AnimUsePts != null && m.AnimUsePts.Length > 0 && _board != null)
                {
                    StartCoroutine(FlyToBoard(c, from, m.AnimUsePts[0]));
                    hold = Mathf.Max(hold, 0.28f);
                }
                else if (m.Exile.Exists(x => x.Id == c.Id))
                {
                    StartCoroutine(FlyGone(c, from));
                    hold = Mathf.Max(hold, 0.42f);
                }
                else
                {
                    StartCoroutine(FlyToDiscard(c, from, WorldCenter(discRt), delay));
                    hold = Mathf.Max(hold, delay + 0.36f);
                    delay += 0.05f;
                }
            }

            m.AnimUseId = -1;
            m.AnimUsePts = null;

            // 残った札：消える動きが終わってから、新しい位置へ詰める（2026-12-15 作者の指摘。試作はすぐ詰まる）
            var oldIndex = new Dictionary<int, int>();
            for (int i = 0; i < prev.Count; i++)
            {
                oldIndex[prev[i].Id] = i;
            }

            for (int i = 0; i < _tiles.Length; i++)
            {
                if (_tileSlides[i] != null)
                {
                    StopCoroutine(_tileSlides[i]);
                    _tileSlides[i] = null;
                }

                _tiles[i].SetOffset(Vector2.zero);
                if (i < m.Hand.Count && oldIndex.TryGetValue(m.Hand[i].Id, out int j) && j != i && j < _tiles.Length)
                {
                    var offset = _tiles[j].BasePosition - _tiles[i].BasePosition;
                    _tiles[i].SetOffset(offset);
                    _tileSlides[i] = StartCoroutine(SlideTile(i, offset, hold));
                }
            }

            // 手札の上限で捨て札へそれる札
            foreach (var c in _handOverflow)
            {
                StartCoroutine(FlyOverflow(c, WorldCenter(drawRt), WorldCenter(discRt)));
            }

            _handOverflow.Clear();

            // 新しく来た札：山から裏向きで飛び出して表に返る
            int k = 0;
            for (int i = 0; i < m.Hand.Count && i < _tiles.Length; i++)
            {
                var c = m.Hand[i];
                if (before.Contains(c.Id))
                {
                    continue;
                }

                _arriving.Add(c.Id);
                _tiles[i].Veil(true);
                StartCoroutine(FlyArrive(m, c, drawRt, _tiles[i].Rect, delay + k * 0.08f));
                k++;
            }
        }

        /// <summary>手札の札を、元の位置（offset）で wait 秒待ってから、本来の位置へ滑らせる。</summary>
        private IEnumerator SlideTile(int i, Vector2 offset, float wait)
        {
            if (wait > 0f)
            {
                yield return new WaitForSeconds(wait);
            }

            float t = 0f;
            while (t < SlideTime)
            {
                t += Time.deltaTime;
                _tiles[i].SetOffset(offset * (1f - Ease(Mathf.Clamp01(t / SlideTime))));
                yield return null;
            }

            _tiles[i].SetOffset(Vector2.zero);
            _tileSlides[i] = null;
        }

        // ---------------------------------------------------------------- 位置と大きさ

        /// <summary>RectTransform の真ん中の、画面の上の位置（ワールド座標）</summary>
        private static Vector3 WorldCenter(RectTransform rt)
        {
            return rt.TransformPoint(rt.rect.center);
        }

        /// <summary>rt の大きさを、札が飛ぶ層の大きさの単位に直す（横長の配置で入れ物が縮んでいても合う）</summary>
        private Vector2 SizeIn(RectTransform rt)
        {
            return rt.rect.size * (rt.lossyScale.x / Mathf.Max(0.0001f, _flyLayer.lossyScale.x));
        }

        /// <summary>試作の px の長さを、札が飛ぶ層のワールドの長さに直す</summary>
        private float Px(float px)
        {
            return px * PxScale * _flyLayer.lossyScale.x;
        }

        private static float Ease(float k)
        {
            // 試作の cubic-bezier(.2,.7,.3,1) に近い、速く出てゆっくり止まる動き
            float u = 1f - k;
            return 1f - u * u * u;
        }

        // ---------------------------------------------------------------- 飛ぶ札

        /// <summary>手札の札と同じ見た目（左端のレア度の色・形の図・名前）の、飛ぶための札を作る。back なら裏の模様をかぶせる。</summary>
        private RectTransform MakeFlyCard(Card c, Vector2 size, bool withShape, out CanvasGroup group, out Image back, out Image rarity)
        {
            var face = UiKit.CreateImage("FlyCard", _flyLayer, Theme.Card);
            var rt = face.rectTransform;
            UiKit.Place(rt, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var outline = face.gameObject.AddComponent<Outline>();
            outline.effectColor = Theme.Line;
            outline.effectDistance = new Vector2(2f, -2f);
            float s = size.x / 146f; // 手札の札の幅を 1 とした大きさ

            rarity = UiKit.CreateImage("Rarity", rt, Theme.Rarity[Mathf.Clamp(c.Def.Rar, 0, 4)]);
            UiKit.Place(rarity.rectTransform, new Vector2(0f, 0.5f), new Vector2(5f * s, 0f), new Vector2(10f * s, size.y - 4f * s));

            if (withShape && c.Def.Action == null && _m != null)
            {
                var area = UiKit.CreateRect("Shape", rt);
                UiKit.Place(area, new Vector2(0.5f, 1f), new Vector2(0f, -size.y * 0.3f), new Vector2(size.x * 0.7f, size.y * 0.42f));
                var dots = new List<Image>();
                if (c.Def.Effect == "mixed")
                {
                    ShapeIcon.DrawMixed(area, c.Key, 1, dots);
                }
                else
                {
                    ShapeIcon.Draw(area, _m.ShapeOfCard(c), 0, UiKit.StoneBlack, dots);
                }
            }

            var name = Theme.Text(rt, "Name", c.Label, 26f * s, Theme.Ink);
            name.raycastTarget = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 10f;
            name.fontSizeMax = 26f * s;
            if (withShape)
            {
                UiKit.Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, size.y * 0.27f), new Vector2(size.x - 16f * s, size.y * 0.3f));
            }
            else
            {
                UiKit.Stretch(name.rectTransform);
            }

            back = null;
            if (withShape)
            {
                // 裏の模様: 朱の地に、少し明るい内側の枠（試作の斜めの縞の代わり）
                back = UiKit.CreateImage("Back", rt, Theme.You);
                UiKit.Stretch(back.rectTransform);
                var inner = UiKit.CreateImage("Inner", back.rectTransform, Color.Lerp(Theme.You, Color.white, 0.3f));
                UiKit.Stretch(inner.rectTransform);
                inner.rectTransform.offsetMin = new Vector2(10f * s, 10f * s);
                inner.rectTransform.offsetMax = new Vector2(-10f * s, -10f * s);
                back.gameObject.SetActive(false);
            }

            group = face.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return rt;
        }

        /// <summary>delay 秒待ってから dur 秒かけて step(0→1) を呼ぶ。待つ間も最初の形で見せる（試作の fill: both）。終わったら消す。</summary>
        private IEnumerator Tween(RectTransform el, float dur, float delay, Action<float> step, Action done = null)
        {
            step(0f);
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            float t = 0f;
            while (t < dur && el != null)
            {
                t += Time.deltaTime;
                step(Mathf.Clamp01(t / dur));
                yield return null;
            }

            if (el != null)
            {
                Destroy(el.gameObject);
            }

            done?.Invoke();
        }

        /// <summary>使った札：手札の位置から少し浮いて、盤の置いた点へ縮みながら飛んで消える（0.28秒）。</summary>
        private IEnumerator FlyToBoard(Card c, RectTransform from, int p)
        {
            var size = SizeIn(from);
            var el = MakeFlyCard(c, size, true, out var group, out _, out _);
            Vector3 a = WorldCenter(from) + new Vector3(0f, Px(10f), 0f);
            Vector3 b = _board.FxLayer.TransformPoint(_board.PointPosition(p));
            float point = _board.Spacing * _board.FxLayer.lossyScale.x / Mathf.Max(0.0001f, _flyLayer.lossyScale.x);
            float end = point / size.x * 0.6f;
            yield return Tween(el, 0.28f, 0f, k =>
            {
                float e = Ease(k);
                el.position = Vector3.Lerp(a, b, e);
                float sc = Mathf.Lerp(1f, end, e);
                el.localScale = new Vector3(sc, sc, 1f);
                group.alpha = 1f - e;
            });
        }

        /// <summary>除外された札：その場で灰色になり、上へ浮いて消える（0.42秒）。</summary>
        private IEnumerator FlyGone(Card c, RectTransform from)
        {
            var el = MakeFlyCard(c, SizeIn(from), true, out var group, out _, out var rarity);
            Vector3 a = WorldCenter(from);
            Color r0 = rarity.color, gray = Theme.Hex(0x9A958C);
            yield return Tween(el, 0.42f, 0f, k =>
            {
                float y, alpha, sc = 1f, g;
                if (k < 0.4f)
                {
                    float u = Ease(k / 0.4f);
                    y = Mathf.Lerp(0f, 14f, u);
                    alpha = Mathf.Lerp(1f, 0.8f, u);
                    g = u;
                }
                else
                {
                    float u = Ease((k - 0.4f) / 0.6f);
                    y = Mathf.Lerp(14f, 40f, u);
                    alpha = Mathf.Lerp(0.8f, 0f, u);
                    sc = Mathf.Lerp(1f, 0.9f, u);
                    g = 1f;
                }

                el.position = a + new Vector3(0f, Px(y), 0f);
                el.localScale = new Vector3(sc, sc, 1f);
                group.alpha = alpha;
                rarity.color = Color.Lerp(r0, gray, g);
            });
        }

        /// <summary>捨てた札：捨て札のボタンへ、小さくなって少し傾きながら飛ぶ（0.36秒。続けて捨てると 0.05秒ずつずらす）。</summary>
        private IEnumerator FlyToDiscard(Card c, RectTransform from, Vector3 to, float delay)
        {
            var el = MakeFlyCard(c, SizeIn(from), true, out var group, out _, out _);
            Vector3 a = WorldCenter(from);
            float rot = UnityEngine.Random.Range(-8f, 8f); // 見た目だけの乱数（ゲームの乱数は使わない）
            yield return Tween(el, 0.36f, delay, k =>
            {
                float e = Ease(k);
                el.position = Vector3.Lerp(a, to, e);
                float sc = Mathf.Lerp(1f, 0.25f, e);
                el.localScale = new Vector3(sc, sc, 1f);
                el.localRotation = Quaternion.Euler(0f, 0f, rot * e);
                group.alpha = Mathf.Lerp(1f, 0.6f, e);
            });
        }

        /// <summary>手札が上限のときに引いた札：名前だけの小さな札が、山から弧を描いて捨て札へ（0.42秒）。</summary>
        private IEnumerator FlyOverflow(Card c, Vector3 from, Vector3 to)
        {
            var el = MakeFlyCard(c, new Vector2(70f, 40f) * PxScale, false, out var group, out _, out _);
            Vector3 mid = new Vector3((from.x + to.x) / 2f, from.y + Px(40f), from.z);
            yield return Tween(el, 0.42f, 0f, k =>
            {
                if (k < 0.5f)
                {
                    el.position = Vector3.Lerp(from, mid, Ease(k / 0.5f));
                }
                else
                {
                    float u = Ease((k - 0.5f) / 0.5f);
                    el.position = Vector3.Lerp(mid, to, u);
                    float sc = Mathf.Lerp(1f, 0.5f, u);
                    el.localScale = new Vector3(sc, sc, 1f);
                    group.alpha = Mathf.Lerp(1f, 0.5f, u);
                }
            });
        }

        /// <summary>混ぜ直し：捨て札の束が山へ移り、着いたところで少し揺れる（0.38秒）。</summary>
        private IEnumerator FlyStack(Vector3 from, Vector3 to)
        {
            var el = UiKit.CreateRect("FlyStack", _flyLayer);
            UiKit.Place(el, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 22f) * PxScale);
            var under = UiKit.CreateImage("Under", el, new Color(Theme.You.r, Theme.You.g, Theme.You.b, 0.55f));
            UiKit.Place(under.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(3f, 3f) * PxScale, new Vector2(16f, 22f) * PxScale);
            var top = UiKit.CreateImage("Top", el, Theme.You);
            UiKit.Stretch(top.rectTransform);
            yield return Tween(el, 0.38f, 0f, k =>
            {
                if (k < 0.8f)
                {
                    float u = Ease(k / 0.8f);
                    el.position = Vector3.Lerp(from, to, u);
                    el.localRotation = Quaternion.Euler(0f, 0f, 6f * u); // 試作の rotate(-6deg)（Unity は向きが逆）
                }
                else
                {
                    el.position = to;
                    float r = k < 0.9f ? Mathf.Lerp(6f, -4f, (k - 0.8f) / 0.1f) : Mathf.Lerp(-4f, 0f, (k - 0.9f) / 0.1f);
                    el.localRotation = Quaternion.Euler(0f, 0f, r);
                }
            });
        }

        /// <summary>新しく来た札：山から裏向きで飛び出し、途中で表に返って手札の位置に着く（0.32秒）。着いたら手札の札を見せる。</summary>
        private IEnumerator FlyArrive(Match m, Card c, RectTransform drawRt, RectTransform tile, float delay)
        {
            var size = SizeIn(tile);
            var el = MakeFlyCard(c, size, true, out _, out var back, out _);
            Vector3 a = WorldCenter(drawRt), b = WorldCenter(tile);
            float s0 = Mathf.Max(0.2f, SizeIn(drawRt).x / size.x);
            back.gameObject.SetActive(true);
            yield return Tween(el, 0.32f, delay, k =>
            {
                float e = Ease(k);
                el.position = Vector3.Lerp(a, b, e);
                float sc = Mathf.Lerp(s0, 1f, e);
                el.localScale = new Vector3(sc, sc, 1f);
                // 裏は半分まで見せ、0.5〜0.62 で消える（試作と同じ割合。消える割合は時間で数える）
                var col = back.color;
                float alpha = k < 0.5f ? 1f : k < 0.62f ? 1f - (k - 0.5f) / 0.12f : 0f;
                back.color = new Color(col.r, col.g, col.b, alpha);
                var inner = back.transform.GetChild(0).GetComponent<Image>();
                var ic = inner.color;
                inner.color = new Color(ic.r, ic.g, ic.b, alpha);
            }, () =>
            {
                _arriving.Remove(c.Id);
                if (_m != m)
                {
                    return;
                }

                for (int i = 0; i < m.Hand.Count && i < _tiles.Length; i++)
                {
                    if (m.Hand[i].Id == c.Id)
                    {
                        _tiles[i].Veil(false);
                    }
                }
            });
        }
    }
}
