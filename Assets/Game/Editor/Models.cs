using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Усі моделі гри. Природа — сітки, персонажі та предмети — префаби.</summary>
    public sealed partial class Models
    {
        public const int HeroLayer = 6;
        public const int EnemyLayer = 7;
        public const uint WorldLight = 1, HeroLight = 2, AllLights = WorldLight | HeroLight;

        readonly Art art;
        readonly string folder;

        public Models(Art art, string folder)
        {
            this.art = art;
            this.folder = folder;
            Directory.CreateDirectory(folder);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public void BuildAll()
        {
            BuildShapes();
            art.biomes = new[] { Forest(), SwampWorld(), FrostWorld(), AshesWorld() };
            art.heroes = new[] { Lamplighter(), Cossack(), Molfar() };
            art.enemies = new[] { Shadow(), Bat(), Upyr(), Swamp(), Wolf("Wolf", 1f, false), Wolf("Wolf King", 1.95f, true), Mara(), Viy(),
                Leech(), Drowned(), Frostling(), SnowWisp(), Imp(), Ashling(), Witch(), Vodianyk(), Khuha(), Zmii(), Moth() };
            BuildProps();
            BuildGate();
            BuildTavern();
            art.villagers = new[] { Villager("Villager Woman", 0), Villager("Villager Man", 1), Villager("Villager Child", 2) };
            BuildProjectiles();
            BuildPickups();
        }

        // ---------- Основа ----------

        Mesh SaveMesh(Mesh mesh)
        {
            AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}.asset");
            return mesh;
        }

        Mesh Shape(string name, Action<MeshKit> build)
        {
            var kit = new MeshKit();
            build(kit);
            return SaveMesh(kit.Build(name));
        }

        sealed class Model
        {
            public GameObject root;
            public Transform visual;
        }

        Model NewModel(string name)
        {
            var root = new GameObject(name);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            return new Model { root = root, visual = visual };
        }

        GameObject Part(Model model, string name, Vector3 pivot, Action<MeshKit> build, bool shadows = true, Vector3 euler = default) =>
            Part(model.visual, model.root.name, name, pivot, build, shadows, euler);

        GameObject Part(Transform parent, string owner, string name, Vector3 pivot, Action<MeshKit> build, bool shadows = true, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pivot;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = Shape($"{owner} {name}", build);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.palette;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static void SetLayer(GameObject root, int layer)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
        }

        GameObject SaveEnemy(GameObject root)
        {
            SetLayer(root, EnemyLayer);
            return Save(root);
        }

        GameObject Save(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Light AddLight(Transform parent, Vector3 position, Color color, float intensity, float range, bool shadows, uint layers = AllLights)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.85f;
            light.gameObject.AddComponent<UniversalAdditionalLightData>().renderingLayers = layers;
            return light;
        }

        void BuildShapes()
        {
            art.disc = SaveMesh(MeshKit.Flat("Disc", 48, 0f, 360f, 0f, 1f, 0.55f, 1f));
            art.ring = SaveMesh(MeshKit.Flat("Ring", 64, 0f, 360f, 0.8f, 1f, 0f, 1f));
            art.sector = SaveMesh(MeshKit.Flat("Sector", 20, -24f, 24f, 0f, 1f, 1f, 0.6f));
            art.crescent = SaveMesh(MeshKit.Flat("Crescent", 24, -76f, 76f, 0.35f, 1f, 0f, 1f, true));
            art.arrow = SaveMesh(MeshKit.Strip("Arrow", 2f, 0.36f));
            art.gem = Shape("Gem", k => k.Gem(Vector3.zero, Vector3.one, Pal.White));
        }

        // ---------- Ліс ----------

        BiomeArt Forest()
        {
            var look = new BiomeArt();
            look.trees = new[]
            {
                Spruce("Spruce A", 3.6f, 1.25f, 4, 1), Spruce("Spruce B", 4.3f, 1.35f, 5, 2), Spruce("Spruce C", 2.9f, 1.1f, 3, 3),
                Oak("Oak", 5), Birch("Birch", 7), DeadTree("Dead Tree", 11)
            };
            look.rocks = new[] { Rock("Rock A", 21, V(0.8f, 0.6f, 0.7f)), Rock("Rock B", 22, V(0.65f, 0.85f, 0.6f)), Rock("Rock C", 23, V(1f, 0.45f, 0.75f)) };
            look.stumps = new[]
            {
                Shape("Stump A", k => k.Cone(V(0, -0.1f, 0), 0.5f, 0.36f, 0.55f, 8, Pal.Trunk, Pal.WoodLight)
                    .Tube(V(0.3f, 0f, 0.1f), V(0.75f, -0.05f, 0.25f), 0.14f, 0.05f, 5, Pal.Trunk).Tube(V(-0.25f, 0f, 0.2f), V(-0.6f, -0.05f, 0.5f), 0.14f, 0.05f, 5, Pal.Trunk)
                    .Cone(V(0.42f, 0.0f, -0.35f), 0.05f, 0.05f, 0.18f, 5, Pal.Linen).Cone(V(0.42f, 0.17f, -0.35f), 0.15f, 0.02f, 0.12f, 6, Pal.Mushroom)),
                Shape("Stump B", k => k.Cone(V(0, -0.1f, 0), 0.42f, 0.34f, 0.4f, 7, Pal.TrunkDark, Pal.WoodLight)
                    .Ball(V(-0.25f, 0.25f, 0.2f), V(0.2f, 0.1f, 0.2f), 0, Pal.Moss, 0.2f, 3))
            };
            look.bushes = new[]
            {
                Shape("Bush A", k => k.Ball(V(0, 0.25f, 0), V(0.5f, 0.38f, 0.5f), 1, Pal.Leaf1, 0.12f, 4, Pal.Leaf2).Ball(V(0.42f, 0.18f, 0.15f), V(0.34f, 0.28f, 0.34f), 1, Pal.Leaf1, 0.12f, 5, Pal.Leaf2)),
                Shape("Bush B", k =>
                {
                    k.Ball(V(0, 0.22f, 0), V(0.42f, 0.36f, 0.42f), 1, Pal.LeafDark, 0.12f, 6, Pal.Leaf1);
                    for (int i = 0; i < 7; i++) k.Ball(Quaternion.Euler(-35f, i * 51f, 0f) * V(0, 0, 0.42f) + V(0, 0.2f, 0), Vector3.one * 0.055f, 0, Pal.FlowerRed);
                }),
                Shape("Fern", k =>
                {
                    for (int i = 0; i < 7; i++)
                    {
                        k.At(Vector3.zero, V(0f, i * 51f, 0f));
                        k.Sheet(Pal.Leaf3, V(0f, 0f, 0f), V(0.13f, 0.3f, 0.3f), V(0f, 0.32f, 0.75f), V(-0.13f, 0.3f, 0.3f));
                    }
                })
            };
            look.grass = new[] { Grass("Grass A", 31, Pal.Grass1), Grass("Grass B", 32, Pal.Grass2), Grass("Grass C", 33, Pal.Grass3) };
            look.flowers = new[] { Flower("Flower Blue", Pal.FlowerBlue), Flower("Flower White", Pal.FlowerWhite), Flower("Flower Red", Pal.FlowerRed) };
            look.landmark = Shape("Idol", k => k
                .Cone(V(0, -0.1f, 0), 0.42f, 0.36f, 2.1f, 8, Pal.Wood, Pal.WoodLight)
                .Cone(V(0, 2f, 0), 0.5f, 0.12f, 0.5f, 8, Pal.TrunkDark)
                .Box(V(0, 1.55f, 0.36f), V(0.12f, 0.4f, 0.16f), Pal.WoodLight)
                .Box(V(0, 1.78f, 0.36f), V(0.52f, 0.1f, 0.14f), Pal.TrunkDark)
                .Box(V(0, 1.18f, 0.36f), V(0.32f, 0.09f, 0.12f), Pal.TrunkDark)
                .Gem(V(0.15f, 1.62f, 0.37f), Vector3.one * 0.12f, Pal.GlowYellow).Gem(V(-0.15f, 1.62f, 0.37f), Vector3.one * 0.12f, Pal.GlowYellow)
                .Box(V(0, 0.75f, 0), V(0.86f, 0.1f, 0.86f), Pal.DarkRed)
                .Ball(V(0.3f, 0.05f, 0.35f), V(0.35f, 0.18f, 0.3f), 0, Pal.Stone, 0.2f, 8).Ball(V(-0.4f, 0.05f, 0.1f), V(0.3f, 0.2f, 0.35f), 0, Pal.StoneDark, 0.2f, 9));
            return look;
        }

        Mesh Spruce(string name, float height, float width, int layers, int seed) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            k.Cone(V(0, -0.2f, 0), 0.2f, 0.12f, 1.1f, 6, Pal.Trunk);
            for (int i = 0; i < layers; i++)
            {
                float t = (float)i / layers;
                float y = 0.65f + t * (height - 0.9f);
                float r = Mathf.Lerp(width, width * 0.38f, t);
                k.At(V(0f, y, 0f), V((float)random.NextDouble() * 6f - 3f, (float)random.NextDouble() * 90f, 0f));
                k.Cone(Vector3.zero, r, 0.02f, height / layers * 1.25f, 7, i % 2 == 0 ? Pal.Leaf1 : Pal.Leaf2, Pal.LeafDark);
            }
            k.Reset();
        });

        Mesh Oak(string name, int seed) => Shape(name, k => k
            .Cone(V(0, -0.2f, 0), 0.34f, 0.2f, 1.7f, 7, Pal.TrunkDark)
            .Tube(V(0, 1.2f, 0), V(0.7f, 1.9f, 0.2f), 0.13f, 0.07f, 5, Pal.TrunkDark).Tube(V(0, 1.1f, 0), V(-0.6f, 1.8f, -0.3f), 0.13f, 0.07f, 5, Pal.TrunkDark)
            .Ball(V(0, 2.45f, 0), V(1f, 0.85f, 1f), 1, Pal.Leaf1, 0.13f, seed, Pal.Leaf3)
            .Ball(V(0.75f, 2.05f, 0.25f), V(0.62f, 0.55f, 0.62f), 1, Pal.LeafDark, 0.13f, seed + 1, Pal.Leaf2)
            .Ball(V(-0.7f, 2.0f, -0.3f), V(0.66f, 0.55f, 0.66f), 1, Pal.LeafDark, 0.13f, seed + 2, Pal.Leaf2));

        Mesh Birch(string name, int seed) => Shape(name, k =>
        {
            k.Cone(V(0, -0.2f, 0), 0.16f, 0.09f, 2.9f, 6, Pal.Birch);
            for (int i = 0; i < 6; i++) k.Box(Quaternion.Euler(0f, i * 77f, 0f) * V(0, 0.4f + i * 0.33f, 0.13f - i * 0.009f), V(0.13f, 0.05f, 0.05f), Pal.Black, V(0f, i * 77f, 0f));
            k.Ball(V(0.1f, 2.75f, 0), V(0.62f, 0.85f, 0.62f), 1, Pal.LeafOlive, 0.13f, seed, Pal.Leaf3)
                .Ball(V(-0.35f, 2.2f, 0.2f), V(0.42f, 0.5f, 0.42f), 1, Pal.Leaf2, 0.13f, seed + 1, Pal.LeafOlive);
        });

        Mesh DeadTree(string name, int seed) => Shape(name, k =>
        {
            k.Cone(V(0, -0.2f, 0), 0.28f, 0.12f, 2.3f, 6, Pal.TrunkDark);
            var random = new System.Random(seed);
            for (int i = 0; i < 6; i++)
            {
                var direction = Quaternion.Euler(-35f - (float)random.NextDouble() * 25f, i * 67f, 0f) * Vector3.forward;
                var from = V(0, 0.9f + i * 0.22f, 0);
                var middle = from + direction * 0.6f;
                k.Tube(from, middle, 0.08f, 0.05f, 4, Pal.TrunkDark);
                k.Tube(middle, middle + (direction + Vector3.up * 0.8f).normalized * 0.45f, 0.05f, 0.01f, 4, Pal.TrunkDark);
            }
        });

        Mesh Rock(string name, int seed, Vector3 size) => Shape(name, k => k
            .Ball(V(0, size.y * 0.4f, 0), size, 1, Pal.Stone, 0.14f, seed, seed % 2 == 0 ? Pal.Moss : Pal.StoneLight)
            .Ball(V(size.x * 0.8f, 0.1f, 0.3f), size * 0.4f, 0, Pal.StoneDark, 0.2f, seed + 5));

        Mesh Grass(string name, int seed, Pal pal) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            for (int i = 0; i < 7; i++)
            {
                float angle = (float)random.NextDouble() * 360f, distance = (float)random.NextDouble() * 0.25f, lean = 8f + (float)random.NextDouble() * 22f;
                var at = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                var tip = at + Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(lean, 0f, 0f) * Vector3.up * (0.22f + (float)random.NextDouble() * 0.22f);
                k.Tube(at, tip, 0.035f, 0.002f, 3, pal);
            }
        });

        Mesh Flower(string name, Pal pal) => Shape(name, k =>
        {
            for (int f = 0; f < 3; f++)
            {
                var at = Quaternion.Euler(0f, f * 125f, 0f) * V(0f, 0f, 0.12f + f * 0.05f);
                float height = 0.24f + f * 0.07f;
                k.Tube(at, at + V(0.02f, height, 0f), 0.014f, 0.01f, 3, Pal.Grass2);
                for (int i = 0; i < 5; i++)
                    k.Gem(at + V(0.02f, height, 0f) + Quaternion.Euler(0f, i * 72f, 0f) * V(0f, 0f, 0.055f), V(0.06f, 0.03f, 0.08f), pal);
                k.Ball(at + V(0.02f, height + 0.015f, 0f), Vector3.one * 0.028f, 0, Pal.Straw);
            }
        });

        // ---------- Герої ----------

        static readonly Color LanternColor = new Color(1f, 0.67f, 0.38f);

        GameObject FinishHero(Model model)
        {
            // Власне світло героя не повинне відкидати його велетенську тінь.
            foreach (var renderer in model.root.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.renderingLayerMask = HeroLight;
            }
            AddLight(model.root.transform, V(0.2f, 4.4f, 0.2f), LanternColor, 46f, 18f, true, WorldLight);
            AddLight(model.root.transform, V(0.3f, 2.5f, 1.4f), LanternColor, 3.6f, 6f, false, HeroLight);
            SetLayer(model.root, HeroLayer);
            return Save(model.root);
        }

        static void Face(MeshKit k, float y, float z)
        {
            k.Box(V(0.075f, y + 0.03f, z), V(0.035f, 0.055f, 0.03f), Pal.Black).Box(V(-0.075f, y + 0.03f, z), V(0.035f, 0.055f, 0.03f), Pal.Black);
            k.Box(V(0f, y - 0.02f, z + 0.03f), V(0.05f, 0.07f, 0.07f), Pal.SkinDark);
        }

        static void LanternShape(MeshKit k, Vector3 at, float s)
        {
            k.Cone(at + V(0, -0.19f, 0) * s, 0.1f * s, 0.1f * s, 0.03f * s, 6, Pal.Iron);
            k.Cone(at + V(0, -0.15f, 0) * s, 0.075f * s, 0.075f * s, 0.2f * s, 6, Pal.GlowCore);
            for (int i = 0; i < 3; i++) k.Box(at + V(0, -0.05f, 0) * s + Quaternion.Euler(0, i * 120f, 0) * V(0, 0, 0.09f) * s, V(0.02f, 0.22f, 0.02f) * s, Pal.Iron);
            k.Cone(at + V(0, 0.05f, 0) * s, 0.13f * s, 0.02f * s, 0.1f * s, 6, Pal.Iron);
        }

        GameObject Lamplighter()
        {
            var m = NewModel("Lamplighter");
            Part(m, "Body", V(0, 0.28f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.34f, 0.17f, 0.68f, 9, Pal.DarkBlue);
                k.Cone(V(0, 0.2f, 0), 0.3f, 0.275f, 0.09f, 9, Pal.Brown);
                k.Box(V(0, 0.24f, 0.28f), V(0.09f, 0.08f, 0.04f), Pal.Gold);
                k.Cone(V(0, 0.6f, 0), 0.22f, 0.17f, 0.12f, 8, Pal.Red);
                k.Box(V(0.1f, 0.5f, 0.2f), V(0.09f, 0.3f, 0.04f), Pal.Red, V(-12f, 0f, 8f));
                k.Ball(V(0, 0.86f, 0), V(0.19f, 0.2f, 0.19f), 1, Pal.Skin);
                Face(k, 0.86f, 0.17f);
                k.Box(V(0.05f, 0.79f, 0.19f), V(0.1f, 0.035f, 0.05f), Pal.Hair, V(0, 0, -14f)).Box(V(-0.05f, 0.79f, 0.19f), V(0.1f, 0.035f, 0.05f), Pal.Hair, V(0, 0, 14f));
                k.At(V(0, 0.96f, -0.01f), V(-6f, 0f, 0f));
                k.Cone(Vector3.zero, 0.4f, 0.38f, 0.035f, 10, Pal.Straw).Cone(V(0, 0.02f, 0), 0.215f, 0.17f, 0.17f, 9, Pal.Straw).Cone(V(0, 0.03f, 0), 0.225f, 0.215f, 0.05f, 9, Pal.Red);
                k.Reset();
            });
            Legs(m, Pal.DarkBrown, Pal.Brown, 0.065f);
            Part(m, "ArmL", V(-0.21f, 0.86f, 0), k => k.Tube(Vector3.zero, V(-0.13f, -0.34f, 0.04f), 0.075f, 0.06f, 6, Pal.DarkBlue).Ball(V(-0.14f, -0.38f, 0.05f), Vector3.one * 0.06f, 0, Pal.Skin));
            Part(m, "ArmR", V(0.21f, 0.86f, 0), k =>
            {
                k.Tube(Vector3.zero, V(0.16f, -0.12f, 0.24f), 0.075f, 0.06f, 6, Pal.DarkBlue).Ball(V(0.17f, -0.12f, 0.27f), Vector3.one * 0.06f, 0, Pal.Skin);
                k.Tube(V(0.17f, -0.82f, 0.29f), V(0.19f, 0.78f, 0.29f), 0.024f, 0.02f, 5, Pal.Wood);
                k.Tube(V(0.19f, 0.76f, 0.29f), V(0.19f, 0.82f, 0.56f), 0.02f, 0.016f, 5, Pal.Wood);
                k.Tube(V(0.19f, 0.82f, 0.55f), V(0.19f, 0.68f, 0.55f), 0.008f, 0.008f, 4, Pal.Iron);
                LanternShape(k, V(0.19f, 0.56f, 0.55f), 1.25f);
            });
            return FinishHero(m);
        }

        void Legs(Model m, Pal boot, Pal trousers, float width)
        {
            foreach (int side in new[] { -1, 1 })
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.12f, 0.36f, 0), k => k
                    .Cone(V(0, -0.24f, 0), width * 1.1f, width * 1.35f, 0.26f, 6, trousers)
                    .Box(V(0, -0.29f, 0.03f), V(width * 2.1f, 0.14f, 0.2f), boot));
        }

        GameObject Cossack()
        {
            var m = NewModel("Cossack");
            Part(m, "Body", V(0, 0.36f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.27f, 0.24f, 0.2f, 9, Pal.Red);
                k.Cone(V(0, 0.16f, 0), 0.25f, 0.25f, 0.1f, 9, Pal.Blue);
                k.Cone(V(0, 0.25f, 0), 0.24f, 0.2f, 0.4f, 9, Pal.Linen);
                k.Box(V(0, 0.45f, 0.205f), V(0.1f, 0.34f, 0.05f), Pal.Red, V(-6f, 0, 0));
                k.Ball(V(0, 0.8f, 0), V(0.19f, 0.2f, 0.19f), 1, Pal.Skin);
                Face(k, 0.8f, 0.17f);
                // Вуса та оселедець.
                k.Tube(V(0.02f, 0.74f, 0.2f), V(0.15f, 0.64f, 0.18f), 0.028f, 0.008f, 4, Pal.Hair).Tube(V(-0.02f, 0.74f, 0.2f), V(-0.15f, 0.64f, 0.18f), 0.028f, 0.008f, 4, Pal.Hair);
                k.Tube(V(0, 0.98f, 0.02f), V(0.1f, 1.02f, -0.1f), 0.045f, 0.04f, 5, Pal.Hair).Tube(V(0.1f, 1.02f, -0.1f), V(0.2f, 0.82f, -0.13f), 0.04f, 0.01f, 5, Pal.Hair);
            });
            foreach (int side in new[] { -1, 1 })
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.14f, 0.42f, 0), k => k
                    .Cone(V(0, -0.26f, 0), 0.1f, 0.16f, 0.3f, 7, Pal.Red).Box(V(0, -0.34f, 0.04f), V(0.13f, 0.16f, 0.24f), Pal.DarkRed));
            Part(m, "ArmL", V(-0.23f, 0.94f, 0), k =>
            {
                k.Tube(Vector3.zero, V(-0.16f, -0.26f, 0.16f), 0.085f, 0.09f, 6, Pal.Linen).Ball(V(-0.17f, -0.29f, 0.19f), Vector3.one * 0.06f, 0, Pal.Skin);
                LanternShape(k, V(-0.17f, -0.45f, 0.22f), 1.1f);
            });
            Part(m, "ArmR", V(0.23f, 0.94f, 0), k =>
            {
                k.Tube(Vector3.zero, V(0.18f, -0.18f, 0.18f), 0.085f, 0.09f, 6, Pal.Linen).Ball(V(0.2f, -0.2f, 0.22f), Vector3.one * 0.06f, 0, Pal.Skin);
                k.Box(V(0.2f, -0.14f, 0.24f), V(0.06f, 0.03f, 0.2f), Pal.Gold);
                k.Tube(V(0.2f, -0.12f, 0.24f), V(0.22f, 0.25f, 0.34f), 0.035f, 0.035f, 4, Pal.Steel).Tube(V(0.22f, 0.25f, 0.34f), V(0.22f, 0.66f, 0.3f), 0.035f, 0.006f, 4, Pal.Steel);
            });
            return FinishHero(m);
        }

        GameObject Molfar()
        {
            var m = NewModel("Molfar");
            Part(m, "Body", V(0, 0.14f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.4f, 0.17f, 0.84f, 9, Pal.Green);
                k.Cone(V(0, 0, 0), 0.41f, 0.39f, 0.06f, 9, Pal.Straw);
                k.Cone(V(0, 0.68f, 0), 0.28f, 0.18f, 0.16f, 8, Pal.FurLight);
                k.Ball(V(0, 0.99f, 0), V(0.18f, 0.2f, 0.18f), 1, Pal.Skin);
                Face(k, 1f, 0.16f);
                k.Tube(V(0, 0.93f, 0.14f), V(0, 0.55f, 0.24f), 0.12f, 0.01f, 6, Pal.White);
                k.Cone(V(0, 1.08f, 0), 0.23f, 0.2f, 0.12f, 9, Pal.FurDark).Cone(V(0, 1.2f, 0), 0.19f, 0.08f, 0.16f, 8, Pal.DarkRed);
                k.Box(V(0, 0.58f, 0.25f), V(0.12f, 0.12f, 0.03f), Pal.Gold, V(-18f, 0, 45f));
            });
            Legs(m, Pal.DarkBrown, Pal.DarkBrown, 0.06f);
            Part(m, "ArmL", V(-0.2f, 0.86f, 0), k => k.Tube(Vector3.zero, V(-0.15f, -0.28f, 0.12f), 0.08f, 0.1f, 6, Pal.Green).Ball(V(-0.16f, -0.32f, 0.14f), Vector3.one * 0.055f, 0, Pal.Skin));
            Part(m, "ArmR", V(0.2f, 0.86f, 0), k =>
            {
                k.Tube(Vector3.zero, V(0.17f, -0.1f, 0.22f), 0.08f, 0.1f, 6, Pal.Green).Ball(V(0.18f, -0.1f, 0.26f), Vector3.one * 0.055f, 0, Pal.Skin);
                k.Tube(V(0.18f, -0.84f, 0.28f), V(0.2f, 0.62f, 0.28f), 0.028f, 0.034f, 5, Pal.TrunkDark);
                k.Tube(V(0.2f, 0.6f, 0.28f), V(0.08f, 0.84f, 0.28f), 0.03f, 0.01f, 4, Pal.TrunkDark).Tube(V(0.2f, 0.6f, 0.28f), V(0.32f, 0.84f, 0.28f), 0.03f, 0.01f, 4, Pal.TrunkDark);
                k.Gem(V(0.2f, 0.8f, 0.28f), V(0.16f, 0.26f, 0.16f), Pal.GlowBlue);
            });
            return FinishHero(m);
        }

        // ---------- Нечисть (дивиться вздовж +Z) ----------

        static void Eyes(MeshKit k, Vector3 at, float gap, float size, Pal pal) =>
            k.Gem(at + V(gap, 0, 0), V(size, size * 1.3f, size), pal).Gem(at - V(gap, 0, 0), V(size, size * 1.3f, size), pal);

        GameObject Shadow()
        {
            var m = NewModel("Shadow");
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Cone(V(0, 0.12f, 0), 0.36f, 0.2f, 0.55f, 8, Pal.Shade, Pal.ShadeDark);
                for (int i = 0; i < 6; i++)
                {
                    var direction = Quaternion.Euler(0, i * 60f, 0) * Vector3.forward;
                    k.Tube(direction * 0.24f + V(0, 0.22f, 0), direction * 0.44f + V(0, 0.02f, 0), 0.13f, 0.01f, 4, Pal.ShadeDark);
                }
                k.Ball(V(0, 0.8f, 0.03f), V(0.3f, 0.27f, 0.28f), 1, Pal.Shade, 0.06f, 2, Pal.ShadeLight);
                k.Tube(V(0.14f, 0.98f, 0), V(0.26f, 1.26f, -0.06f), 0.07f, 0.005f, 5, Pal.ShadeDark).Tube(V(-0.14f, 0.98f, 0), V(-0.26f, 1.26f, -0.06f), 0.07f, 0.005f, 5, Pal.ShadeDark);
                k.Tube(V(0.22f, 0.55f, 0.05f), V(0.42f, 0.4f, 0.3f), 0.06f, 0.01f, 4, Pal.ShadeLight).Tube(V(-0.22f, 0.55f, 0.05f), V(-0.42f, 0.4f, 0.3f), 0.06f, 0.01f, 4, Pal.ShadeLight);
                Eyes(k, V(0, 0.83f, 0.28f), 0.11f, 0.1f, Pal.GlowYellow);
            });
            return SaveEnemy(m.root);
        }

        GameObject Bat()
        {
            var m = NewModel("Bat");
            m.visual.localPosition = V(0, 0.95f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Ball(Vector3.zero, V(0.17f, 0.17f, 0.22f), 1, Pal.Bat, 0.05f, 3);
                k.Tube(V(0.08f, 0.12f, 0.08f), V(0.13f, 0.32f, 0.06f), 0.05f, 0.004f, 4, Pal.Bat).Tube(V(-0.08f, 0.12f, 0.08f), V(-0.13f, 0.32f, 0.06f), 0.05f, 0.004f, 4, Pal.Bat);
                Eyes(k, V(0, 0.04f, 0.2f), 0.07f, 0.07f, Pal.GlowRed);
                k.Tube(V(0.03f, -0.07f, 0.18f), V(0.03f, -0.15f, 0.19f), 0.015f, 0.002f, 3, Pal.Bone).Tube(V(-0.03f, -0.07f, 0.18f), V(-0.03f, -0.15f, 0.19f), 0.015f, 0.002f, 3, Pal.Bone);
            });
            foreach (int side in new[] { -1, 1 })
                Part(m, side < 0 ? "WingL" : "WingR", V(side * 0.12f, 0.03f, 0), k =>
                {
                    k.Sheet(Pal.BatWing, V(0, 0, 0.1f), V(side * 0.32f, 0.04f, 0.16f), V(side * 0.3f, 0, -0.14f), V(0, 0, -0.1f));
                    k.Sheet(Pal.Bat, V(side * 0.32f, 0.04f, 0.16f), V(side * 0.66f, -0.02f, 0.02f), V(side * 0.52f, -0.02f, -0.2f), V(side * 0.3f, 0, -0.14f));
                }, false);
            return SaveEnemy(m.root);
        }

        GameObject Upyr()
        {
            var m = NewModel("Upyr");
            Part(m, "Body", V(0, 0.45f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.36f, 0.32f, 0.62f, 8, Pal.UpyrCoat);
                k.Box(V(0, 0.32f, 0.29f), V(0.14f, 0.5f, 0.1f), Pal.UpyrDark, V(-3f, 0, 0));
                for (int i = 0; i < 6; i++) k.Tube(Quaternion.Euler(0, i * 60f, 0) * V(0, 0.06f, 0.28f), Quaternion.Euler(0, i * 60f, 0) * V(0, -0.16f, 0.36f), 0.1f, 0.01f, 3, Pal.UpyrCoat);
                k.Cone(V(0, 0.58f, 0), 0.34f, 0.22f, 0.12f, 8, Pal.DarkRed);
                k.Ball(V(0, 0.88f, 0.06f), V(0.24f, 0.27f, 0.25f), 1, Pal.Upyr, 0.05f, 4);
                k.Box(V(0, 0.73f, 0.2f), V(0.26f, 0.12f, 0.2f), Pal.UpyrDark);
                for (int i = -1; i <= 1; i += 2) k.Tube(V(i * 0.08f, 0.8f, 0.3f), V(i * 0.08f, 0.68f, 0.31f), 0.025f, 0.003f, 4, Pal.Bone);
                k.Tube(V(0.22f, 0.92f, 0), V(0.42f, 1.02f, -0.08f), 0.07f, 0.005f, 4, Pal.Upyr).Tube(V(-0.22f, 0.92f, 0), V(-0.42f, 1.02f, -0.08f), 0.07f, 0.005f, 4, Pal.Upyr);
                Eyes(k, V(0, 0.93f, 0.3f), 0.1f, 0.075f, Pal.GlowRed);
            });
            foreach (int side in new[] { -1, 1 })
            {
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.16f, 0.48f, 0), k => k.Tube(Vector3.zero, V(0, -0.4f, 0), 0.12f, 0.09f, 6, Pal.Black).Box(V(0, -0.43f, 0.05f), V(0.16f, 0.1f, 0.28f), Pal.UpyrDark));
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.34f, 1f, 0.04f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 0.04f, -0.08f, 0.5f), 0.11f, 0.08f, 6, Pal.UpyrCoat).Ball(V(side * 0.04f, -0.08f, 0.56f), Vector3.one * 0.09f, 0, Pal.Upyr);
                    for (int f = -1; f <= 1; f++) k.Tube(V(side * 0.04f + f * 0.05f, -0.08f, 0.6f), V(side * 0.04f + f * 0.07f, -0.14f, 0.74f), 0.022f, 0.004f, 3, Pal.Bone);
                });
            }
            return SaveEnemy(m.root);
        }

        GameObject Swamp()
        {
            var m = NewModel("Swamp");
            Part(m, "Body", V(0, 0.2f, 0), k =>
            {
                k.Ball(V(0, 0.36f, 0), V(0.5f, 0.42f, 0.46f), 1, Pal.Swamp, 0.07f, 6, Pal.SwampDark);
                k.Box(V(0, 0.28f, 0.42f), V(0.56f, 0.1f, 0.1f), Pal.Black);
                for (int i = -2; i <= 2; i++) k.Gem(V(i * 0.11f, 0.33f, 0.45f), V(0.05f, 0.09f, 0.05f), Pal.Bone);
                foreach (int side in new[] { -1, 1 })
                {
                    k.Tube(V(side * 0.2f, 0.66f, 0.15f), V(side * 0.27f, 0.96f, 0.22f), 0.07f, 0.05f, 5, Pal.Swamp);
                    k.Ball(V(side * 0.27f, 1f, 0.23f), Vector3.one * 0.11f, 0, Pal.GlowGreen).Gem(V(side * 0.27f, 1f, 0.34f), V(0.05f, 0.13f, 0.05f), Pal.Black);
                }
                k.Ball(V(0.32f, 0.5f, 0.2f), Vector3.one * 0.09f, 0, Pal.SwampLight).Ball(V(-0.36f, 0.4f, 0.22f), Vector3.one * 0.07f, 0, Pal.SwampLight).Ball(V(-0.1f, 0.74f, -0.2f), Vector3.one * 0.1f, 0, Pal.SwampLight);
                k.At(V(0, 0.76f, -0.02f), V(-8f, 0, 6f)).Cone(Vector3.zero, 0.3f, 0.27f, 0.04f, 8, Pal.Leaf3).Gem(V(0.06f, 0.1f, 0), V(0.14f, 0.16f, 0.14f), Pal.FlowerWhite).Reset();
            });
            foreach (int side in new[] { -1, 1 })
            {
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.24f, 0.24f, 0.04f), k => k.Tube(Vector3.zero, V(0, -0.18f, 0.02f), 0.13f, 0.11f, 6, Pal.SwampDark).Box(V(0, -0.2f, 0.12f), V(0.24f, 0.06f, 0.3f), Pal.SwampLight));
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.44f, 0.6f, 0.05f), k => k.Tube(Vector3.zero, V(side * 0.18f, -0.28f, 0.14f), 0.08f, 0.06f, 5, Pal.Swamp).Ball(V(side * 0.19f, -0.32f, 0.16f), Vector3.one * 0.09f, 0, Pal.SwampLight));
            }
            return SaveEnemy(m.root);
        }

        GameObject Wolf(string name, float s, bool king)
        {
            Pal fur = king ? Pal.KingFur : Pal.Fur, dark = king ? Pal.KingDark : Pal.FurDark, light = king ? Pal.DarkRed : Pal.FurLight, eyes = king ? Pal.GlowRed : Pal.GlowYellow;
            var m = NewModel(name);
            Part(m, "Body", V(0, 0.62f, 0) * s, k =>
            {
                k.At(Vector3.zero, default, s);
                k.Tube(V(0, -0.02f, -0.42f), V(0, 0.06f, 0.28f), 0.19f, 0.28f, 7, fur, dark);
                k.Tube(V(0, 0.08f, 0.2f), V(0, 0.24f, 0.46f), 0.29f, 0.17f, 7, light);
                for (int i = 0; i < 5; i++) k.Tube(V(0, 0.16f + i * 0.035f, -0.3f + i * 0.14f), V(0, 0.36f + i * 0.045f, -0.42f + i * 0.14f), 0.08f, 0.004f, 4, dark);
                k.Tube(V(0, 0.02f, -0.4f), V(0, 0.1f, -0.66f), 0.09f, 0.11f, 5, fur).Tube(V(0, 0.1f, -0.66f), V(0, 0.26f, -0.88f), 0.11f, 0.01f, 5, light);
                k.Ball(V(0, 0.34f, 0.52f), V(0.19f, 0.18f, 0.2f), 1, fur, 0.04f, 7);
                k.Tube(V(0, 0.3f, 0.62f), V(0, 0.25f, 0.9f), 0.12f, 0.065f, 6, light).Gem(V(0, 0.28f, 0.92f), V(0.08f, 0.07f, 0.07f), Pal.Black);
                k.Tube(V(0.07f, 0.25f, 0.8f), V(0.07f, 0.15f, 0.82f), 0.02f, 0.003f, 3, Pal.Bone).Tube(V(-0.07f, 0.25f, 0.8f), V(-0.07f, 0.15f, 0.82f), 0.02f, 0.003f, 3, Pal.Bone);
                k.Tube(V(0.11f, 0.46f, 0.46f), V(0.17f, 0.7f, 0.42f), 0.07f, 0.004f, 4, dark).Tube(V(-0.11f, 0.46f, 0.46f), V(-0.17f, 0.7f, 0.42f), 0.07f, 0.004f, 4, dark);
                Eyes(k, V(0, 0.38f, 0.69f), 0.09f, 0.06f, eyes);
                if (king)
                    for (int i = 0; i < 7; i++)
                    {
                        var around = Quaternion.Euler(0, i * 51.4f, 0) * V(0, 0, 0.15f);
                        k.Tube(V(0, 0.5f, 0.5f) + around, V(0, 0.72f, 0.5f) + around * 1.5f, 0.035f, 0.004f, 4, Pal.Bone);
                    }
                k.Reset();
            });
            foreach (int side in new[] { -1, 1 })
                foreach (bool front in new[] { true, false })
                    Part(m, (side < 0 ? "LegL" : "LegR") + (front ? "" : "2"), V(side * 0.15f, 0.58f, front ? 0.24f : -0.34f) * s, k => k
                        .At(Vector3.zero, default, s).Tube(Vector3.zero, V(0, -0.3f, front ? 0.03f : -0.06f), 0.1f, 0.06f, 5, fur)
                        .Tube(V(0, -0.3f, front ? 0.03f : -0.06f), V(0, -0.54f, 0), 0.06f, 0.05f, 5, dark).Box(V(0, -0.55f, 0.05f), V(0.12f, 0.07f, 0.17f), dark).Reset());
            return SaveEnemy(m.root);
        }

        GameObject Mara()
        {
            var m = NewModel("Mara");
            m.visual.localPosition = V(0, 0.35f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Cone(V(0, 0.25f, 0), 0.72f, 0.24f, 1.35f, 10, Pal.GlowDress, Pal.DressDark);
                for (int i = 0; i < 10; i++)
                {
                    var direction = Quaternion.Euler(0, i * 36f, 0) * Vector3.forward;
                    k.Tube(direction * 0.6f + V(0, 0.35f, 0), direction * 0.78f + V(0, i % 2 == 0 ? -0.25f : -0.05f, 0), 0.16f, 0.01f, 4, i % 2 == 0 ? Pal.Dress : Pal.DressDark);
                }
                k.Cone(V(0, 0.95f, 0), 0.43f, 0.41f, 0.07f, 10, Pal.DarkRed);
                k.Cone(V(0, 1.5f, 0), 0.32f, 0.14f, 0.22f, 8, Pal.Dress);
                k.Ball(V(0, 1.95f, 0.04f), V(0.26f, 0.3f, 0.25f), 1, Pal.White);
                k.Ball(V(0, 2.03f, -0.07f), V(0.33f, 0.33f, 0.3f), 1, Pal.Black, 0.06f, 5);
                foreach (int side in new[] { -1, 1 })
                {
                    k.Tube(V(side * 0.24f, 2f, 0.05f), V(side * 0.36f, 1.0f, 0.2f), 0.12f, 0.02f, 5, Pal.Black);
                    k.Tube(V(side * 0.2f, 2f, -0.15f), V(side * 0.24f, 0.7f, -0.35f), 0.16f, 0.02f, 5, Pal.Black);
                }
                Eyes(k, V(0, 1.97f, 0.28f), 0.1f, 0.1f, Pal.GlowBlue);
                k.Box(V(0, 1.8f, 0.27f), V(0.09f, 0.12f, 0.04f), Pal.Black);
                for (int i = 0; i < 9; i++)
                    k.Ball(Quaternion.Euler(0, i * 40f, 0) * V(0, 0, 0.32f) + V(0, 2.2f, -0.05f), Vector3.one * 0.085f, 0, i % 3 == 0 ? Pal.FlowerRed : i % 3 == 1 ? Pal.FlowerWhite : Pal.FlowerBlue);
            });
            foreach (int side in new[] { -1, 1 })
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.26f, 1.58f, 0.03f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 0.42f, -0.22f, 0.4f), 0.1f, 0.14f, 6, Pal.Dress).Tube(V(side * 0.4f, -0.2f, 0.38f), V(side * 0.52f, -0.25f, 0.62f), 0.05f, 0.04f, 5, Pal.White);
                    for (int f = -1; f <= 1; f++) k.Tube(V(side * 0.52f + f * 0.03f, -0.25f, 0.62f), V(side * 0.55f + f * 0.08f, -0.35f, 0.84f), 0.02f, 0.003f, 3, Pal.Bone);
                });
            return SaveEnemy(m.root);
        }

        GameObject Viy()
        {
            var m = NewModel("Viy");
            Part(m, "Body", V(0, 0.9f, 0), k =>
            {
                k.Ball(V(0, 1.1f, 0), V(1.75f, 1.6f, 1.45f), 2, Pal.Viy, 0.07f, 12, Pal.Moss);
                k.Ball(V(0.95f, 1.9f, -0.35f), V(0.75f, 0.6f, 0.7f), 1, Pal.ViyDark, 0.12f, 13, Pal.Moss).Ball(V(-1f, 1.8f, -0.3f), V(0.8f, 0.65f, 0.7f), 1, Pal.ViyDark, 0.12f, 14, Pal.Moss);
                k.Ball(V(0, 2.55f, 0.35f), V(1.05f, 0.95f, 0.95f), 2, Pal.Viy, 0.06f, 15);
                // Очі — під повіками.
                k.Ball(V(0.42f, 2.6f, 1.12f), V(0.34f, 0.38f, 0.22f), 1, Pal.GlowViy).Ball(V(-0.42f, 2.6f, 1.12f), V(0.34f, 0.38f, 0.22f), 1, Pal.GlowViy);
                k.Gem(V(0.42f, 2.6f, 1.34f), V(0.12f, 0.42f, 0.1f), Pal.Black).Gem(V(-0.42f, 2.6f, 1.34f), V(0.12f, 0.42f, 0.1f), Pal.Black);
                k.Box(V(0, 2.02f, 1.12f), V(1.05f, 0.26f, 0.4f), Pal.Black);
                for (int i = -3; i <= 3; i++) k.Gem(V(i * 0.15f, 2.12f, 1.32f), V(0.12f, 0.22f, 0.1f), Pal.Bone);
                k.Tube(V(0, 1.95f, 1.15f), V(0.1f, 0.9f, 1.5f), 0.5f, 0.04f, 6, Pal.Moss);
                // Коріння-роги.
                foreach (int side in new[] { -1, 1 })
                {
                    k.Tube(V(side * 0.55f, 3.2f, 0.2f), V(side * 1.15f, 3.95f, 0f), 0.2f, 0.12f, 6, Pal.TrunkDark).Tube(V(side * 1.15f, 3.95f, 0f), V(side * 1.05f, 4.65f, 0.25f), 0.12f, 0.01f, 5, Pal.TrunkDark);
                    k.Tube(V(side * 1.05f, 3.8f, 0.02f), V(side * 1.75f, 4.15f, -0.15f), 0.1f, 0.01f, 5, Pal.TrunkDark);
                }
                for (int i = 0; i < 9; i++)
                {
                    var direction = Quaternion.Euler(0, i * 40f + 12f, 0) * Vector3.forward;
                    k.Tube(direction * 1.1f + V(0, 0.2f, 0), direction * 1.75f + V(0, -0.85f, 0), 0.26f, 0.05f, 5, Pal.TrunkDark);
                }
            });
            foreach (int side in new[] { -1, 1 })
            {
                Part(m, side < 0 ? "LidL" : "LidR", V(side * 0.42f, 3.98f, 1.2f), k =>
                {
                    k.Box(V(0, -0.6f, 0.22f), V(0.74f, 1.25f, 0.16f), Pal.Iron, V(-4f, 0, 0));
                    k.Box(V(0, -1.2f, 0.28f), V(0.82f, 0.14f, 0.22f), Pal.StoneDark).Box(V(0, -0.35f, 0.32f), V(0.66f, 0.08f, 0.06f), Pal.StoneDark);
                    k.Ball(V(0.22f, -0.75f, 0.32f), Vector3.one * 0.06f, 0, Pal.Steel).Ball(V(-0.22f, -0.75f, 0.32f), Vector3.one * 0.06f, 0, Pal.Steel);
                });
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 1.6f, 2.5f, 0.1f), k =>
                {
                    k.Ball(Vector3.zero, Vector3.one * 0.55f, 1, Pal.ViyDark, 0.1f, 16, Pal.Moss);
                    k.Tube(V(side * 0.1f, -0.1f, 0.05f), V(side * 0.55f, -1.2f, 0.5f), 0.4f, 0.3f, 7, Pal.Viy).Ball(V(side * 0.6f, -1.5f, 0.6f), V(0.48f, 0.42f, 0.5f), 1, Pal.ViyDark, 0.1f, 17);
                    for (int f = -1; f <= 1; f++) k.Tube(V(side * 0.6f + f * 0.24f, -1.6f, 0.95f), V(side * 0.6f + f * 0.32f, -2.05f, 1.3f), 0.13f, 0.02f, 4, Pal.TrunkDark);
                });
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.75f, 0.95f, 0f), k => k.Tube(V(0, 0.2f, 0), V(0, -0.8f, 0.05f), 0.6f, 0.5f, 7, Pal.ViyDark).Box(V(0, -0.82f, 0.25f), V(0.95f, 0.25f, 1.1f), Pal.Viy));
            }
            return SaveEnemy(m.root);
        }

        // ---------- Предмети ----------

        GameObject FlatPart(Transform parent, string name, Mesh mesh, float height, float scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = V(0, height, 0);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var material = new Material(art.glowAdd) { name = $"{parent.name} {name}" };
            material.SetColor("_Color", color);
            AssetDatabase.CreateAsset(material, $"{folder}/{material.name}.mat");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        void BuildProps()
        {
            var beacon = new GameObject("Beacon");
            Part(beacon.transform, "Beacon", "Post", Vector3.zero, k =>
            {
                k.Ball(V(0.1f, 0.02f, 0.05f), V(0.42f, 0.22f, 0.4f), 0, Pal.Stone, 0.15f, 3, Pal.StoneLight).Ball(V(-0.25f, 0f, -0.1f), V(0.3f, 0.18f, 0.3f), 0, Pal.StoneDark, 0.15f, 4);
                k.Cone(V(0, 0, 0), 0.11f, 0.085f, 2.45f, 6, Pal.Wood).Tube(V(0, 2.25f, 0), V(0, 2.4f, 0.62f), 0.06f, 0.045f, 5, Pal.Wood).Tube(V(0, 1.75f, 0), V(0, 2.3f, 0.4f), 0.04f, 0.04f, 5, Pal.Wood);
                k.Tube(V(0, 2.38f, 0.56f), V(0, 2.24f, 0.56f), 0.012f, 0.012f, 4, Pal.Iron);
                k.Cone(V(0, 1.72f, 0.56f), 0.17f, 0.17f, 0.05f, 6, Pal.Iron).Cone(V(0, 2.1f, 0.56f), 0.23f, 0.03f, 0.18f, 6, Pal.Iron);
                for (int i = 0; i < 6; i++) k.Box(V(0, 1.93f, 0.56f) + Quaternion.Euler(0, i * 60f, 0) * V(0, 0, 0.15f), V(0.025f, 0.36f, 0.025f), Pal.Iron);
            });
            Part(beacon.transform, "Beacon", "Flame", V(0, 1.93f, 0.56f), k => k.Gem(Vector3.zero, V(0.2f, 0.34f, 0.2f), Pal.GlowCore), false);
            FlatPart(beacon.transform, "Zone", art.ring, 0.05f, Beacons.ActivationRadius, new Color(1f, 0.7f, 0.3f, 0.22f));
            FlatPart(beacon.transform, "Fill", art.disc, 0.04f, 0f, new Color(1f, 0.55f, 0.18f, 0.026f));
            AddLight(beacon.transform, V(0, 2.6f, 0.9f), new Color(1f, 0.7f, 0.35f), 22f, 12f, false);
            art.beacon = Save(beacon);

            var fire = new GameObject("Campfire");
            Part(fire.transform, "Campfire", "Base", Vector3.zero, k =>
            {
                for (int i = 0; i < 8; i++) k.Ball(Quaternion.Euler(0, i * 45f, 0) * V(0, 0.05f, 0.55f), V(0.17f, 0.14f, 0.15f), 0, i % 2 == 0 ? Pal.Stone : Pal.StoneDark, 0.15f, 40 + i);
                for (int i = 0; i < 4; i++) k.Tube(Quaternion.Euler(0, i * 90f + 20f, 0) * V(0, 0.05f, 0.42f), Quaternion.Euler(0, i * 90f + 20f, 0) * V(0, 0.38f, -0.05f), 0.07f, 0.06f, 5, Pal.TrunkDark, Pal.WoodLight);
            });
            Part(fire.transform, "Campfire", "Flames", Vector3.zero, k => k
                .Gem(V(0, 0.42f, 0), V(0.4f, 0.8f, 0.4f), Pal.GlowFlame).Gem(V(0.13f, 0.32f, 0.1f), V(0.26f, 0.5f, 0.26f), Pal.GlowFlame)
                .Gem(V(-0.14f, 0.34f, -0.06f), V(0.24f, 0.56f, 0.24f), Pal.GlowFlame).Gem(V(0, 0.34f, 0.12f), V(0.2f, 0.44f, 0.2f), Pal.GlowCore), false);
            AddLight(fire.transform, V(0, 1.3f, 0), new Color(1f, 0.55f, 0.25f), 16f, 11f, false);
            art.campfire = Save(fire);
        }

        GameObject Simple(string name, Action<MeshKit> build, bool shadows = false)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = Shape(name, build);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.palette;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        GameObject Trailed(GameObject go, Color color, float width, float time)
        {
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = art.glowAdd;
            trail.time = time;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = AnimationCurve.Linear(0f, width, 1f, 0f);
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            return Save(go);
        }

        void BuildProjectiles()
        {
            art.firefly = Trailed(Simple("Firefly", k => k.Gem(Vector3.zero, V(0.17f, 0.17f, 0.3f), Pal.GlowCore)), new Color(1f, 0.75f, 0.25f, 0.8f), 0.17f, 0.2f);
            art.firebird = Trailed(Simple("Firebird", k =>
            {
                k.Gem(Vector3.zero, V(0.26f, 0.24f, 0.62f), Pal.GlowCore);
                foreach (int side in new[] { -1, 1 })
                {
                    k.Sheet(Pal.GlowFlame, V(side * 0.08f, 0, 0.16f), V(side * 0.62f, 0.14f, -0.1f), V(side * 0.4f, 0.05f, -0.24f), V(side * 0.08f, 0, -0.12f));
                    k.Sheet(Pal.GlowRed, V(0, 0, -0.2f), V(side * 0.2f, 0.03f, -0.75f), V(side * 0.05f, 0, -0.6f));
                }
            }), new Color(1f, 0.45f, 0.12f, 0.9f), 0.42f, 0.28f);
            art.axe = Save(Simple("Axe", k => Bartka(k, Pal.Steel, Pal.Wood), true));
            art.goldenAxe = Save(Simple("Golden Axe", k => Bartka(k, Pal.Gold, Pal.DarkRed), true));
            art.horseshoe = Save(Simple("Horseshoe", k =>
            {
                for (int i = 0; i < 9; i++)
                {
                    float a = Mathf.Lerp(-130f, 130f, i / 8f);
                    k.Box(Quaternion.Euler(0, a, 0) * V(0, 0, 0.24f), V(0.14f, 0.07f, 0.12f), i % 2 == 0 ? Pal.Steel : Pal.StoneLight, V(0, a, 0));
                }
            }, true));
            art.spit = Trailed(Simple("Spit", k => k.Ball(Vector3.zero, Vector3.one * 0.19f, 0, Pal.GlowGreen)), new Color(0.35f, 1f, 0.35f, 0.7f), 0.26f, 0.22f);
            art.shard = Trailed(Simple("Ice Shard", k => k.Gem(Vector3.zero, V(0.16f, 0.16f, 0.56f), Pal.GlowIce).Gem(V(0.08f, 0, -0.12f), V(0.1f, 0.1f, 0.3f), Pal.Ice)), new Color(0.6f, 0.9f, 1f, 0.6f), 0.2f, 0.2f);
            art.fireball = Trailed(Simple("Fireball", k => k.Ball(Vector3.zero, Vector3.one * 0.22f, 0, Pal.GlowLava).Gem(Vector3.zero, Vector3.one * 0.5f, Pal.GlowFlame)), new Color(1f, 0.45f, 0.1f, 0.8f), 0.34f, 0.25f);
            art.orb = Trailed(Simple("Orb", k => k.Ball(Vector3.zero, Vector3.one * 0.25f, 1, Pal.GlowBlue)), new Color(0.4f, 0.75f, 1f, 0.7f), 0.36f, 0.25f);
        }

        static void Bartka(MeshKit k, Pal blade, Pal handle)
        {
            k.Tube(V(0, 0, -0.5f), V(0, 0, 0.42f), 0.035f, 0.035f, 5, handle);
            k.Box(V(0, 0, 0.36f), V(0.16f, 0.1f, 0.14f), blade);
            k.Sheet(blade, V(0.05f, 0.02f, 0.44f), V(0.27f, 0.02f, 0.66f), V(0.36f, 0.02f, 0.52f), V(0.39f, 0.02f, 0.35f), V(0.36f, 0.02f, 0.18f), V(0.27f, 0.02f, 0.04f), V(0.05f, 0.02f, 0.28f));
            k.Sheet(blade, V(0.05f, -0.03f, 0.44f), V(0.27f, -0.03f, 0.66f), V(0.36f, -0.03f, 0.52f), V(0.39f, -0.03f, 0.35f), V(0.36f, -0.03f, 0.18f), V(0.27f, -0.03f, 0.04f), V(0.05f, -0.03f, 0.28f));
            k.Tube(V(-0.06f, 0, 0.36f), V(-0.24f, 0, 0.36f), 0.045f, 0.015f, 4, blade);
        }

        void BuildPickups()
        {
            art.sparks = new[]
            {
                Save(Simple("Spark Small", k => k.Gem(Vector3.zero, V(0.18f, 0.3f, 0.18f), Pal.GlowBlue))),
                Save(Simple("Spark Medium", k => k.Gem(Vector3.zero, V(0.25f, 0.42f, 0.25f), Pal.GlowGreen))),
                Save(Simple("Spark Large", k => k.Gem(Vector3.zero, V(0.36f, 0.58f, 0.36f), Pal.GlowRed)))
            };
            art.coin = Save(Simple("Coin", k => k.Tube(V(0, 0, -0.03f), V(0, 0, 0.03f), 0.19f, 0.19f, 10, Pal.Gold, Pal.GlowGold)));
            art.food = Save(Simple("Varenyk", k =>
            {
                k.Ball(Vector3.zero, V(0.34f, 0.18f, 0.2f), 1, Pal.Dough);
                for (int i = -3; i <= 3; i++) k.Ball(V(i * 0.1f, 0.02f, 0.2f - Mathf.Abs(i) * 0.03f), Vector3.one * 0.065f, 0, Pal.Dough);
                k.Cone(V(0, -0.2f, 0), 0.34f, 0.44f, 0.09f, 9, Pal.Blue, Pal.White);
            }, true));
            art.star = Save(Simple("Star", k =>
            {
                for (int i = 0; i < 5; i++) k.Tube(Vector3.zero, Quaternion.Euler(0, 0, i * 72f) * V(0, 0.38f, 0), 0.13f, 0.01f, 4, Pal.GlowWhite);
                k.Ball(Vector3.zero, Vector3.one * 0.15f, 0, Pal.GlowCore);
            }));
            var chest = Simple("Chest", k =>
            {
                k.Box(V(0, 0.24f, 0), V(0.9f, 0.48f, 0.6f), Pal.Wood).Tube(V(-0.45f, 0.48f, 0), V(0.45f, 0.48f, 0), 0.3f, 0.3f, 8, Pal.DarkRed, Pal.Wood);
                foreach (float x in new[] { -0.36f, 0f, 0.36f }) k.Box(V(x, 0.26f, 0), V(0.09f, 0.54f, 0.64f), Pal.Gold);
                k.Box(V(0, 0.46f, 0.32f), V(0.2f, 0.2f, 0.08f), Pal.GlowGold);
            }, true);
            FlatPart(chest.transform, "Glow", art.disc, 0.05f, 1.3f, new Color(1f, 0.75f, 0.25f, 0.22f));
            art.chest = Save(chest);
        }
    }
}
