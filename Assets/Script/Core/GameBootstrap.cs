using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 场景兜底启动：Hall / Barrier 场景里已经直接挂好了 GameManager（见 Assets/Scenes）；
    /// 如果从其他方式进入 Play 且场景里没有 GameManager，这里自动补一个。
    /// Hall 场景按场景名识别为主界面模式，Barrier 场景为游戏玩法模式。
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (Object.FindObjectOfType<GameManager>() != null)
            {
                return;
            }

            var go = new GameObject("GoldJump");
            go.AddComponent<GameManager>();
        }
    }
}
