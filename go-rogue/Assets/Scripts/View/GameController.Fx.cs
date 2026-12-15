using System.Collections;
using System.Collections.Generic;
using GoCommon.Fx;
using TMPro;
using UnityEngine;

namespace GoRogue.Game
{
    /// <summary>
    /// 盤の演出（試作の fxText・fxRing・fxLine・fxGrow・fxFlip と同じ見せ方）。
    /// ロジック（Match）が出した演出の記録（FxEvent）を、ShowFx がここへ振り分ける。見た目だけで、ゲームの進み方は変えない
    /// （増えた石を見せる間だけ、次の CPU の手番を待たせる）。
    /// </summary>
    public sealed partial class GameController
    {
        private const float GrowWait = 0.5f;   // 増えた石を見せるまでの間（試作の GROW_WAIT）
        private const float KusabiWait = 2.0f; // 楔石が消えるのを見せてから結果を出すまで（試作は1.2秒。2026-12-14 作者の指摘で文字を長く見せるのに合わせた）
        private const float FxTextTime = 2.2f; // 石の上の文字を見せる時間（試作は1.3秒。2026-12-14 作者の指摘で約1.7倍に）
        private const float ResultWait = 0.3f; // ふつうに終局したときに結果を出すまで（試作と同じ）

        private float _fxDelay;    // 次の CPU の手番を、この秒数だけ余分に待たせる
        private bool _kusabiShown; // この手で楔石が消えた（結果を出すのを遅らせる）

        private static Color FxTextColor(string kind)
        {
            return kind == "you" ? Theme.Hex(0x8FD3FF) : kind == "cpu" ? Theme.Hex(0xFFB3A7) : Theme.Hex(0xEEEEEE);
        }

        private static Color FxRingColor(string kind)
        {
            return kind == "cpu" ? Theme.Hex(0xE0786A) : kind == "boom" ? Theme.Hex(0xFF8A3D) : kind == "curse" ? Theme.Hex(0x8E44AD) : kind == "sub" ? Theme.Hex(0xBBBBBB) : Theme.Hex(0x4AA3DF);
        }

        /// <summary>演出の記録を見せる。増えた石は隠しておき、ひと呼吸おいてから膨らませて見せる。</summary>
        private void ShowFx()
        {
            if (_m == null || _board == null)
            {
                return;
            }

            var grows = new List<FxEvent>();
            foreach (var e in _m.Fx)
            {
                switch (e.Type)
                {
                    case "callout":
                        ShowCallout(e.Text, e.Sub, e.Kind);
                        break;
                    case "text":
                        StartCoroutine(FxTextRoutine(_board, e.P, e.Text, e.Kind));
                        if (e.Text == "楔石が消えた")
                        {
                            _kusabiShown = true;
                        }

                        break;
                    case "ring":
                        StartCoroutine(FxRingRoutine(_board, e.P, e.Kind));
                        break;
                    case "flip":
                        foreach (int q in e.Pts)
                        {
                            StartCoroutine(FxStoneScale(_board, q, true));
                        }

                        break;
                    case "grow":
                        grows.Add(e);
                        _board.Hidden.Add(e.P);
                        break;
                    case "reshuffle":
                        _handReshuffle = true; // 札の動きは、手札を描くときに見せる（GameController.Hand.cs）
                        break;
                    case "overflow":
                        _handOverflow.Add(e.Card);
                        break;
                }
            }

            _m.Fx.Clear();
            if (grows.Count > 0)
            {
                StartCoroutine(RevealGrow(_board, grows));
                _fxDelay = Mathf.Max(_fxDelay, GrowWait + 0.5f); // 試作と同じく、見せ終わるまで CPU を待たせる
            }
        }

        /// <summary>増えた石を、ひと呼吸おいてから見せる: 膨らんで現れ、波紋と、元の石からの光の線と、効果の名前を出す。</summary>
        private IEnumerator RevealGrow(BoardView board, List<FxEvent> grows)
        {
            yield return new WaitForSeconds(GrowWait);
            if (board == null || board != _board)
            {
                yield break;
            }

            foreach (var g in grows)
            {
                board.Hidden.Remove(g.P);
            }

            Refresh();
            foreach (var g in grows)
            {
                string kind = g.Color == Colors.P ? "you" : "cpu";
                StartCoroutine(FxStoneScale(board, g.P, false));
                StartCoroutine(FxRingRoutine(board, g.P, kind));
                if (g.Src >= 0)
                {
                    StartCoroutine(FxLineRoutine(board, g.Src, g.P, kind));
                }

                if (!string.IsNullOrEmpty(g.Text))
                {
                    StartCoroutine(FxTextRoutine(board, g.P, g.Text, kind));
                }
            }
        }

        /// <summary>点の上に短い文字を浮かべる（守った・鎧が外れた・身代わり・楔石が消えた など）。</summary>
        private IEnumerator FxTextRoutine(BoardView board, int p, string text, string kind)
        {
            if (board == null || p < 0 || string.IsNullOrEmpty(text))
            {
                yield break;
            }

            float sp = board.Spacing;
            var back = UiKit.CreateImage("FxText", board.FxLayer, new Color(0.12f, 0.12f, 0.12f, 0.8f));
            var label = Theme.Text(back.transform, "Label", text, sp * 0.3f, FxTextColor(kind));
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
            var pref = label.GetPreferredValues(text);
            var size = new Vector2(pref.x + sp * 0.3f, pref.y + sp * 0.1f);
            var basePos = board.PointPosition(p) + new Vector2(0f, sp * 0.5f);
            UiKit.Place(back.rectTransform, new Vector2(0.5f, 0.5f), basePos, size);
            UiKit.Stretch(label.rectTransform);
            var group = back.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            const float dur = FxTextTime;
            float t = 0f;
            while (t < dur && back != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                // 試作と同じ割合: 現れるのは最初の約0.25秒、はっきり見せて、最後の25%で消える。そのあいだ、少しずつ上へ浮く
                float appear = 0.25f / dur;
                group.alpha = k < appear ? k / appear : k < 0.75f ? 1f : 1f - (k - 0.75f) / 0.25f;
                back.rectTransform.anchoredPosition = basePos + new Vector2(0f, Mathf.Lerp(0.2f, 1.2f, k) * size.y);
                yield return null;
            }

            if (back != null)
            {
                Destroy(back.gameObject);
            }
        }

        /// <summary>点に波紋を出す（爆発・呪い・罠・鎧が外れた など）。</summary>
        private IEnumerator FxRingRoutine(BoardView board, int p, string kind)
        {
            if (board == null || p < 0)
            {
                yield break;
            }

            float sp = board.Spacing;
            var ring = UiKit.CreateImage("FxRing", board.FxLayer, FxRingColor(kind), UiKit.Ring);
            UiKit.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), board.PointPosition(p), new Vector2(sp, sp));
            float big = kind == "boom" ? 2.3f : 1.9f; // 爆発は大きめ（試作は線を太くしている）
            var c = ring.color;
            const float dur = 0.7f;
            float t = 0f;
            while (t < dur && ring != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = 1f - (1f - k) * (1f - k); // ゆっくり止まる
                float s = Mathf.Lerp(0.6f, big, e);
                ring.rectTransform.localScale = new Vector3(s, s, 1f);
                ring.color = new Color(c.r, c.g, c.b, 0.9f * (1f - e));
                yield return null;
            }

            if (ring != null)
            {
                Destroy(ring.gameObject);
            }
        }

        /// <summary>元の石から新しい石へ、光の線を一瞬伸ばす（伸び石・種まき石・分裂石など）。</summary>
        private IEnumerator FxLineRoutine(BoardView board, int from, int to, string kind)
        {
            if (board == null)
            {
                yield break;
            }

            float sp = board.Spacing;
            Vector2 a = board.PointPosition(from), b = board.PointPosition(to);
            float len = (b - a).magnitude;
            var line = UiKit.CreateImage("FxLine", board.FxLayer, FxRingColor(kind));
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            var c = line.color;
            const float dur = 0.6f;
            float t = 0f;
            while (t < dur && line != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                // 前半で元の石から伸び、後半で消える（試作と同じ）
                rt.sizeDelta = new Vector2(len * Mathf.Clamp01(k / 0.5f), sp * 0.1f);
                float alpha = k < 0.5f ? k / 0.5f : 1f - (k - 0.5f) / 0.5f;
                line.color = new Color(c.r, c.g, c.b, alpha);
                yield return null;
            }

            if (line != null)
            {
                Destroy(line.gameObject);
            }
        }

        /// <summary>
        /// 石の大きさを動かす。flip が true なら、色が変わる石がくるっと裏返る（横に縮んで戻る）。
        /// false なら、増えた石が膨らんで現れる（0 → 1.15 → 1）。
        /// </summary>
        private IEnumerator FxStoneScale(BoardView board, int p, bool flip)
        {
            if (board == null || p < 0)
            {
                yield break;
            }

            var rt = board.StoneRect(p);
            if (flip)
            {
                board.FlipOld.Add(p); // 元の色のまま裏返り始める（2026-12-14 作者の指摘）
            }

            const float dur = 0.45f;
            float t = 0f;
            while (t < dur && rt != null)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                if (flip)
                {
                    // 横に縮みきった（石が見えなくなった）ところで、今の色に変える
                    if (k >= 0.5f && board.FlipOld.Remove(p) && _m != null && board == _board)
                    {
                        board.SetStoneColor(p, _m.Board[p]);
                    }

                    rt.localScale = new Vector3(Mathf.Abs(Mathf.Cos(k * Mathf.PI)), 1f, 1f);
                }
                else
                {
                    float s = k < 0.7f ? Mathf.Lerp(0f, 1.15f, k / 0.7f) : Mathf.Lerp(1.15f, 1f, (k - 0.7f) / 0.3f);
                    rt.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            if (rt != null)
            {
                rt.localScale = Vector3.one;
            }

            if (board != null && flip && board.FlipOld.Remove(p) && _m != null && board == _board)
            {
                board.SetStoneColor(p, _m.Board[p]);
            }
        }

        /// <summary>終局したら、楔石が消えたときは消えるのを見せてから（約1.2秒）、そうでなければ少しおいて結果を出す。</summary>
        private IEnumerator OpenResultLater()
        {
            float wait = _kusabiShown ? KusabiWait : ResultWait;
            _kusabiShown = false;
            yield return new WaitForSeconds(wait);
            OpenResult();
        }
    }
}
