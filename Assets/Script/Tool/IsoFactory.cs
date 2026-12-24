using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldJump
{
    /// <summary>
    /// 2D 逻辑平面到 3D 等距世界的映射。
    /// 逻辑 +X（策划案的“向右”）投到屏幕右上，逻辑 +Y（“向上”）投到屏幕左上，
    /// 与《跳一跳》的平台方向表现一致；碰撞、生成仍然全部在二维逻辑坐标里计算。
    /// </summary>
    public static class IsoWorld
    {
        public static Vector3 ToWorld(Vector2 logical)
        {
            return new Vector3(-logical.y, 0f, logical.x);
        }

        public static Vector2 ToLogical(Vector3 world)
        {
            return new Vector2(world.z, -world.x);
        }

        public static Vector3 DirectionToWorld(Vector2 logicalDirection)
        {
            return new Vector3(-logicalDirection.y, 0f, logicalDirection.x);
        }

        /// <summary>
        /// 逻辑位置投影到地形屏幕画布（相机朝向的平面）上的竖直坐标（屏幕向上为正，1 = 100 设计像素）。
        /// 地形画布以关首河岸台（逻辑原点）为局部原点，因此返回值等于该点在地形画布局部坐标中的 Y。
        /// </summary>
        public static float ScreenUp(Vector2 logical)
        {
            Camera cam = Camera.main;
            Vector3 world = ToWorld(logical);
            if (cam != null)
            {
                return Vector3.Dot(world, cam.transform.up);
            }

            // 默认相机（cameraOffsetX = 9, Y = 8, Z = -9）下的屏幕向上分量：1/(2√2) × (x + y)。
            return 0.35355339f * (logical.x + logical.y);
        }
    }

    /// <summary>等距场景使用的纯色材质缓存，避免每块台子重复创建材质。</summary>
    public static class IsoMaterials
    {
        static Material top;
        static Material sideLight;
        static Material sideMid;
        static Material sideDark;
        static Material goldTop;
        static Material goldSide;
        static Material goldSideLight;
        static Material pawn;
        static Material pawnHighlight;
        static Material sheepWool;
        static Material sheepFace;
        static Material sheepHoof;
        static Material sheepEyeWhite;
        static Material sheepEye;
        static Material ground;
        static Material effectGold;
        static Material effectWhite;

        public static Material Top { get { return Get(ref top, "Iso_Top", new Color(0.965f, 0.965f, 0.955f)); } }
        public static Material SideLight { get { return Get(ref sideLight, "Iso_SideLight", new Color(0.885f, 0.885f, 0.888f)); } }
        public static Material SideMid { get { return Get(ref sideMid, "Iso_SideMid", new Color(0.745f, 0.745f, 0.752f)); } }
        public static Material SideDark { get { return Get(ref sideDark, "Iso_SideDark", new Color(0.60f, 0.60f, 0.615f)); } }
        public static Material GoldTop { get { return Get(ref goldTop, "Iso_GoldTop", new Color(1f, 0.87f, 0.42f), 0.32f, 0.25f, 0.12f); } }
        public static Material GoldSide { get { return Get(ref goldSide, "Iso_GoldSide", new Color(0.92f, 0.66f, 0.16f), 0.28f, 0.2f); } }
        public static Material GoldSideLight { get { return Get(ref goldSideLight, "Iso_GoldSideLight", new Color(1f, 0.78f, 0.28f), 0.28f, 0.2f); } }
        public static Material Pawn { get { return Get(ref pawn, "Iso_Pawn", new Color(0.16f, 0.14f, 0.24f), 0.38f); } }
        public static Material PawnHighlight { get { return Get(ref pawnHighlight, "Iso_PawnHighlight", new Color(0.28f, 0.25f, 0.38f), 0.4f); } }
        public static Material SheepWool { get { return Get(ref sheepWool, "Iso_SheepWool", new Color(0.97f, 0.96f, 0.93f), 0.05f); } }
        public static Material SheepFace { get { return Get(ref sheepFace, "Iso_SheepFace", new Color(0.24f, 0.20f, 0.20f), 0.2f); } }
        public static Material SheepHoof { get { return Get(ref sheepHoof, "Iso_SheepHoof", new Color(0.10f, 0.09f, 0.09f), 0.35f); } }
        public static Material SheepEyeWhite { get { return Get(ref sheepEyeWhite, "Iso_SheepEyeWhite", new Color(0.98f, 0.98f, 0.98f), 0.5f); } }
        public static Material SheepEye { get { return Get(ref sheepEye, "Iso_SheepEye", new Color(0.04f, 0.04f, 0.05f), 0.8f); } }

        static Material grass;

        /// <summary>小青草：不受光照、使用顶点颜色（根部深绿到叶尖嫩绿），开销很小。</summary>
        public static Material Grass
        {
            get
            {
                if (grass == null)
                {
                    grass = new Material(Shader.Find("Sprites/Default")) { name = "Iso_Grass" };
                }

                return grass;
            }
        }
        public static Material Ground { get { return Get(ref ground, "Iso_Ground", new Color(0.845f, 0.85f, 0.875f), 0.02f); } }
        public static Material EffectGold { get { return Get(ref effectGold, "Iso_EffectGold", new Color(1f, 0.82f, 0.3f), 0.25f, 0f, 0.7f); } }
        public static Material EffectWhite { get { return Get(ref effectWhite, "Iso_EffectWhite", new Color(1f, 1f, 1f), 0.05f, 0f, 0.3f); } }

        static Material platformSpriteUnder;
        static Material platformSpriteAbove;
        static bool platformSpriteMissing;

        /// <summary>水下部分渲染队列：在河面（Transparent-10）之前绘制，之后被半透明河面覆盖。</summary>
        public const int PlatformUnderwaterQueue = 2980;
        /// <summary>水上部分渲染队列：在河面之后绘制，不被河面覆盖。</summary>
        public const int PlatformAboveWaterQueue = 3000;

        /// <summary>台子水下部分材质（GoldJump/PlatformSprite，_Part=0）。着色器缺失时返回 null。</summary>
        public static Material PlatformSpriteUnder
        {
            get
            {
                EnsurePlatformSprite();
                return platformSpriteUnder;
            }
        }

        /// <summary>台子水上部分材质（GoldJump/PlatformSprite，_Part=1）。着色器缺失时返回 null。</summary>
        public static Material PlatformSpriteAbove
        {
            get
            {
                EnsurePlatformSprite();
                return platformSpriteAbove;
            }
        }

        static void EnsurePlatformSprite()
        {
            if ((platformSpriteUnder != null && platformSpriteAbove != null) || platformSpriteMissing)
            {
                return;
            }

            Shader shader = Resources.Load<Shader>("Shaders/PlatformSprite");
            if (shader == null)
            {
                shader = Shader.Find("GoldJump/PlatformSprite");
            }

            if (shader == null)
            {
                platformSpriteMissing = true;
                Debug.LogWarning("[Visual] 找不到台子着色器 GoldJump/PlatformSprite，台子将不显示水下效果。");
                return;
            }

            platformSpriteUnder = new Material(shader) { name = "PlatformSprite_Underwater" };
            platformSpriteUnder.SetFloat("_Part", 0f);
            platformSpriteUnder.renderQueue = PlatformUnderwaterQueue;

            platformSpriteAbove = new Material(shader) { name = "PlatformSprite_AboveWater" };
            platformSpriteAbove.SetFloat("_Part", 1f);
            platformSpriteAbove.renderQueue = PlatformAboveWaterQueue;
        }

        static Material Get(ref Material field, string name, Color color, float smoothness = 0.08f,
            float metallic = 0f, float emission = 0f)
        {
            // 用 Unity 的 == 判断，兼容“退出 Play 后对象已被销毁但静态引用还在”的情况。
            if (field == null)
            {
                field = Make(name, color, smoothness, metallic, emission);
            }

            return field;
        }

        static Material Make(string name, Color color, float smoothness = 0.08f, float metallic = 0f, float emission = 0f)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null)
            {
                shader = Shader.Find("Legacy Shaders/Diffuse");
            }

            var material = new Material(shader) { name = name };
            material.color = color;
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", smoothness);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }

            if (emission > 0f && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            return material;
        }
    }

    /// <summary>等距场景的几何体创建工具：台子层、棋子身体、地面。</summary>
    public static class IsoMesh
    {
        static readonly Dictionary<int, Mesh> PrismCache = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> TaperCache = new Dictionary<int, Mesh>();

        public static GameObject Cube(Transform parent, string name, Vector3 topCenter, float size, float height, Material material)
        {
            Vector3 scale = new Vector3(size, height, size);
            return Primitive(PrimitiveType.Cube, parent, name,
                topCenter + new Vector3(0f, -height * 0.5f, 0f), scale, material);
        }

        public static GameObject Cylinder(Transform parent, string name, Vector3 topCenter, float diameter, float height, Material material)
        {
            // Unity Cylinder 原始高度为 2，直径 1。
            Vector3 scale = new Vector3(diameter, height * 0.5f, diameter);
            return Primitive(PrimitiveType.Cylinder, parent, name,
                topCenter + new Vector3(0f, -height * 0.5f, 0f), scale, material);
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 localPosition, float diameter, Material material)
        {
            return Primitive(PrimitiveType.Sphere, parent, name, localPosition, Vector3.one * diameter, material);
        }

        /// <summary>椭球：size 为三个轴向的直径，rotation 为本地旋转。</summary>
        public static GameObject Ellipsoid(Transform parent, string name, Vector3 localPosition, Vector3 size,
            Quaternion rotation, Material material)
        {
            GameObject go = Primitive(PrimitiveType.Sphere, parent, name, localPosition, size, material);
            go.transform.localRotation = rotation;
            return go;
        }

        public static GameObject Prism(Transform parent, string name, Vector3 topCenter, float width, float height, Material material)
        {
            Mesh mesh = GetPrism(width, height);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = topCenter;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        public static GameObject TaperedCylinder(Transform parent, string name, Vector3 bottomCenter,
            float bottomRadius, float topRadius, float height, Material material)
        {
            Mesh mesh = GetTaperedCylinder(bottomRadius, topRadius, height);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottomCenter;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.Destroy(collider);
            }

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            return go;
        }

        static Mesh GetPrism(float width, float height)
        {
            int key = Mathf.RoundToInt(width * 1000f) * 10000 + Mathf.RoundToInt(height * 1000f);
            Mesh mesh;
            if (PrismCache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }

            float h = width * 0.5f;
            float r = width / Mathf.Sqrt(3f);
            // 与 PlatformShape 中三角形判定一致：逻辑顶点 (-h, r/2)、(h, r/2)、(0, -r)。
            Vector3 t0 = new Vector3(-r * 0.5f, 0f, -h);
            Vector3 t1 = new Vector3(-r * 0.5f, 0f, h);
            Vector3 t2 = new Vector3(r, 0f, 0f);
            Vector3 b0 = t0 + Vector3.down * height;
            Vector3 b1 = t1 + Vector3.down * height;
            Vector3 b2 = t2 + Vector3.down * height;

            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            AddTriangle(vertices, triangles, t0, t2, t1); // 顶面朝上
            AddTriangle(vertices, triangles, b0, b1, b2); // 底面朝下
            AddSide(vertices, triangles, t0, t1, b1, b0);
            AddSide(vertices, triangles, t1, t2, b2, b1);
            AddSide(vertices, triangles, t2, t0, b0, b2);

            mesh = new Mesh { name = "Iso_Prism" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            PrismCache[key] = mesh;
            return mesh;
        }

        static Mesh GetTaperedCylinder(float bottomRadius, float topRadius, float height)
        {
            int key = Mathf.RoundToInt(bottomRadius * 10000f) * 100000
                      + Mathf.RoundToInt(topRadius * 10000f) * 10
                      + Mathf.RoundToInt(height * 1000f);
            Mesh mesh;
            if (TaperCache.TryGetValue(key, out mesh) && mesh != null)
            {
                return mesh;
            }

            const int segments = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * 2f * i / segments;
                float a1 = Mathf.PI * 2f * (i + 1) / segments;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);

                AddSide(vertices, triangles, b0, b1, t1, t0);
                AddTriangle(vertices, triangles, new Vector3(0f, height, 0f), t0, t1);
                AddTriangle(vertices, triangles, Vector3.zero, b1, b0);
            }

            mesh = new Mesh { name = "Iso_TaperedCylinder" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            TaperCache[key] = mesh;
            return mesh;
        }

        static void AddTriangle(List<Vector3> vertices, List<int> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            int index = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
        }

        static void AddSide(List<Vector3> vertices, List<int> triangles, Vector3 bottomA, Vector3 bottomB,
            Vector3 topB, Vector3 topA)
        {
            AddTriangle(vertices, triangles, bottomA, bottomB, topB);
            AddTriangle(vertices, triangles, bottomA, topB, topA);
        }
    }
}
