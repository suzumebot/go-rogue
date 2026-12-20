using System;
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
    /// 画面の上に出す窓（対局の中の選択: 策の向き・仕切り直し石・先送り石）と、窓の部品。挑戦の画面（タイトル・マップ・報酬など）も同じ窓に出す（GameController.Run.cs）。
    /// 中身は開くたびに作り直す（数が少ないので）。
    /// </summary>
    public sealed partial class GameController
    {
        private RectTransform _overlayRoot;
        private RectTransform _panel;
        private bool _overlayClosable;
        private Action _overlayOnClose; // 「閉じる」と Esc で行う先（null なら窓を閉じるだけ）
        private Image _overlayBack;     // 窓の後ろ（対局中は半透明、それ以外は画面を覆う）
        private bool _overlayShowBoard; // 次に開く窓で、後ろの対局の画面を見せる（結果の窓）

        private bool OverlayOpen
        {
            get { return _overlayRoot != null && _overlayRoot.gameObject.activeSelf; }
        }

        private void BuildOverlay()
        {
            _overlayRoot = UiKit.CreateRect("Overlay", _canvas.transform);
            UiKit.Place(_overlayRoot, Center, Vector2.zero, new Vector2(RefWidth, RefHeight));
            var dim = UiKit.CreateImage("Dim", _overlayRoot, Theme.Dim);
            _overlayBack = dim;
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

        // 「閉じる」と Esc：戻り先があればそこへ戻る（マップから開いた窓など、閉じると何も残らない場合）
        private void DismissOverlay()
        {
            var back = _overlayOnClose;
            if (back != null)
            {
                back();
            }
            else
            {
                CloseOverlay();
            }
        }

        /// <summary>窓を開いて中身を空にする。中身は上から y を下げながら置いていく。onClose は「閉じる」と Esc の戻り先。</summary>
        private float BeginOverlay(string title, float height, bool closable, Action onClose = null)
        {
            foreach (Transform child in _panel)
            {
                Destroy(child.gameObject);
            }

            _overlayClosable = closable;
            _overlayOnClose = onClose;
            // 後ろの対局の画面を見せるのは、対局中の窓（メニュー・策・仕切り直し石など）と、対局直後の勝敗の窓だけ。
            // タイトル・マップ・報酬・修行場などは、画面全体を覆って後ろを見せない（2026-12-20 作者の指摘）
            bool showBoard = InBattle || _overlayShowBoard;
            _overlayShowBoard = false;
            _overlayBack.color = showBoard ? Theme.Dim : Theme.Background;
            UiKit.Place(_panel, Center, Vector2.zero, new Vector2(960f, height));
            _overlayRoot.gameObject.SetActive(true);
            _overlayRoot.SetAsLastSibling();
            var t = Theme.Text(_panel, "Title", title, 42f, Theme.Ink);
            t.fontStyle = FontStyles.Bold;
            // 「閉じる」があるときは、見出しをその左までにする。長い見出しは文字を小さくして1行に収める（2026-12-15 作者の指摘）
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), closable ? new Vector2(-80f, -50f) : new Vector2(0f, -50f), new Vector2(closable ? 740f : 900f, 70f));
            t.enableAutoSizing = true;
            t.fontSizeMin = 26f;
            t.fontSizeMax = 42f;
            if (closable)
            {
                var close = UiKit.CreateButton("Close", _panel, "閉じる", 26f, DismissOverlay, "se_button");
                UiKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-80f, -44f), new Vector2(130f, 56f));
                Theme.Normal(close);
                Theme.ApplyFont(close.transform);
            }

            return -110f;
        }

        private float OverlayText(float y, string text, float size = 28f, float height = 60f)
        {
            var t = Theme.Text(_panel, "Text", text, size, Theme.Sub);
            // 文が長くて折り返すときは、その分だけ高くする（下のボタンに文字が入り込まないように。2026-12-15 作者の指摘）
            height = Mathf.Max(height, t.GetPreferredValues(text, 880f, 0f).y + 8f);
            UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y - height / 2f), new Vector2(880f, height));
            return y - height;
        }

        /// <summary>中身の一番下（y）が窓に収まるように、窓を下へ伸ばす（上の端の位置は変えない）。</summary>
        private void FitOverlay(float y, float margin = 40f)
        {
            var size = _panel.sizeDelta;
            float need = -y + margin;
            if (need > size.y)
            {
                _panel.sizeDelta = new Vector2(size.x, need); // 中身は窓の上の端に付いているので、一緒に動く
            }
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

        /// <summary>石の札のボタン（報酬・最初の専用石・組む）: 左にレア度の色、石の形の絵、名前、レア度、説明。</summary>
        private Button OverlayCard(float x, float y, float w, float h, string key, UnityAction onClick, string extra = null)
        {
            var def = GameData.Card(key);
            var b = OverlayButton(x, y, w, h, "", onClick);
            var bar = UiKit.CreateImage("Rarity", b.transform, Theme.Rarity[Mathf.Clamp(def.Rar, 0, 4)]);
            UiKit.Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(12f, h - Theme.ButtonRadius * 2f)); // 丸い角にかからない長さ
            // 石の形の絵（試作と同じく、札の形をそのまま黒で描く）
            StoneIcon(b.transform, def.Shape, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(84f, 72f));
            var name = Theme.Text(b.transform, "Name", $"<b>{def.Name}</b>{extra ?? ""}", 32f, Theme.Ink, TextAlignmentOptions.Top);
            UiKit.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(w - 30f, 56f));
            name.enableAutoSizing = true;
            name.fontSizeMin = 18f;
            name.fontSizeMax = 32f;
            var rar = Theme.Text(b.transform, "Rar", GameData.RarNames[def.Rar], 22f, Theme.Sub, TextAlignmentOptions.Top);
            UiKit.Place(rar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(w - 30f, 30f));
            var desc = Theme.Text(b.transform, "Desc", def.Desc, 22f, Theme.Sub, TextAlignmentOptions.TopLeft);
            UiKit.Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -184f - (h - 200f) / 2f), new Vector2(w - 34f, h - 200f));
            desc.enableAutoSizing = true;
            desc.fontSizeMin = 14f;
            desc.fontSizeMax = 22f;
            RarityFrame(b, def.Rar); // 上等・逸品・伝説は枠の色を変える（試作の .rcard）
            return b;
        }

        /// <summary>石の形の小さな絵を置く（窓の中の一覧やボタン用）。</summary>
        private static RectTransform StoneIcon(Transform parent, string shapeKey, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var area = UiKit.CreateRect("Shape", parent);
            UiKit.Place(area, anchor, position, size);
            ShapeIcon.Draw(area, shapeKey, 0, UiKit.StoneBlack, new List<Image>());
            return area;
        }

        /// <summary>石を選ぶボタン（捨て石・鍛える・組む・仕切り直し・先送り）: 左に石の形の小さな絵、右に名前（試作と同じ）。</summary>
        private Button OverlayStoneButton(float x, float y, float w, float h, Card card, UnityAction onClick, bool selected = false)
        {
            var b = OverlayButton(x, y, w, h, card.Label, onClick, false, selected);
            StoneIcon(b.transform, card.Def.Shape, new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(46f, 46f));
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.margin = new Vector4(60f, 0f, 8f, 0f);
            return b;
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
                OverlayStoneButton(-300f + (i % 3) * 300f, y - (i / 3) * 100f, 280f, 84f, victim, () => { CloseOverlay(); _m.UseKumotsu(victim); AfterStep(); });
            }

            FitOverlay(y - ((others.Count + 2) / 3) * 100f);
        }

        private void OpenKeep()
        {
            // 使った先送り石の数まで、1つずつ選ぶ（試作の askKeep と同じ）
            var hand = _m.KeepChoices();
            float y = BeginOverlay($"先送り石：次の手札に持ち越す石を選ぶ（あと{_m.KeepN}枚）", 300f + 100f * ((hand.Count + 2) / 3), false);
            for (int i = 0; i < hand.Count; i++)
            {
                var c = hand[i];
                OverlayStoneButton(-300f + (i % 3) * 300f, y - (i / 3) * 100f, 280f, 84f, c, () => { CloseOverlay(); _m.ChooseKeep(c); AfterStep(); });
            }

            y -= ((hand.Count + 2) / 3) * 100f + 10f;
            OverlayButton(0f, y, 420f, 84f, _m.Kept.Count > 0 ? "これ以上持ち越さない" : "持ち越さない", () => { CloseOverlay(); _m.ChooseKeep(null); AfterStep(); });
            FitOverlay(y - 84f);
        }
    }
}
