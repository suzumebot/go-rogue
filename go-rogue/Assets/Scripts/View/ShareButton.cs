using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GoRogue.Game
{
    /// <summary>
    /// 押すと X（Twitter）の投稿画面を開くボタン（go-climb・go-reel の ShareButton と同じ。2026-12-18）。
    /// WebGL では、押した時に予約し、離した時にブラウザ側で開く（ポップアップブロック対策。Plugins/WebGL/GoRogueShare.jslib）。
    /// ゲームのページの URL（GameUrl）は、unityroom で公開してから入れる（Docs/release_checklist.md の 0.5章）。文面は GameController.Run.cs の ShareText。
    /// </summary>
    public sealed class ShareButton : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        /// <summary>unityroom のゲームのページ（ゲーム固有ID rogura-igo。2026-12-20 決定）。空なら URL を付けない。</summary>
        public const string GameUrl = "https://unityroom.com/games/rogura-igo";

        /// <summary>文の最後に付けるハッシュタグ（# は付けない）。ゲームのハッシュタグ #ローグラ囲碁 は文の最初に入れる（ShareText）。</summary>
        public static readonly string[] Hashtags = { "unityroom" };

        public string Text { get; set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void GoRogueShare_OpenOnRelease(string url);
#endif

        public static string BuildUrl(string text)
        {
            string url = "https://x.com/intent/tweet?text=" + Uri.EscapeDataString(text);
            if (Hashtags.Length > 0)
            {
                url += "&hashtags=" + Uri.EscapeDataString(string.Join(",", Hashtags));
            }

            if (!string.IsNullOrEmpty(GameUrl))
            {
                url += "&url=" + Uri.EscapeDataString(GameUrl);
            }

            return url;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            GoRogueShare_OpenOnRelease(BuildUrl(Text ?? ""));
#endif
        }

        public void OnPointerClick(PointerEventData eventData)
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            Application.OpenURL(BuildUrl(Text ?? ""));
#endif
        }
    }
}
