using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using WeChatWASM;

namespace GoldJump.EditorTools
{
    /// <summary>
    /// 一键导出微信小游戏。
    /// 编辑器菜单：GoldJump/导出微信小游戏；命令行：
    ///   Unity.exe -batchmode -quit -projectPath &lt;工程&gt; -executeMethod GoldJump.EditorTools.WeChatBuild.Export -logFile build.log
    /// 导出到 Build/WeChat：其中 minigame/ 用微信开发者工具打开，webgl/ 是中间产物。
    /// </summary>
    public static class WeChatBuild
    {
        /// <summary>小游戏 AppID。</summary>
        const string AppId = "wx34c2f3a6fcbd3022";
        /// <summary>开发者工具里显示的项目名。</summary>
        const string ProjectName = "跃光";
        /// <summary>导出目录（相对工程根目录）。</summary>
        const string OutputDir = "Build/WeChat";

        [MenuItem("GoldJump/导出微信小游戏")]
        public static void ExportFromMenu()
        {
            WXConvertCore.WXExportError result = Run();
            EditorUtility.DisplayDialog("导出微信小游戏",
                result == WXConvertCore.WXExportError.SUCCEED
                    ? "导出成功：" + Path.GetFullPath(OutputDir) + "/minigame"
                    : "导出失败：" + result + "，详情见 Console",
                "确定");
        }

        /// <summary>命令行入口：失败时以非 0 退出码结束。</summary>
        public static void Export()
        {
            WXConvertCore.WXExportError result;
            try
            {
                result = Run();
            }
            catch (Exception e)
            {
                Debug.LogError("[WeChatBuild] 导出异常：" + e);
                EditorApplication.Exit(1);
                return;
            }

            EditorApplication.Exit(result == WXConvertCore.WXExportError.SUCCEED ? 0 : 1);
        }

        static WXConvertCore.WXExportError Run()
        {
            WXEditorScriptObject config = UnityUtil.GetEditorConf();
            config.ProjectConf.Appid = AppId;
            config.ProjectConf.projectName = ProjectName;
            config.ProjectConf.relativeDST = OutputDir;
            config.ProjectConf.DST = Path.GetFullPath(OutputDir);
            // 首包资源放进小游戏包内（data-package 分包）并 brotli 压缩，不需要 CDN 就能运行。
            // 微信要求代码包总大小 ≤ 30MB；超出时 SDK 会自动退回 CDN 方式并报错，那时再配置 CDN。
            config.ProjectConf.assetLoadType = 1;
            config.ProjectConf.compressDataPackage = true;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            Debug.Log("[WeChatBuild] 开始导出 AppID=" + AppId + " → " + config.ProjectConf.DST);
            WXConvertCore.WXExportError result = WXConvertCore.DoExport();
            if (result == WXConvertCore.WXExportError.SUCCEED)
            {
                Debug.Log("[WeChatBuild] 导出成功：" + Path.Combine(config.ProjectConf.DST, "minigame"));
            }
            else
            {
                Debug.LogError("[WeChatBuild] 导出失败：" + result);
            }

            return result;
        }
    }
}
