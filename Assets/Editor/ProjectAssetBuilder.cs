using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoldJump;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GoldJump.EditorTools
{
    /// <summary>
    /// v1.0.4 目录整理后的资源构建工具（编辑器菜单 GoldJump/构建资源与场景，或命令行 -executeMethod GoldJump.EditorTools.ProjectAssetBuilder.BuildAll）：
    ///  1. 配置 Sticker 下 river / land_up / land_down 等贴图的 Sprite 导入设置；
    ///  2. 生成 Effects 下的特效贴图（Ring / Glow / Sparkle / SoftShadow）、材质与球体网格；
    ///  3. 生成 Animator 下的动画与控制器：SheepBlink.anim / SheepBlink.controller（小羊眨眼）、
    ///     PlatformDrop.anim / PlatformDrop.controller（台子下落，落水即静止，关键帧事件 OnDropImpact 调用水波扩散 + 水花四溅）；
    ///  4. 生成 Prefab/Effects 下的特效预制体：WaterSplashEffect / CenterHitEffect / GoldLightEffect / RiverBankEffect；
    ///  5. 生成 Resources/Config/AssetLibrary.asset 资源索引；
    ///  6. 生成 Scenes/Hall.unity（主界面）与 Scenes/Barrier.unity（游戏场景），删除多余的 SampleScene 并写入 Build Settings。
    /// </summary>
    public static class ProjectAssetBuilder
    {
        const string StickerDir = "Assets/Sticker";
        const string AnimatorDir = "Assets/Animator";
        const string EffectsDir = "Assets/Effects";
        const string PrefabDir = "Assets/Prefab/Effects";
        const string ScenesDir = "Assets/Scenes";
        const string LibraryAssetPath = "Assets/Resources/Config/AssetLibrary.asset";

        const float DropClipHeight = 9f;
        const float DropClipTime = 0.55f;
        const float DropClipHold = 0.05f;

        [MenuItem("GoldJump/构建资源与场景 (v1.0.4)")]
        public static void BuildAllFromMenu()
        {
            BuildAll();
            EditorUtility.DisplayDialog("GoldJump", "资源与场景构建完成。", "确定");
        }

        public static void BuildAll()
        {
            Debug.Log("[ProjectAssetBuilder] Begin");

            EnsureFolder(AnimatorDir);
            EnsureFolder(EffectsDir + "/Materials");
            EnsureFolder(EffectsDir + "/Textures");
            EnsureFolder(EffectsDir + "/Meshes");
            EnsureFolder("Assets/Prefab");
            EnsureFolder(PrefabDir);
            EnsureFolder(ScenesDir);
            EnsureFolder("Assets/Resources/Config");

            // 1. Sticker 贴图导入设置（场景大图 river / land_up / land_down 保持原分辨率、不压缩）。
            Sprite ring = EnsureEffectSprite("Ring", () => SpriteFactory.Ring);
            Sprite glow = EnsureEffectSprite("Glow", () => SpriteFactory.Glow);
            Sprite sparkle = EnsureEffectSprite("Sparkle", () => SpriteFactory.Sparkle);
            Sprite softShadow = EnsureEffectSprite("SoftShadow", () => SpriteFactory.SoftShadow);
            // 河流水面无缝 Repeat 贴图（Sticker/river 缺失时的兜底）；SceneLand 陆地直接使用 Sticker/land_up、land_down 原图，
            // 不再依赖 HaySeamless / GrassSeamless 中间贴图（保留生成仅作资产索引缺失时的兜底）。
            Sprite haySeamless = EnsureEffectSprite("HaySeamless", null, 1024, true);
            Sprite grassSeamless = EnsureEffectSprite("GrassSeamless", null, 1024, true);
            Sprite waterSeamless = EnsureEffectSprite("WaterSeamless", null, 1024, true);

            // 2. 材质与网格。
            Material whiteMat = EnsureEffectMaterial("EffectWhite", new Color(1f, 1f, 1f), 0.35f);
            Material goldMat = EnsureEffectMaterial("EffectGold", new Color(1f, 0.82f, 0.3f), 0.8f);
            Mesh sphereMesh = EnsureSphereMesh();
            // 自然河岸过渡用的三个 Shader 材质（陆缘溶解 LandEdge / 岸线过渡层 ShoreTransition / 水面世界坐标滚动 RiverFlow）。
            Material landEdgeMaterial = EnsureCustomMaterial("LandEdge", "GoldJump/LandEdge", EffectsDir + "/Resources/Shaders/LandEdge.shader");
            Material shoreTransitionMaterial = EnsureCustomMaterial("ShoreTransition", "GoldJump/ShoreTransition", EffectsDir + "/Resources/Shaders/ShoreTransition.shader");
            Material riverFlowMaterial = EnsureCustomMaterial("RiverFlow", "GoldJump/RiverFlow", EffectsDir + "/Resources/Shaders/RiverFlow.shader");
            Material landFillMaterial = EnsureCustomMaterial("LandFill", "GoldJump/LandFill", EffectsDir + "/Resources/Shaders/LandFill.shader");
            Material riverFillMaterial = EnsureCustomMaterial("RiverFill", "GoldJump/RiverFill", EffectsDir + "/Resources/Shaders/RiverFill.shader");

            // 3. 动画与控制器。
            RuntimeAnimatorController blinkController;
            RuntimeAnimatorController dropController;
            BuildAnimations(out blinkController, out dropController);

            // 4. 特效预制体。
            GameObject waterSplashPrefab = BuildWaterSplashPrefab(ring, whiteMat, sphereMesh);
            GameObject centerHitPrefab = BuildCenterHitPrefab(glow, ring, goldMat, sphereMesh);
            GameObject goldLightPrefab = BuildGoldLightPrefab(glow, ring, sparkle);
            GameObject riverBankPrefab = BuildSimplePrefab(PrefabDir + "/RiverBankEffect.prefab", "RiverBankEffect", typeof(RiverBankEffect));

            // 5. 资源索引。
            BuildLibrary(ring, glow, sparkle, softShadow, blinkController, dropController,
                waterSplashPrefab, centerHitPrefab, goldLightPrefab, riverBankPrefab,
                landEdgeMaterial, shoreTransitionMaterial, riverFlowMaterial, landFillMaterial, riverFillMaterial,
                haySeamless, grassSeamless, waterSeamless);

            // 6. 场景与 Build Settings。
            BuildScene(ScenesDir + "/Hall.unity", true);
            BuildScene(ScenesDir + "/Barrier.unity", false);
            if (File.Exists(Path.GetFullPath("Assets/Scenes/SampleScene.unity")))
            {
                AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenesDir + "/Hall.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/Barrier.unity", true),
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ProjectAssetBuilder] Done");
        }

        // ------------------------------------------------------------ folders

        static void EnsureFolder(string path)
        {
            path = path.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, leaf);
        }

        // ------------------------------------------------------------ sticker

        static Sprite ImportStickerSprite(string name, bool pawn = false)
        {
            string path = StickerDir + "/" + name + ".png";
            if (!File.Exists(Path.GetFullPath(path)))
            {
                Debug.LogWarning("[ProjectAssetBuilder] Missing sticker: " + path);
                return null;
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (pawn && importer != null)
            {
                // 棋子贴图在运行时按 SpriteFactory.PawnReferenceHeight 归一化：轴心在底边中点、PPU = 高度 / 0.6。
                // 眨眼动画 SheepBlink.anim 直接切换这两个导入 Sprite，导入设置必须和运行时 Sprite 的轴心 / PPU 一致，否则眨眼时会跳动。
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                float height = tex != null ? tex.height : 1109f;
                TextureImporterSettings importerSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(importerSettings);
                importerSettings.spriteAlignment = (int)SpriteAlignment.Custom;
                importerSettings.spritePivot = new Vector2(0.5f, 0f);
                importerSettings.spritePixelsPerUnit = height / SpriteFactory.PawnReferenceHeight;
                importer.SetTextureSettings(importerSettings);
                EditorUtility.SetDirty(importer);
            }

            if (importer != null)
            {
                bool changed = pawn;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }

                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }

                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    changed = true;
                }

                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }

                bool highQualitySticker = name == "river" || name == "land_up" || name == "land_down";
                if (highQualitySticker)
                {
                    // 三张场景大地图保持原始 2880 分辨率（4096 上限不缩放）且不压缩，避免被压到 2048 + DXT 后发糊。
                    if (importer.maxTextureSize != 4096)
                    {
                        importer.maxTextureSize = 4096;
                        changed = true;
                    }

                    if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        changed = true;
                    }

                    if (importer.crunchedCompression)
                    {
                        importer.crunchedCompression = false;
                        changed = true;
                    }

                    if (importer.filterMode != FilterMode.Bilinear)
                    {
                        importer.filterMode = FilterMode.Bilinear;
                        changed = true;
                    }

                    TextureImporterPlatformSettings defaultSettings = importer.GetDefaultPlatformTextureSettings();
                    if (defaultSettings.maxTextureSize != 4096
                        || defaultSettings.textureCompression != TextureImporterCompression.Uncompressed
                        || defaultSettings.crunchedCompression)
                    {
                        defaultSettings.maxTextureSize = 4096;
                        defaultSettings.textureCompression = TextureImporterCompression.Uncompressed;
                        defaultSettings.crunchedCompression = false;
                        importer.SetPlatformTextureSettings(defaultSettings);
                        changed = true;
                    }

                    // WebGL（微信小游戏）与 Standalone 平台也显式关闭压缩、使用 4096 上限，保证任何构建目标下都清晰。
                    foreach (string platformName in new[] { "Standalone", "WebGL" })
                    {
                        TextureImporterPlatformSettings platformSettings = importer.GetPlatformTextureSettings(platformName);
                        if (!platformSettings.overridden
                            || platformSettings.maxTextureSize != 4096
                            || platformSettings.textureCompression != TextureImporterCompression.Uncompressed
                            || platformSettings.crunchedCompression)
                        {
                            platformSettings.overridden = true;
                            platformSettings.maxTextureSize = 4096;
                            platformSettings.textureCompression = TextureImporterCompression.Uncompressed;
                            platformSettings.crunchedCompression = false;
                            importer.SetPlatformTextureSettings(platformSettings);
                            changed = true;
                        }
                    }
                }
                else if (importer.maxTextureSize > 2048)
                {
                    importer.maxTextureSize = 2048;
                    changed = true;
                }

                if (importer.wrapMode != TextureWrapMode.Clamp)
                {
                    importer.wrapMode = TextureWrapMode.Clamp;
                    changed = true;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning("[ProjectAssetBuilder] Sticker sprite not loaded: " + path + " (textureType=" + (importer != null ? importer.textureType.ToString() : "null") + ")");
            }

            return sprite;
        }

        // ------------------------------------------------------------ effects assets

        static Sprite EnsureEffectSprite(string name, Func<Sprite> generator, int maxSize = 256, bool wrapRepeat = false)
        {
            string path = EffectsDir + "/Textures/" + name + ".png";
            if (!File.Exists(Path.GetFullPath(path)))
            {
                Sprite source = generator != null ? generator() : null;
                if (source == null || source.texture == null)
                {
                    Debug.LogWarning("[ProjectAssetBuilder] Cannot generate effect sprite: " + name);
                    return null;
                }

                byte[] png = source.texture.EncodeToPNG();
                File.WriteAllBytes(Path.GetFullPath(path), png);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            else
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = wrapRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = maxSize;
                if (wrapRepeat)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.crunchedCompression = false;
                }
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Material EnsureEffectMaterial(string name, Color color, float emission)
        {
            string path = EffectsDir + "/Materials/" + name + ".mat";
            Shader shader = Shader.Find("Standard");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.color = color;
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", 0.35f);
            }

            if (material.HasProperty("_EmissionColor"))
            {
                if (emission > 0f)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", color * emission);
                }
                else
                {
                    material.DisableKeyword("_EMISSION");
                }
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static Material EnsureCustomMaterial(string name, string shaderName, string shaderAssetPath)
        {
            string path = EffectsDir + "/Materials/" + name + ".mat";
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderAssetPath);
            if (shader == null)
            {
                shader = Shader.Find(shaderName);
            }

            if (shader == null)
            {
                Debug.LogError("[ProjectAssetBuilder] Shader not found: " + shaderName + " (" + shaderAssetPath + ")");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            // 透明混合，关闭深度写入；兼容 SpriteRenderer / URP 2D Renderer 的透明队列。
            material.renderQueue = (int)RenderQueue.Transparent;
            if (name == "LandEdge")
            {
                // 只影响靠水一侧的一条边缘，陆地内部与资源图保持一致。
                material.SetColor("_Color", Color.white);
                material.SetFloat("_EdgeWidth", 1.1f);
                material.SetFloat("_NoiseScale", 1.35f);
                material.SetFloat("_NoiseStrength", 0.42f);
                material.SetFloat("_WaveScale", 2.2f);
                material.SetFloat("_WaveStrength", 0.14f);
                material.SetFloat("_WetWidth", 0.6f);
                material.SetFloat("_WetStrength", 0.5f);
            }
            else if (name == "ShoreTransition")
            {
                // 岸线过渡带：湿沙/浅水/泡沫保持适中透明度，自然衔接陆地与河水。
                material.SetColor("_Color", Color.white);
                material.SetColor("_WetColor", new Color(0.38f, 0.30f, 0.19f, 1f));
                material.SetColor("_ShallowColor", new Color(0.58f, 0.88f, 0.94f, 1f));
                material.SetColor("_FoamColor", Color.white);
                material.SetFloat("_HalfWidth", 2.2f);
                material.SetFloat("_ShallowWidth", 1.5f);
                material.SetFloat("_ShallowAlpha", 0.28f);
                material.SetFloat("_WetWidth", 0.55f);
                material.SetFloat("_WetAlpha", 0.38f);
                material.SetFloat("_FoamWidth", 0.10f);
                material.SetFloat("_FoamAlpha", 0.82f);
                material.SetColor("_BankShadowColor", new Color(0.03f, 0.10f, 0.15f, 1f));
                material.SetFloat("_BankShadowWidth", 0.65f);
                material.SetFloat("_BankShadowAlpha", 0.35f);
                material.SetFloat("_WallHeight", 0.6f);
                material.SetFloat("_WallAlpha", 0.96f);
                material.SetFloat("_WallNoise", 3.0f);
                material.SetColor("_WallTopColor", new Color(0.55f, 0.44f, 0.25f, 1f));
                material.SetColor("_WallColor", new Color(0.28f, 0.20f, 0.11f, 1f));
                material.SetFloat("_NoiseScale", 1.35f);
                material.SetFloat("_ShoreNoiseStrength", 0.35f);
                material.SetFloat("_FoamNoiseScale", 2.4f);
                material.SetFloat("_FlowSpeed", 0.42f);
                material.SetFloat("_WetSandTint", 0.7f);
            }
            else if (name == "RiverFlow")
            {
                // 底图原样显示，只叠加很轻的流动高光与明暗波纹。
                material.SetColor("_Color", Color.white);
                material.SetColor("_HighlightColor", new Color(0.95f, 0.99f, 1f, 1f));
                material.SetFloat("_FlowSpeed", 0.95f);
                material.SetFloat("_HighlightStrength", 0.30f);
                material.SetFloat("_RippleScale", 0.75f);
                material.SetFloat("_RippleSpeed", 1.7f);
                material.SetFloat("_ShadeStrength", 0.08f);
                material.SetFloat("_Alpha", 1f);
            }
            else if (name == "LandFill")
            {
                // 陆地填充：岸线以内完全不透明、岸线以外直接裁掉，河水不会出现在陆地上。
                // 干草 / 草地内部镜像平铺，青草岸线剖面带（含贴图底部层次泥土）垂直映射整张贴图。
                material.SetColor("_Color", Color.white);
                material.SetFloat("_ShoreY", 0f);
                material.SetFloat("_LandDirY", 1f);
                material.SetVector("_TileSize", new Vector4(2.8f, 2.8f, 0f, 0f));
                material.SetFloat("_FillMode", 0f);
                material.SetFloat("_BankHeight", 1.8f);
                material.SetVector("_UvRect", new Vector4(0f, 0f, 1f, 1f));
                material.SetFloat("_FadeHeight", 0f);
                // 河水冲上沙岸：慢节奏、浅青色半透明的清水。
                material.SetFloat("_SwashSpeed", 0.75f);
                material.SetColor("_WaterColor", new Color(0.34f, 0.60f, 0.62f, 1f));
                material.SetFloat("_WaterAlpha", 0.42f);
                material.SetFloat("_WetDarken", 0.30f);
            }
            else if (name == "RiverFill")
            {
                // 平缓、清澈的河水：河心稍快、两岸很慢，高光和明暗波都很轻，颜色向浅青色收拢。
                material.SetColor("_Color", Color.white);
                material.SetColor("_HighlightColor", new Color(0.95f, 0.99f, 1f, 1f));
                material.SetFloat("_FlowSpeed", 0.42f);
                material.SetFloat("_EdgeFlowSpeed", 0.07f);
                material.SetFloat("_FlowCycle", 5f);
                material.SetFloat("_FlowRampWidth", 3f);
                material.SetFloat("_HighlightStrength", 0.18f);
                material.SetFloat("_RippleScale", 0.6f);
                material.SetFloat("_RippleSpeed", 1.2f);
                material.SetFloat("_ShadeStrength", 0.04f);
                material.SetColor("_ClearColor", new Color(0.40f, 0.72f, 0.74f, 1f));
                material.SetFloat("_Contrast", 0.62f);
                material.SetFloat("_Brightness", 1.06f);
                material.SetVector("_TileSize", new Vector4(3.6f, 3.6f, 0f, 0f));
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh EnsureSphereMesh()
        {
            string path = EffectsDir + "/Meshes/Sphere.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                return existing;
            }

            const int lon = 16;
            const int lat = 12;
            const float radius = 0.5f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float phi = v * Mathf.PI;
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float theta = u * Mathf.PI * 2f;
                    var normal = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    vertices.Add(normal * radius);
                    normals.Add(normal);
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }

            int row = lon + 1;
            for (int y = 0; y < lat; y++)
            {
                for (int x = 0; x < lon; x++)
                {
                    int a = y * row + x;
                    int b = a + row;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }

            var mesh = new Mesh { name = "Sphere" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------ animations

        static void BuildAnimations(out RuntimeAnimatorController blinkController, out RuntimeAnimatorController dropController)
        {
            Sprite openEye = ImportStickerSprite("sheep_open_eye", true);
            Sprite closeEye = ImportStickerSprite("sheep_close_eye", true);

            // ---- 小羊眨眼：SheepBlink.anim（关键帧切换 SpriteRenderer.sprite：睁眼 → 闭眼 → 睁眼）
            string blinkClipPath = AnimatorDir + "/SheepBlink.anim";
            AssetDatabase.DeleteAsset(blinkClipPath);
            var blinkClip = new AnimationClip { name = "SheepBlink", frameRate = 60f };
            var spriteBinding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite",
            };
            var spriteKeys = new List<ObjectReferenceKeyframe>
            {
                new ObjectReferenceKeyframe { time = 0f, value = openEye },
                new ObjectReferenceKeyframe { time = 0.02f, value = closeEye },
                new ObjectReferenceKeyframe { time = 0.10f, value = closeEye },
                new ObjectReferenceKeyframe { time = 0.12f, value = openEye },
            };
            AnimationUtility.SetObjectReferenceCurve(blinkClip, spriteBinding, spriteKeys.ToArray());
            AnimationClipSettings blinkSettings = AnimationUtility.GetAnimationClipSettings(blinkClip);
            blinkSettings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(blinkClip, blinkSettings);
            AssetDatabase.CreateAsset(blinkClip, blinkClipPath);

            string blinkControllerPath = AnimatorDir + "/SheepBlink.controller";
            AssetDatabase.DeleteAsset(blinkControllerPath);
            AnimatorController blinkAnimator = AnimatorController.CreateAnimatorControllerAtPath(blinkControllerPath);
            blinkAnimator.AddParameter("Blink", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine blinkMachine = blinkAnimator.layers[0].stateMachine;
            AnimatorState idleState = blinkMachine.AddState("Idle");
            AnimatorState blinkState = blinkMachine.AddState("Blink");
            blinkState.motion = blinkClip;
            blinkMachine.defaultState = idleState;
            AnimatorStateTransition toBlink = idleState.AddTransition(blinkState);
            toBlink.hasExitTime = false;
            toBlink.hasFixedDuration = true;
            toBlink.duration = 0f;
            toBlink.AddCondition(AnimatorConditionMode.If, 0f, "Blink");
            AnimatorStateTransition backToIdle = blinkState.AddTransition(idleState);
            backToIdle.hasExitTime = true;
            backToIdle.exitTime = 1f;
            backToIdle.hasFixedDuration = true;
            backToIdle.duration = 0f;
            EditorUtility.SetDirty(blinkAnimator);
            blinkController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(blinkControllerPath);

            // ---- 台子下落：PlatformDrop.anim（DropOffset 只做加速下落，落水后停在原位保持静止，不再回弹 / 晃动），
            //      关键帧 0.55s 上挂 AnimationEvent OnDropImpact()，落水瞬间只触发水波扩散 + 水花四溅。
            string dropClipPath = AnimatorDir + "/PlatformDrop.anim";
            AssetDatabase.DeleteAsset(dropClipPath);
            var dropClip = new AnimationClip { name = "PlatformDrop", frameRate = 60f };
            const string target = "Shaker/DropOffset";
            var posX = new AnimationCurve();
            var posY = new AnimationCurve();
            var posZ = new AnimationCurve();
            float total = DropClipTime + DropClipHold;
            int sampleCount = Mathf.CeilToInt(total * 60f);
            for (int i = 0; i <= sampleCount; i++)
            {
                float t = Mathf.Min(total, i / 60f);
                float k = Mathf.Clamp01(t / DropClipTime);
                float y = DropClipHeight * (1f - k * k);
                posX.AddKey(new Keyframe(t, 0f));
                posY.AddKey(new Keyframe(t, y));
                posZ.AddKey(new Keyframe(t, 0f));
            }

            AnimationUtility.SetEditorCurve(dropClip, EditorCurveBinding.FloatCurve(target, typeof(Transform), "m_LocalPosition.x"), posX);
            AnimationUtility.SetEditorCurve(dropClip, EditorCurveBinding.FloatCurve(target, typeof(Transform), "m_LocalPosition.y"), posY);
            AnimationUtility.SetEditorCurve(dropClip, EditorCurveBinding.FloatCurve(target, typeof(Transform), "m_LocalPosition.z"), posZ);
            AnimationUtility.SetAnimationEvents(dropClip, new[]
            {
                new AnimationEvent { time = DropClipTime, functionName = "OnDropImpact" },
            });
            AnimationClipSettings dropSettings = AnimationUtility.GetAnimationClipSettings(dropClip);
            dropSettings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(dropClip, dropSettings);
            AssetDatabase.CreateAsset(dropClip, dropClipPath);

            string dropControllerPath = AnimatorDir + "/PlatformDrop.controller";
            AssetDatabase.DeleteAsset(dropControllerPath);
            AnimatorController dropAnimator = AnimatorController.CreateAnimatorControllerAtPath(dropControllerPath);
            AnimatorStateMachine dropMachine = dropAnimator.layers[0].stateMachine;
            AnimatorState dropState = dropMachine.AddState("Drop");
            dropState.motion = dropClip;
            dropMachine.defaultState = dropState;
            EditorUtility.SetDirty(dropAnimator);
            dropController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(dropControllerPath);
        }

        // ------------------------------------------------------------ prefabs

        static SpriteRenderer AddSpriteRenderer(GameObject go, Sprite sprite, int sortingOrder, Color color)
        {
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        static GameObject AddSphere(GameObject parent, string name, Mesh sphereMesh, Material material, Vector3 localPosition, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = sphereMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        static GameObject SavePrefab(GameObject root, string path)
        {
            string full = Path.GetFullPath(path);
            if (File.Exists(full))
            {
                AssetDatabase.DeleteAsset(path);
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static GameObject BuildWaterSplashPrefab(Sprite ring, Material whiteMat, Mesh sphereMesh)
        {
            var root = new GameObject("WaterSplashEffect");
            root.AddComponent<WaterSplashEffect>();
            for (int i = 0; i < 3; i++)
            {
                GameObject ringGo = new GameObject("Ring" + i);
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localPosition = Vector3.zero;
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringGo.transform.localScale = Vector3.one * 0.01f;
                AddSpriteRenderer(ringGo, ring, 5, new Color(0.94f, 0.99f, 1f, 0.9f));
            }

            for (int i = 0; i < 14; i++)
            {
                AddSphere(root, "Drop" + i, sphereMesh, whiteMat, new Vector3(0f, 0.02f, 0f), Vector3.one * 0.06f);
            }

            return SavePrefab(root, PrefabDir + "/WaterSplashEffect.prefab");
        }

        static GameObject BuildCenterHitPrefab(Sprite glow, Sprite ring, Material goldMat, Mesh sphereMesh)
        {
            var root = new GameObject("CenterHitEffect");
            root.AddComponent<CenterHitEffect>();

            GameObject glowGo = new GameObject("CenterGlow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            glowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddSpriteRenderer(glowGo, glow, 38, Color.white);

            for (int i = 0; i < 3; i++)
            {
                GameObject ringGo = new GameObject("CenterRing" + i);
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.045f + 0.002f * i, 0f);
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                AddSpriteRenderer(ringGo, ring, 40, Color.white);
            }

            for (int i = 0; i < 26; i++)
            {
                GameObject spark = AddSphere(root, "Spark" + i, sphereMesh, goldMat, new Vector3(0f, 0.06f, 0f), Vector3.one * 0.1f);
                spark.SetActive(false);
            }

            return SavePrefab(root, PrefabDir + "/CenterHitEffect.prefab");
        }

        static GameObject BuildGoldLightPrefab(Sprite glow, Sprite ring, Sprite sparkle)
        {
            var root = new GameObject("GoldLightEffect");
            root.AddComponent<GoldLightEffect>();

            GameObject lightGo = new GameObject("GoldLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.75f, -0.1f);
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.78f, 0.28f);
            light.range = 3.4f;
            light.intensity = 0.75f;
            light.shadows = LightShadows.None;

            GameObject outer = new GameObject("GoldHaloOuter");
            outer.transform.SetParent(root.transform, false);
            outer.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            AddSpriteRenderer(outer, glow, 24, new Color(1f, 0.80f, 0.30f, 0.55f));

            GameObject inner = new GameObject("GoldHaloInner");
            inner.transform.SetParent(root.transform, false);
            inner.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            AddSpriteRenderer(inner, glow, 25, new Color(1f, 0.92f, 0.58f, 0.42f));

            for (int i = 0; i < 2; i++)
            {
                GameObject ripple = new GameObject("GoldRipple" + i);
                ripple.transform.SetParent(root.transform, false);
                ripple.transform.localPosition = new Vector3(0f, -0.12f, 0f);
                ripple.transform.localScale = Vector3.one * 0.01f;
                AddSpriteRenderer(ripple, ring, 26, new Color(1f, 0.82f, 0.36f, 1f));
            }

            for (int i = 0; i < 4; i++)
            {
                GameObject twinkle = new GameObject("GoldTwinkle" + i);
                twinkle.transform.SetParent(root.transform, false);
                twinkle.transform.localScale = Vector3.one * 0.001f;
                AddSpriteRenderer(twinkle, sparkle, 36, Color.white);
            }

            for (int i = 0; i < 12; i++)
            {
                GameObject particle = new GameObject("GoldSparkle" + i);
                particle.transform.SetParent(root.transform, false);
                particle.transform.localScale = Vector3.one * 0.001f;
                AddSpriteRenderer(particle, sparkle, 36, Color.white);
            }

            return SavePrefab(root, PrefabDir + "/GoldLightEffect.prefab");
        }

        static GameObject BuildSimplePrefab(string path, string rootName, Type componentType)
        {
            var root = new GameObject(rootName);
            root.AddComponent(componentType);
            return SavePrefab(root, path);
        }

        // ------------------------------------------------------------ library

        static void BuildLibrary(Sprite ring, Sprite glow, Sprite sparkle, Sprite softShadow,
            RuntimeAnimatorController blinkController, RuntimeAnimatorController dropController,
            GameObject waterSplashPrefab, GameObject centerHitPrefab, GameObject goldLightPrefab,
            GameObject riverBankPrefab, Material landEdgeMaterial, Material shoreTransitionMaterial, Material riverFlowMaterial,
            Material landFillMaterial, Material riverFillMaterial,
            Sprite haySeamless, Sprite grassSeamless, Sprite waterSeamless)
        {
            AssetLibrary library = AssetDatabase.LoadAssetAtPath<AssetLibrary>(LibraryAssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AssetLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
            }

            library.background = ImportStickerSprite("bg");
            library.title = ImportStickerSprite("title");
            library.start = ImportStickerSprite("start");
            library.sheepOpenEye = ImportStickerSprite("sheep_open_eye", true);
            library.sheepCloseEye = ImportStickerSprite("sheep_close_eye", true);
            library.river = ImportStickerSprite("river");
            library.landUp = ImportStickerSprite("land_up");
            library.landDown = ImportStickerSprite("land_down");
            library.stele = ImportStickerSprite("stele");
            library.fish = ImportStickerSprite("fish");

            var items = new List<Sprite>();
            for (int i = 1; i <= 8; i++)
            {
                if (!File.Exists(Path.GetFullPath(StickerDir + "/item/item_" + i + ".png")))
                {
                    break;
                }

                Sprite item = ImportStickerSprite("item/item_" + i);
                if (item == null)
                {
                    break;
                }

                items.Add(item);
            }

            library.items = items.ToArray();

            string pfDir = StickerDir + "/pf";
            var platformFiles = Directory.GetFiles(Path.GetFullPath(pfDir), "*.png")
                .Select(Path.GetFileNameWithoutExtension)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToList();
            var platforms = new List<Sprite>();
            foreach (string file in platformFiles)
            {
                Sprite sprite = ImportStickerSprite("pf/" + file);
                if (sprite != null)
                {
                    platforms.Add(sprite);
                }
            }

            library.platforms = platforms.ToArray();

            library.sheepBlinkController = blinkController;
            library.platformDropController = dropController;
            library.platformDropClipHeight = DropClipHeight;
            library.platformDropClipTime = DropClipTime;

            library.waterSplashPrefab = waterSplashPrefab;
            library.centerHitPrefab = centerHitPrefab;
            library.goldLightPrefab = goldLightPrefab;
            library.riverBankPrefab = riverBankPrefab;

            library.ringSprite = ring;
            library.glowSprite = glow;
            library.sparkleSprite = sparkle;
            library.softShadowSprite = softShadow;

            library.landEdgeMaterial = landEdgeMaterial;
            library.shoreTransitionMaterial = shoreTransitionMaterial;
            library.riverFlowMaterial = riverFlowMaterial;
            library.landFillMaterial = landFillMaterial;
            library.riverFillMaterial = riverFillMaterial;
            library.haySeamlessSprite = haySeamless;
            library.grassSeamlessSprite = grassSeamless;
            library.waterSeamlessSprite = waterSeamless;

            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectAssetBuilder] AssetLibrary built: items=" + library.items.Length + " platforms=" + library.platforms.Length);
        }

        // ------------------------------------------------------------ scenes

        static void BuildScene(string scenePath, bool hall)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RiverWater.DeepColor;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 120f;
            cameraGo.AddComponent<AudioListener>();
            cameraGo.transform.position = new Vector3(9f, 8f, -9f);
            cameraGo.transform.LookAt(new Vector3(0f, 0.2f, 0f));

            var managerGo = new GameObject("GameManager");
            var manager = managerGo.AddComponent<GameManager>();
            manager.hallMode = hall;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log("[ProjectAssetBuilder] Scene saved: " + scenePath + " hallMode=" + hall);
        }
    }
}
