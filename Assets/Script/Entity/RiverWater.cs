using UnityEngine;
using UnityEngine.Rendering;

namespace GoldJump
{
    /// <summary>
    /// 台子下方的河流水面：一块细分网格放在 groundY 高度，跟随相机视野中心移动（按网格间距对齐，避免波形抖动），
    /// 水浪起伏、波纹和白沫都在 RiverWater.shader 中按世界坐标计算，所以网格移动时水面本身不会跟着平移。
    /// </summary>
    public class RiverWater : MonoBehaviour
    {
        const float Size = 40f;
        const float CellSize = 0.5f;
        const string ShaderResourcePath = "Shaders/RiverWater";
        const string ShaderName = "GoldJump/RiverWater";

        /// <summary>河底颜色（淡蓝）：用作相机背景色，半透明水面叠在它上面形成河水的颜色；着色器缺失时也用它兜底。</summary>
        public static readonly Color DeepColor = new Color(0.47f, 0.74f, 0.88f, 1f);

        float surfaceY;

        public static RiverWater Create(float surfaceY)
        {
            var go = new GameObject("River");
            var river = go.AddComponent<RiverWater>();
            river.surfaceY = surfaceY;
            // 台子在首帧就会用到水位和波浪参数，创建时先写一次全局变量。
            PushImpacts();
            river.SetGlobals();
            river.Build();
            river.Follow();
            return river;
        }

        // ------------------------------------------------------------ 落水冲击波

        const int ImpactSlotCount = 4;
        static readonly int[] RiverImpactIds =
        {
            Shader.PropertyToID("_RiverImpact0"),
            Shader.PropertyToID("_RiverImpact1"),
            Shader.PropertyToID("_RiverImpact2"),
            Shader.PropertyToID("_RiverImpact3"),
        };
        static readonly Vector4[] impacts = new Vector4[ImpactSlotCount];
        static int impactCursor;

        /// <summary>
        /// 在河面 worldPosition 处触发一次落水冲击：局部水浪向外扩散并翻涌出白沫，约 2 秒后自然消散。
        /// 结果写入着色器全局变量，水面和台身水线（共用 RiverCommon.cginc）会一起起伏。
        /// </summary>
        public static void AddImpact(Vector3 worldPosition, float strength)
        {
            if (strength <= 0f)
            {
                return;
            }

            int slot = impactCursor;
            impactCursor = (impactCursor + 1) % ImpactSlotCount;
            impacts[slot] = new Vector4(worldPosition.x, worldPosition.z, Time.unscaledTime, strength);
            Shader.SetGlobalVector(RiverImpactIds[slot], impacts[slot]);
        }

        /// <summary>清空所有正在播放的落水冲击波（重开一局时调用）。</summary>
        public static void ClearImpacts()
        {
            impactCursor = 0;
            for (int i = 0; i < ImpactSlotCount; i++)
            {
                impacts[i] = Vector4.zero;
            }

            PushImpacts();
        }

        static void PushImpacts()
        {
            for (int i = 0; i < ImpactSlotCount; i++)
            {
                Shader.SetGlobalVector(RiverImpactIds[i], impacts[i]);
            }
        }

        void Build()
        {
            var filter = gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = BuildGrid();

            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CreateMaterial();
            // 半透明水面不参与阴影。
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Mesh BuildGrid()
        {
            int segments = Mathf.RoundToInt(Size / CellSize);
            int row = segments + 1;
            var vertices = new Vector3[row * row];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * segments * 6];
            float half = Size * 0.5f;

            for (int z = 0; z < row; z++)
            {
                for (int x = 0; x < row; x++)
                {
                    int i = z * row + x;
                    vertices[i] = new Vector3(x * CellSize - half, 0f, z * CellSize - half);
                    normals[i] = Vector3.up;
                    tangents[i] = new Vector4(1f, 0f, 0f, 1f);
                    uvs[i] = new Vector2((float)x / segments, (float)z / segments);
                }
            }

            int t = 0;
            for (int z = 0; z < segments; z++)
            {
                for (int x = 0; x < segments; x++)
                {
                    int i = z * row + x;
                    triangles[t++] = i;
                    triangles[t++] = i + row;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + 1;
                    triangles[t++] = i + row;
                    triangles[t++] = i + row + 1;
                }
            }

            var mesh = new Mesh { name = "RiverGrid" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            // 顶点在着色器里上下起伏，包围盒留出余量，避免被错误裁剪。
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(Size, 2f, Size));
            return mesh;
        }

        static Material CreateMaterial()
        {
            Shader shader = Resources.Load<Shader>(ShaderResourcePath);
            if (shader == null)
            {
                shader = Shader.Find(ShaderName);
            }

            if (shader != null)
            {
                return new Material(shader) { name = "RiverWater" };
            }

            Debug.LogWarning("[RiverWater] 找不到水面着色器 " + ShaderName + "，使用纯色兜底。");
            var fallback = new Material(Shader.Find("Standard")) { name = "RiverWater_Fallback" };
            fallback.color = DeepColor;
            if (fallback.HasProperty("_Glossiness"))
            {
                fallback.SetFloat("_Glossiness", 0.75f);
            }

            return fallback;
        }

        static readonly int RiverTimeId = Shader.PropertyToID("_RiverTime");
        static readonly int RiverLevelId = Shader.PropertyToID("_RiverLevel");
        static readonly int RiverFlowDirId = Shader.PropertyToID("_RiverFlowDir");
        static readonly int RiverWaveAmpId = Shader.PropertyToID("_RiverWaveAmp");
        static readonly int RiverWaveLengthId = Shader.PropertyToID("_RiverWaveLength");
        static readonly int RiverWaveSpeedId = Shader.PropertyToID("_RiverWaveSpeed");

        // 波浪参数：水面和台身水线共用（RiverCommon.cginc）。
        /// <summary>相机缺失时的兜底水流方向（世界 xz）：默认相机下的屏幕右方。</summary>
        static readonly Vector3 FallbackFlowDirection = new Vector3(0.7071f, 0f, 0.7071f);
        /// <summary>波浪幅度（平缓水面）。PlatformView 计算水线最低处时也会用到。</summary>
        public const float WaveAmplitude = 0.04f;
        const float WaveLength = 2.6f;
        const float WaveSpeed = 0.8f;

        /// <summary>水流方向：屏幕从左往右，即相机右方在水平面上的投影。</summary>
        static Vector3 FlowDirection()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 right = cam.transform.right;
                right.y = 0f;
                if (right.sqrMagnitude > 1e-4f)
                {
                    return right.normalized;
                }
            }

            return FallbackFlowDirection;
        }

        void SetGlobals()
        {
            Shader.SetGlobalFloat(RiverTimeId, Time.unscaledTime);
            Shader.SetGlobalFloat(RiverLevelId, surfaceY);
            Shader.SetGlobalVector(RiverFlowDirId, FlowDirection());
            Shader.SetGlobalFloat(RiverWaveAmpId, WaveAmplitude);
            Shader.SetGlobalFloat(RiverWaveLengthId, WaveLength);
            Shader.SetGlobalFloat(RiverWaveSpeedId, WaveSpeed);
            PushImpacts();
        }

        void LateUpdate()
        {
            SetGlobals();
            Follow();
        }

        /// <summary>把网格中心移到相机视线与水面的交点，并按网格间距对齐。</summary>
        void Follow()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 origin = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            Vector3 center = origin;
            if (forward.y < -0.01f)
            {
                float distance = (surfaceY - origin.y) / forward.y;
                center = origin + forward * distance;
            }

            float x = Mathf.Round(center.x / CellSize) * CellSize;
            float z = Mathf.Round(center.z / CellSize) * CellSize;
            transform.position = new Vector3(x, surfaceY, z);
        }
    }
}
