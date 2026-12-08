using UnityEngine;

namespace GoRogue.Game
{
    /// <summary>
    /// シーンを読み込んだ後に GameController を自動で作る。
    /// シーンに何も置かなくても、Play を押せばゲームが始まる（go-drop・go-climb と同じ）。
    /// </summary>
    internal static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateGame()
        {
            if (Object.FindObjectOfType<GameController>() != null)
            {
                return;
            }

            new GameObject("GoRogue").AddComponent<GameController>();
        }
    }
}
