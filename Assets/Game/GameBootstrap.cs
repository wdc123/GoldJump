using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 场景零配置启动：任何场景进入 Play 都会自动创建 GameManager。
    /// 因此 SampleScene 不需要挂任何脚本，也可以直接把游戏放进取景器测试。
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
