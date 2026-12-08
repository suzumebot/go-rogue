using System.Collections.Generic;
using System.Linq;
using GoCommon.Fx;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GoRogue.Game
{
    /// <summary>
    /// 画面の上に出す選択の窓: 対局の設定、策（③の範囲を動かす向き）、仕切り直し石（除外する石）、先送り石（持ち越す石）、結果。
    /// 中身は開くたびに作り直す（数が少ないので）。
    /// </summary>
    public sealed partial class GameController
    {
        private RectTransform _overlayRoot;
        private RectTransform _panel;
        private bool _overlayClosable;

        private bool OverlayOpen
        {
            get { return _overlayRoot != null && _overlayRoot.gameObject.activeSelf; }
        }

        private void BuildOverlay()
        {
            _overlayRoot = UiKit.CreateRect("Overlay", _canvas.transform);
            UiKit.Place(_overlayRoot, Center, Vector2.zero, new Vector2(RefWidth, RefHeight));
            var dim = UiKit.CreateImage("Dim", _overlayRoot, Theme.Dim);
            dim.raycastTarget = true;
            dim.rectTransform.anchorMin = new Vector2(-1f, -1f);
            dim.rectTransform.anchorMax = new Vector2(2f, 2f);
            dim.rectTransform.offsetMin = Vector2.zero;
            dim.rectTransform.offsetMax = Vector2.zero;
            var panel = UiKit.CreateImage("Panel", _overlayRoot, Theme.Card);
            panel.raycastTarget = true;
            Theme.Panel(panel);
            _panel = panel.rectTransform;
            _overlayRoot.gameObject.SetActive(false);
        }

        private void CloseOverlay()
        {
            if (_overlayRoot != null)
            {
                _overlayRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>窓を開いて中身を空にする。中身は上から y を下げながら置いていく。</summary>
        private float BeginOverlay(string title, float height, bool closable)
        {
            foreach (Transform child in _panel)
            {
                Destroy(child.gameObject);
            }

            _overlayClosable = closable;
            UiKit.Place(_panel, Center, Vector2.zero, new Vector2(960f, height));
            _overlayRoot.gameObject.SetActive(true);
            _overlayRoot.SetAsLastSibling();
            var t = Theme.Text(_panel, "Title", title, 42f, Theme.Ink);
            t.fontStyle = FontStyles.Bold;
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900f, 70f));
            if (closable)
            {
                var close = UiKit.CreateButton("Close", _panel, "閉じる", 26f, CloseOverlay, "se_button");
                UiKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-80f, -44f), new Vector2(130f, 56f));
                Theme.Normal(close);
                Theme.ApplyFont(close.transform);
            }

            return -110f;
        }

        private float OverlayText(float y, string text, float size = 28f, float height = 60f)
        {
            var t = Theme.Text(_panel, "Text", text, size, Theme.Sub);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - height / 2f), new Vector2(880f, height));
            return y - height;
        }

        private Button OverlayButton(float x, float y, float w, float h, string label, UnityAction onClick, bool primary = false, bool selected = false)
        {
            var b = UiKit.CreateButton("Button", _panel, label, 30f, onClick, "se_button");
            UiKit.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(x, y - h / 2f), new Vector2(w, h));
            if (primary)
            {
                Theme.Primary(b);
            }
            else if (selected)
            {
                Theme.Paint(b, Theme.Hex(0xFBE9E3), Theme.You, Theme.Ink);
            }
            else
            {
                Theme.Normal(b);
            }

            Theme.ApplyFont(b.transform);
            return b;
        }

        // ---------------------------------------------------------------- 対局の設定

        private void OpenSetup()
        {
            float y = BeginOverlay("対局の設定", 880f, _m != null);
            y = OverlayText(y, "挑戦の流れ（マップ・報酬）はまだないので、キャラと相手を選んで1局ずつ遊びます。山は普通の石8枚・固定の石・キャラと共有の石からランダムに6枚。", 26f, 90f);
            y -= 20f;
            y = OverlayText(y, "キャラ", 30f, 50f);
            for (int i = 0; i < GameData.Characters.Count; i++)
            {
                int index = i;
                var c = GameData.Characters[i];
                OverlayButton(-300f + i * 300f, y, 280f, 80f, c.Name, () => { _charaIndex = index; OpenSetup(); }, false, i == _charaIndex);
            }

            y -= 100f;
            y = OverlayText(y, "相手", 30f, 50f);
            var cpu = GameData.CpuList[_cpuIndex];
            int chapter = GameData.Chapters.ToList().FindIndex(ch => ch.Normals.Concat(ch.Elites).Concat(ch.Bosses).Contains(cpu.Key));
            OverlayButton(-380f, y, 110f, 80f, "◀", () => { _cpuIndex = (_cpuIndex + GameData.CpuList.Count - 1) % GameData.CpuList.Count; OpenSetup(); });
            var name = Theme.Text(_panel, "CpuName", $"{cpu.Name}<size=70%>（{cpu.Kind}・{GameData.Chapters[chapter].Name}・{GameData.Chapters[chapter].Size}路）</size>", 32f, Theme.Cpu);
            UiKit.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - 40f), new Vector2(620f, 80f));
            OverlayButton(380f, y, 110f, 80f, "▶", () => { _cpuIndex = (_cpuIndex + 1) % GameData.CpuList.Count; OpenSetup(); });
            y -= 90f;
            y = OverlayText(y, cpu.TraitDesc ?? cpu.Hint, 24f, 70f);
            y -= 10f;
            y = OverlayText(y, "難易度", 30f, 50f);
            for (int i = 0; i < GameData.Diffs.Count; i++)
            {
                int index = i;
                OverlayButton(-300f + i * 300f, y, 280f, 80f, GameData.Diffs[i].Name, () => { _diffIndex = index; OpenSetup(); }, false, i == _diffIndex);
            }

            y -= 120f;
            OverlayButton(0f, y, 420f, 100f, "開始", StartBattle, true);
        }

        // ---------------------------------------------------------------- 策・仕切り直し・先送り

        private void OpenSaku()
        {
            if (_m.Reserve <= 0 || _m.Range3 == null)
            {
                _m.UseSaku(0); // 文だけ出る（策がない・範囲がない）
                Refresh();
                return;
            }

            float y = BeginOverlay("策：③の範囲を1マスずらす", 420f, true);
            y -= 20f;
            string[] names = { "上へ", "右へ", "下へ", "左へ" };
            for (int d = 0; d < 4; d++)
            {
                int dir = d;
                var b = OverlayButton(-330f + d * 220f, y, 200f, 90f, names[d], () => { CloseOverlay(); _m.UseSaku(dir); AfterStep(); });
                b.interactable = _m.SakuMoved(d) != null;
            }
        }

        private void OpenKumotsu()
        {
            var card = _m.Hand[_m.Sel];
            var others = _m.Hand.Where(h => h != card).ToList();
            float y = BeginOverlay("仕切り直し石：除外する石を1つ選ぶ", 260f + 100f * ((others.Count + 2) / 3), true);
            y = OverlayText(y, "選んだ石をこの局だけ除外し、残りの手札を捨てて5枚引き直す（3手に数えない）", 24f, 60f);
            if (others.Count == 0)
            {
                OverlayText(y, "ほかの手札がない", 28f, 60f);
                return;
            }

            for (int i = 0; i < others.Count; i++)
            {
                var victim = others[i];
                OverlayButton(-300f + (i % 3) * 300f, y - (i / 3) * 100f, 280f, 84f, victim.Label, () => { CloseOverlay(); _m.UseKumotsu(victim); AfterStep(); });
            }
        }

        private void OpenKeep()
        {
            var hand = _m.Hand.ToList();
            float y = BeginOverlay("先送り石：次の手札に持ち越す石を選ぶ", 300f + 100f * ((hand.Count + 2) / 3), false);
            for (int i = 0; i < hand.Count; i++)
            {
                var c = hand[i];
                OverlayButton(-300f + (i % 3) * 300f, y - (i / 3) * 100f, 280f, 84f, c.Label, () => { CloseOverlay(); _m.ChooseKeep(c); AfterStep(); });
            }

            y -= ((hand.Count + 2) / 3) * 100f + 10f;
            OverlayButton(0f, y, 360f, 84f, "持ち越さない", () => { CloseOverlay(); _m.ChooseKeep(null); AfterStep(); });
        }

        // ---------------------------------------------------------------- 結果

        private void OpenResult()
        {
            var r = _m.Result;
            if (r == null)
            {
                return;
            }

            string head = r.Win ? "勝ち！" : "負け";
            string margin = System.Math.Abs(r.Margin).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            string body = r.CpuResigned ? "CPU が投了した。" : r.Resigned ? "投了した。" :
                $"あなた {r.ScoreP}　CPU {r.ScoreC}＋コミ {_m.Komi.ToString(System.Globalization.CultureInfo.InvariantCulture)}　→ {(r.Margin > 0 ? margin + "目勝ち" : margin + "目負け")}";
            float y = BeginOverlay(head, 420f, true);
            y = OverlayText(y, body, 32f, 80f);
            y -= 30f;
            OverlayButton(-220f, y, 400f, 96f, "同じ相手ともう一度", StartBattle, true);
            OverlayButton(220f, y, 400f, 96f, "対局の設定", OpenSetup);
        }
    }
}
