using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 新目录资源的运行时索引：Sticker（贴图）、Animator（动作与控制器）、Prefab/Effects（特效预制体）、
    /// Effects/Textures（特效贴图）。资源本体放在各自目录里，本资产只保存引用（放在 Resources/Config 下），
    /// 运行时通过 <see cref="Instance"/> 按名字取用。
    /// 由编辑器菜单 GoldJump/构建资源与场景（ProjectAssetBuilder.BuildAll）自动生成。
    /// </summary>
    public class AssetLibrary : ScriptableObject
    {
        [Header("Sticker")]
        public Sprite background;
        public Sprite title;
        public Sprite start;
        public Sprite sheepOpenEye;
        public Sprite sheepCloseEye;
        public Sprite river;
        [Tooltip("上方终点陆地 Sticker/land_up")]
        public Sprite landUp;
        [Tooltip("下方起点陆地 Sticker/land_down")]
        public Sprite landDown;
        [Tooltip("起点沙岸上的关首石碑 Sticker/stele（正面刻关卡名字）")]
        public Sprite stele;
        [Tooltip("河里的鱼影 Sticker/fish")]
        public Sprite fish;
        public Sprite[] items;
        public Sprite[] platforms;

        [Header("Animator")]
        public RuntimeAnimatorController sheepBlinkController;
        public RuntimeAnimatorController platformDropController;
        public float platformDropClipHeight = 9f;
        public float platformDropClipTime = 0.55f;

        [Header("Prefab/Effects")]
        public GameObject waterSplashPrefab;
        public GameObject centerHitPrefab;
        public GameObject goldLightPrefab;
        public GameObject riverBankPrefab;

        [Header("Effects/Textures")]
        public Sprite ringSprite;
        public Sprite glowSprite;
        public Sprite sparkleSprite;
        public Sprite softShadowSprite;
        public Sprite haySeamlessSprite;
        public Sprite grassSeamlessSprite;
        public Sprite waterSeamlessSprite;

        [Header("Effects/Materials (自然河岸过渡 Shader 材质)")]
        public Material landEdgeMaterial;
        public Material shoreTransitionMaterial;
        public Material riverFlowMaterial;
        public Material landFillMaterial;
        public Material riverFillMaterial;

        static AssetLibrary cached;

        /// <summary>运行时按固定路径读取资源索引；不存在时返回 null（各调用方自行兜底）。</summary>
        public static AssetLibrary Instance
        {
            get
            {
                if (cached == null)
                {
                    cached = Resources.Load<AssetLibrary>("Config/AssetLibrary");
                }

                return cached;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            cached = null;
        }

        Dictionary<string, Sprite> stickerLookup;

        /// <summary>按 Sticker 下的资源名查找贴图：支持 "bg"、"item/item_1"、"pf/pf_1_1" 以及带扩展名 / UI 前缀的旧写法。</summary>
        public Sprite FindSticker(string key)
        {
            string normalized = NormalizeKey(key);
            if (string.IsNullOrEmpty(normalized))
            {
                return null;
            }

            if (stickerLookup == null)
            {
                BuildStickerLookup();
            }

            Sprite sprite;
            if (stickerLookup.TryGetValue(normalized, out sprite))
            {
                return sprite;
            }

            // 允许只写短名（如 "pf_1_1"），在完整路径 key 里找同名项。
            if (!normalized.Contains("/"))
            {
                if (stickerLookup.TryGetValue("item/" + normalized, out sprite))
                {
                    return sprite;
                }

                if (stickerLookup.TryGetValue("pf/" + normalized, out sprite))
                {
                    return sprite;
                }
            }

            return null;
        }

        void BuildStickerLookup()
        {
            stickerLookup = new Dictionary<string, Sprite>();
            AddSticker("bg", background);
            AddSticker("title", title);
            AddSticker("start", start);
            AddSticker("sheep_open_eye", sheepOpenEye);
            AddSticker("sheep_close_eye", sheepCloseEye);
            AddSticker("river", river);
            AddSticker("land_up", landUp);
            AddSticker("land_down", landDown);
            AddSticker("stele", stele);
            AddSticker("fish", fish);

            if (items != null)
            {
                for (int i = 0; i < items.Length; i++)
                {
                    AddSticker("item/item_" + (i + 1), items[i]);
                }
            }

            if (platforms != null)
            {
                for (int i = 0; i < platforms.Length; i++)
                {
                    Sprite sprite = platforms[i];
                    if (sprite != null)
                    {
                        AddSticker("pf/" + sprite.name, sprite);
                    }
                }
            }
        }

        void AddSticker(string key, Sprite sprite)
        {
            if (sprite == null || string.IsNullOrEmpty(key))
            {
                return;
            }

            string normalized = NormalizeKey(key);
            if (!stickerLookup.ContainsKey(normalized))
            {
                stickerLookup[normalized] = sprite;
            }

            if (!string.IsNullOrEmpty(sprite.name) && !stickerLookup.ContainsKey(sprite.name))
            {
                stickerLookup[sprite.name] = sprite;
            }
        }

        static string NormalizeKey(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            string value = key.Trim().Replace("\\", "/");
            int ext = value.LastIndexOf('.');
            if (ext > 0)
            {
                value = value.Substring(0, ext);
            }

            if (value.StartsWith("Resources/"))
            {
                value = value.Substring("Resources/".Length);
            }

            if (value.StartsWith("UI/"))
            {
                value = value.Substring("UI/".Length);
            }

            if (value.StartsWith("Sticker/"))
            {
                value = value.Substring("Sticker/".Length);
            }

            return value;
        }
    }
}
