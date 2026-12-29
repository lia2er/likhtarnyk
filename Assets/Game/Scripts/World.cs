using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Likhtarnyk
{
    /// <summary>Один зі світів: генерується із зерна, малюється великими шматками, перешкоди — кола.</summary>
    public sealed class World
    {
        public const float Radius = 42f;
        const float ChunkSize = 16f;
        const float CellSize = 4f;
        const int Cells = 32;

        struct Obstacle { public Vector2 center; public float radius; }
        struct Zone { public Vector2 center; public float radius; }

        readonly Transform root;
        readonly Art art;
        readonly BiomeArt look;
        readonly BiomeDef def;
        readonly List<Zone> zones = new List<Zone>();
        readonly System.Random random;
        readonly List<Obstacle> obstacles = new List<Obstacle>();
        readonly List<int>[] grid = new List<int>[Cells * Cells];
        readonly Dictionary<Vector2Int, List<CombineInstance>> chunks = new Dictionary<Vector2Int, List<CombineInstance>>();
        readonly List<Mesh> ownedMeshes = new List<Mesh>();

        public readonly List<Vector3> BeaconSpots = new List<Vector3>();
        public BiomeId Biome => def.id;
        public Vector3 GateSpot { get; private set; }

        public World(Art art, Transform parent, int seed, BiomeId biome, bool withGate)
        {
            this.art = art;
            def = Biomes.Of(biome);
            look = art.biomes[(int)biome];
            random = new System.Random(seed);
            root = new GameObject("World").transform;
            root.SetParent(parent, false);
            for (int i = 0; i < grid.Length; i++) grid[i] = new List<int>();

            PlaceBeacons();
            if (withGate) PlaceGate();
            PlaceHazards();
            Scatter(look.trees, biome == BiomeId.Forest ? 95 : 78, 0.5f, 5.5f, 3.4f, 0.85f, 1.3f);
            Scatter(look.rocks, 34, 0.85f, 6f, 3f, 0.7f, 1.35f);
            Scatter(look.stumps, 18, 0.5f, 5f, 3f, 0.8f, 1.2f);
            Scatter(new[] { look.landmark }, 5, 0.7f, 12f, 6f, 1f, 1.25f);
            PlantEdge();
            Decorate(look.grass, biome == BiomeId.Forest ? 2300 : biome == BiomeId.Swamp ? 1900 : 1100, 0.7f, 1.5f, 1.5f);
            Decorate(look.bushes, 130, 0.7f, 1.3f, 4f);
            Decorate(look.flowers, biome == BiomeId.Ashes ? 170 : 320, 0.8f, 1.4f, 2f);
            BuildChunks();
            BuildGround();
            IndexObstacles();
        }

        public void Destroy()
        {
            foreach (var mesh in ownedMeshes) Object.Destroy(mesh);
            Object.Destroy(root.gameObject);
        }

        /// <summary>Виштовхує коло з перешкод і не випускає за межі галявини.</summary>
        public Vector3 Resolve(Vector3 position, float radius)
        {
            var p = new Vector2(position.x, position.z);
            foreach (int index in grid[CellIndex(p)])
            {
                var obstacle = obstacles[index];
                var away = p - obstacle.center;
                float min = obstacle.radius + radius;
                float distance = away.magnitude;
                if (distance >= min) continue;
                p = obstacle.center + (distance > 0.001f ? away / distance : Vector2.right) * min;
            }
            return ClampToGlade(new Vector3(p.x, 0f, p.y), radius);
        }

        public static Vector3 ClampToGlade(Vector3 position, float margin)
        {
            position.y = 0f;
            return Vector3.ClampMagnitude(position, Radius - margin);
        }

        public bool IsFree(Vector3 position, float radius)
        {
            if (position.magnitude > Radius - radius) return false;
            return (Resolve(position, radius) - position).sqrMagnitude < 0.0001f;
        }

        void PlaceBeacons()
        {
            const int count = 6;
            float start = (float)random.NextDouble() * Mathf.PI * 2f;
            for (int i = 0; i < count; i++)
            {
                float angle = start + i * Mathf.PI * 2f / count + Range(-0.25f, 0.25f);
                float distance = i % 2 == 0 ? Range(15f, 20f) : Range(27f, 34f);
                BeaconSpots.Add(new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance));
            }
            foreach (var spot in BeaconSpots) obstacles.Add(new Obstacle { center = new Vector2(spot.x, spot.z), radius = 0.4f });
        }

        /// <summary>Брама стоїть удалині, посередині між двома ліхтарями.</summary>
        void PlaceGate()
        {
            for (int i = 0; i < 80; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(23f, 31f);
                if (!HasSpace(point, i < 60 ? 7f : 3f)) continue;
                GateSpot = new Vector3(point.x, 0f, point.y);
                break;
            }
            // Навколо брами нічого не росте, але крізь неї можна пройти.
            obstacles.Add(new Obstacle { center = new Vector2(GateSpot.x, GateSpot.z), radius = -1.6f });
        }

        void PlaceHazards()
        {
            for (int placed = 0, tries = 0; placed < def.hazardCount && tries < 900; tries++)
            {
                var point = RandomInGlade(Radius - 4f);
                float radius = Range(1.7f, 3.4f);
                if (point.magnitude < 8f + radius || InMenuView(point) || !HasSpace(point, radius + 1.6f) || TouchesZone(point, radius + 1.2f)) continue;
                zones.Add(new Zone { center = point, radius = radius });
                var renderer = AddRenderer(def.hazard.ToString(), look.hazards[random.Next(look.hazards.Length)], look.hazard, new Vector3(point.x, 0.015f + placed * 0.0008f, point.y), Vector3.one * (radius * 1.08f));
                renderer.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                placed++;
            }
        }

        bool TouchesZone(Vector2 point, float margin)
        {
            foreach (var zone in zones)
                if ((zone.center - point).sqrMagnitude < (zone.radius + margin) * (zone.radius + margin)) return true;
            return false;
        }

        /// <summary>На чому стоїть істота в цій точці.</summary>
        public HazardKind HazardAt(Vector3 position)
        {
            var point = new Vector2(position.x, position.z);
            foreach (var zone in zones)
                if ((zone.center - point).sqrMagnitude < zone.radius * zone.radius * 0.85f) return def.hazard;
            return HazardKind.None;
        }

        void Scatter(Mesh[] meshes, int count, float radius, float clearCenter, float spacing, float minScale, float maxScale)
        {
            for (int placed = 0, tries = 0; placed < count && tries < count * 30; tries++)
            {
                var point = RandomInGlade(Radius - 2f);
                float scale = Range(minScale, maxScale);
                if (point.magnitude < clearCenter || !HasSpace(point, spacing) || InMenuView(point) || TouchesZone(point, 0.7f)) continue;
                AddMesh(Pick(meshes), point, scale);
                obstacles.Add(new Obstacle { center = point, radius = radius * scale });
                placed++;
            }
        }

        /// <summary>Непрохідна стіна дерев за межами галявини.</summary>
        void PlantEdge()
        {
            for (int i = 0; i < 620; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = Radius + 1.2f + Mathf.Pow((float)random.NextDouble(), 0.8f) * 20f;
                AddMesh(Pick(look.trees), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance, Range(1f, 1.7f));
            }
        }

        void Decorate(Mesh[] meshes, int count, float minScale, float maxScale, float clearCenter)
        {
            for (int i = 0; i < count; i++)
            {
                var point = RandomInGlade(Radius + 3f);
                if (point.magnitude < clearCenter || InMenuView(point) || TouchesZone(point, 0.05f)) continue;
                AddMesh(Pick(meshes), point, Range(minScale, maxScale));
            }
        }

        /// <summary>Коридор між камерою меню та героєм: там нічого не росте, щоб його було видно.</summary>
        static bool InMenuView(Vector2 point) =>
            point.y < -2.4f && point.y > -10.5f && Mathf.Abs(point.x) < (point.y < -4f ? 6.5f : 2.6f);

        bool HasSpace(Vector2 point, float spacing)
        {
            foreach (var obstacle in obstacles)
            {
                float reach = spacing + Mathf.Abs(obstacle.radius);
                if ((obstacle.center - point).sqrMagnitude < reach * reach) return false;
            }
            return true;
        }

        void AddMesh(Mesh mesh, Vector2 point, float scale)
        {
            var key = new Vector2Int(Mathf.FloorToInt(point.x / ChunkSize), Mathf.FloorToInt(point.y / ChunkSize));
            if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<CombineInstance>();
            var rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            list.Add(new CombineInstance
            {
                mesh = mesh,
                transform = Matrix4x4.TRS(new Vector3(point.x, 0f, point.y), rotation, Vector3.one * scale)
            });
        }

        void BuildChunks()
        {
            foreach (var pair in chunks)
            {
                var mesh = new Mesh { name = "Chunk", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(pair.Value.ToArray(), true, true);
                ownedMeshes.Add(mesh);
                AddRenderer("Chunk " + pair.Key, mesh, art.palette, Vector3.zero, Vector3.one);
            }
        }

        void BuildGround()
        {
            const float size = 160f;
            var mesh = new Mesh
            {
                name = "Ground",
                vertices = new[] { new Vector3(-size, 0, -size), new Vector3(-size, 0, size), new Vector3(size, 0, size), new Vector3(size, 0, -size) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            ownedMeshes.Add(mesh);
            AddRenderer("Ground", mesh, look.ground, Vector3.zero, Vector3.one).shadowCastingMode = ShadowCastingMode.Off;
        }

        MeshRenderer AddRenderer(string name, Mesh mesh, Material material, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        void IndexObstacles()
        {
            const float reach = 2.4f; // найбільший радіус істоти
            for (int i = 0; i < obstacles.Count; i++)
            {
                var o = obstacles[i];
                if (o.radius < 0f) continue; // від'ємний радіус — лише вільне місце
                int x0 = Cell(o.center.x - o.radius - reach), x1 = Cell(o.center.x + o.radius + reach);
                int y0 = Cell(o.center.y - o.radius - reach), y1 = Cell(o.center.y + o.radius + reach);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++) grid[y * Cells + x].Add(i);
            }
        }

        static int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt(v / CellSize) + Cells / 2, 0, Cells - 1);
        static int CellIndex(Vector2 p) => Cell(p.y) * Cells + Cell(p.x);

        Vector2 RandomInGlade(float radius)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (Mathf.Sqrt((float)random.NextDouble()) * radius);
        }

        float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();
        Mesh Pick(Mesh[] meshes) => meshes[random.Next(meshes.Length)];
    }
}
