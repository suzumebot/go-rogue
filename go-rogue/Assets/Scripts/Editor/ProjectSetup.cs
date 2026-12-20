using UnityEditor;
using UnityEngine;

namespace GoRogue.Game.EditorTools
{
    /// <summary>
    /// unityroom で公開するための Player の設定を、エディターを開いた時に合わせる（go-climb と同じ値）。
    /// - 会社名 雀bot、製品名 ローグラ囲碁（2026-12-20。前は go-rogue）
    /// - WebGL の画面 1280×720（横長 16:9）。unityroom の表示サイズも 1280×720、フルスクリーン時は「画面全体に表示」にする。
    ///   スマホやタブレットは unityroom で常にフルスクリーンになるので、縦に持てば縦長の配置に切り替わる
    /// - 圧縮 Gzip、解凍のフォールバックなし（unityroom の決まり）
    /// - 裏に回っても動き続ける（CPU が考えている途中で止まらないように）
    /// 値がすでに同じなら何もしない。メニュー「go-rogue / Player の設定を合わせる」でも実行できる。
    /// </summary>
    [InitializeOnLoad]
    internal static class ProjectSetup
    {
        static ProjectSetup()
        {
            EditorApplication.delayCall += () => Apply(false);
        }

        [MenuItem("go-rogue/Player の設定を合わせる")]
        private static void ApplyFromMenu()
        {
            Apply(true);
        }

        private static void Apply(bool verbose)
        {
            bool changed = false;
            if (PlayerSettings.companyName != "雀bot")
            {
                PlayerSettings.companyName = "雀bot";
                changed = true;
            }

            if (PlayerSettings.productName != "ローグラ囲碁")
            {
                PlayerSettings.productName = "ローグラ囲碁";
                changed = true;
            }

            if (PlayerSettings.defaultWebScreenWidth != 1280 || PlayerSettings.defaultWebScreenHeight != 720)
            {
                PlayerSettings.defaultWebScreenWidth = 1280;
                PlayerSettings.defaultWebScreenHeight = 720;
                changed = true;
            }

            if (PlayerSettings.WebGL.compressionFormat != WebGLCompressionFormat.Gzip)
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                changed = true;
            }

            if (PlayerSettings.WebGL.decompressionFallback)
            {
                PlayerSettings.WebGL.decompressionFallback = false;
                changed = true;
            }

            if (!PlayerSettings.runInBackground)
            {
                PlayerSettings.runInBackground = true;
                changed = true;
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("go-rogue: Player の設定を unityroom 用に合わせました（1280×720、Gzip、解凍のフォールバックなし）");
            }
            else if (verbose)
            {
                Debug.Log("go-rogue: Player の設定はすでに合っています");
            }
        }
    }
}
