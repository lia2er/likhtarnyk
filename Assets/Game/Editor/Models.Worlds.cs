using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Болото, крижані гори, згарище та їхні мешканці.</summary>
    public sealed partial class Models
    {
        static readonly int[] Sides = { -1, 1 };

        static Quaternion Around(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        // ---------- Спільне для світів ----------

        /// <summary>Пляма небезпечної землі радіуса ~1. UV стискає нерівний край до рівного кола текстури.</summary>
        Mesh Blob(string name, int seed)
        {
            const int segments = 40;
            var random = new System.Random(seed);
            float a = (float)random.NextDouble() * 6f, b = (float)random.NextDouble() * 6f;
            var points = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var triangles = new int[segments * 3];
            uvs[segments] = Vector2.one * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float r = 0.94f + 0.045f * Mathf.Sin(angle * 3f + a) + 0.03f * Mathf.Sin(angle * 5f + b);
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                points[i] = V(direction.x * r, 0f, direction.y * r);
                uvs[i] = Vector2.one * 0.5f + direction * 0.5f;
                triangles[i * 3] = segments;
                triangles[i * 3 + 1] = i;
                triangles[i * 3 + 2] = (i + 1) % segments;
            }
            var mesh = new Mesh { name = name, vertices = points, uv = uvs, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveMesh(mesh);
        }

        Mesh Blades(string name, int seed, Pal pal, int count, float height, float width, Pal? tips = null) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
            for (int i = 0; i < count; i++)
            {
                var turn = Around(R(0f, 360f));
                var at = turn * Vector3.forward * R(0f, 0.24f);
                var tip = at + turn * Quaternion.Euler(R(6f, 26f), 0f, 0f) * Vector3.up * (height * R(0.6f, 1.2f));
                k.Tube(at, tip, width, 0.002f, 3, pal);
                if (tips.HasValue && i % 2 == 0) k.Gem(tip, Vector3.one * 0.05f, tips.Value);
            }
        });

        /// <summary>Покручене голе дерево: від болотяного до обвугленого.</summary>
        static void Bare(MeshKit k, int seed, float height, Pal bark, int branches, Action<Vector3> onTip = null)
        {
            var random = new System.Random(seed);
            float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
            var bottom = V(0f, -0.2f, 0f);
            var middle = V(R(-0.18f, 0.18f), height * 0.45f, R(-0.18f, 0.18f));
            var top = middle + V(R(-0.35f, 0.35f), height * 0.5f, R(-0.35f, 0.35f));
            k.Tube(bottom, middle, 0.27f, 0.19f, 6, bark).Tube(middle, top, 0.19f, 0.08f, 6, bark);
            for (int i = 0; i < 4; i++) k.Tube(V(0f, 0.12f, 0f), Around(i * 90f + R(0f, 40f)) * V(0f, -0.1f, R(0.45f, 0.65f)), 0.12f, 0.02f, 4, bark);
            for (int i = 0; i < branches; i++)
            {
                var from = Vector3.Lerp(middle, top, (i + 0.4f) / branches);
                var direction = Around(i * 137f + R(0f, 30f)) * Quaternion.Euler(-R(20f, 50f), 0f, 0f) * Vector3.forward;
                var elbow = from + direction * R(0.5f, 0.85f);
                var tip = elbow + (direction + Vector3.up * R(0.3f, 1f)).normalized * R(0.35f, 0.6f);
                k.Tube(from, elbow, 0.08f, 0.05f, 4, bark).Tube(elbow, tip, 0.05f, 0.008f, 4, bark);
                onTip?.Invoke(tip);
                onTip?.Invoke(elbow);
            }
            onTip?.Invoke(top);
        }

        // ---------- Чорне болото ----------

        BiomeArt SwampWorld() => new BiomeArt
        {
            trees = new[]
            {
                Willow("Willow A", 41, 2.5f), Willow("Willow B", 42, 3.1f),
                Shape("Swamp Dead A", k => Bare(k, 43, 2.7f, Pal.TrunkDark, 6, tip => k.Tube(tip, tip + V(0f, -0.4f, 0f), 0.05f, 0.005f, 3, Pal.Moss))),
                Shape("Swamp Dead B", k => Bare(k, 44, 2.1f, Pal.MudDark, 4, tip => k.Tube(tip, tip + V(0.03f, -0.55f, 0f), 0.06f, 0.005f, 3, Pal.SickLeafDark))),
                Shape("Alder", k => k.Cone(V(0, -0.2f, 0), 0.22f, 0.12f, 1.9f, 6, Pal.TrunkDark)
                    .Ball(V(0, 2.1f, 0), V(0.85f, 0.7f, 0.85f), 1, Pal.SickLeafDark, 0.16f, 45, Pal.SickLeaf).Ball(V(0.5f, 1.65f, 0.3f), V(0.5f, 0.42f, 0.5f), 1, Pal.SickLeafDark, 0.16f, 46, Pal.SickLeaf))
            },
            rocks = new[]
            {
                Shape("Mossy Rock A", k => k.Ball(V(0, 0.22f, 0), V(0.8f, 0.5f, 0.7f), 1, Pal.StoneDark, 0.14f, 47, Pal.Moss).Ball(V(0.6f, 0.05f, 0.35f), V(0.34f, 0.24f, 0.3f), 0, Pal.MudDark, 0.2f, 48)),
                Shape("Mossy Rock B", k => k.Ball(V(0, 0.3f, 0), V(0.62f, 0.68f, 0.6f), 1, Pal.StoneDark, 0.15f, 49, Pal.Kelp)),
                Shape("Hummock", k =>
                {
                    k.Ball(V(0, 0.08f, 0), V(0.85f, 0.42f, 0.8f), 1, Pal.Mud, 0.1f, 50, Pal.Moss);
                    for (int i = 0; i < 9; i++) k.Tube(Around(i * 40f) * V(0, 0.38f, 0.16f), Around(i * 40f + 9f) * V(0, 0.8f + i % 3 * 0.12f, 0.42f), 0.035f, 0.002f, 3, Pal.Sedge);
                })
            },
            stumps = new[]
            {
                Shape("Sunk Log", k => k.Tube(V(-0.9f, 0.05f, -0.1f), V(0.8f, 0.2f, 0.15f), 0.22f, 0.17f, 7, Pal.TrunkDark, Pal.WoodLight).Tube(V(0.2f, 0.2f, 0.05f), V(0.35f, 0.62f, 0.2f), 0.06f, 0.01f, 4, Pal.TrunkDark)
                    .Ball(V(-0.3f, 0.26f, 0f), V(0.32f, 0.09f, 0.2f), 0, Pal.Moss, 0.2f, 51).Cone(V(0.45f, 0.32f, 0.1f), 0.12f, 0.02f, 0.09f, 6, Pal.GlowTeal)),
                Shape("Rotten Stump", k => k.Cone(V(0, -0.1f, 0), 0.42f, 0.32f, 0.48f, 7, Pal.TrunkDark, Pal.MudDark).Ball(V(0.2f, 0.36f, 0.1f), V(0.22f, 0.1f, 0.2f), 0, Pal.Moss, 0.2f, 52)
                    .Cone(V(-0.36f, 0.12f, 0.12f), 0.1f, 0.02f, 0.07f, 6, Pal.GlowTeal).Cone(V(-0.38f, 0.26f, 0.05f), 0.08f, 0.02f, 0.06f, 6, Pal.GlowTeal))
            },
            bushes = new[] { Cattails("Cattails A", 53, 7), Cattails("Cattails B", 54, 4), Shape("Burdock", k =>
            {
                for (int i = 0; i < 6; i++) k.At(Vector3.zero, V(0f, i * 60f, 0f)).Sheet(i % 2 == 0 ? Pal.SickLeaf : Pal.SickLeafDark, V(0, 0, 0), V(0.22f, 0.24f, 0.3f), V(0.12f, 0.2f, 0.62f), V(-0.12f, 0.2f, 0.62f), V(-0.22f, 0.24f, 0.3f));
                k.Reset();
            }) },
            grass = new[] { Blades("Sedge A", 55, Pal.Sedge, 8, 0.5f, 0.032f), Blades("Sedge B", 56, Pal.SedgeDark, 9, 0.42f, 0.034f), Blades("Sedge C", 57, Pal.SickLeaf, 6, 0.6f, 0.03f) },
            flowers = new[] { Mushrooms("Glow Mushrooms", Pal.GlowTeal, Pal.Linen), Flower("Marsh Marigold", Pal.Marigold), Blades("Cotton Grass", 58, Pal.SedgeDark, 5, 0.5f, 0.02f, Pal.White) },
            hazards = new[] { Blob("Mire A", 61), Blob("Mire B", 62), Blob("Mire C", 63) },
            landmark = Shape("Sunk Cross", k => k
                .At(Vector3.zero, V(9f, 0f, -11f)).Box(V(0, 0.95f, 0), V(0.24f, 2.3f, 0.2f), Pal.Wood).Box(V(0, 1.5f, 0), V(1.15f, 0.22f, 0.18f), Pal.Wood)
                .Box(V(-0.4f, 1.12f, 0.02f), V(0.2f, 0.75f, 0.05f), Pal.Linen).Box(V(0.4f, 1.18f, 0.02f), V(0.2f, 0.62f, 0.05f), Pal.Linen).Box(V(-0.4f, 0.84f, 0.02f), V(0.21f, 0.12f, 0.06f), Pal.Red).Box(V(0.4f, 0.96f, 0.02f), V(0.21f, 0.12f, 0.06f), Pal.Red).Box(V(0, 1.5f, 0.02f), V(0.95f, 0.24f, 0.2f), Pal.Linen)
                .Reset().Ball(V(0, 0.02f, 0), V(0.75f, 0.24f, 0.65f), 1, Pal.Mud, 0.15f, 64, Pal.Moss).Ball(V(0.1f, 0.6f, 0.05f), V(0.2f, 0.12f, 0.18f), 0, Pal.Moss, 0.2f, 65))
        };

        Mesh Willow(string name, int seed, float height) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
            k.Tube(V(0, -0.2f, 0), V(0.12f, height * 0.6f, 0), 0.34f, 0.2f, 7, Pal.TrunkDark);
            for (int i = 0; i < 4; i++) k.Tube(V(0f, 0.15f, 0f), Around(i * 90f + 20f) * V(0f, -0.1f, 0.7f), 0.14f, 0.02f, 4, Pal.TrunkDark);
            k.Ball(V(0.12f, height * 0.82f, 0), V(0.95f, 0.5f, 0.95f), 1, Pal.SickLeafDark, 0.12f, seed, Pal.SickLeaf);
            for (int i = 0; i < 17; i++)
            {
                var from = V(0.12f, height * 0.8f + R(-0.1f, 0.1f), 0) + Around(i * 21.2f) * V(0, 0, R(0.7f, 0.95f));
                var to = from + Around(i * 21.2f) * V(0, -height * R(0.38f, 0.62f), R(0.12f, 0.3f));
                k.Tube(from, to, 0.13f, 0.02f, 4, i % 2 == 0 ? Pal.SickLeaf : Pal.SickLeafDark);
            }
        });

        Mesh Cattails(string name, int seed, int count) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            float R(float min, float max) => min + (max - min) * (float)random.NextDouble();
            for (int i = 0; i < count; i++)
            {
                var at = Around(R(0f, 360f)) * V(0, 0, R(0.05f, 0.38f));
                var tip = at + V(R(-0.12f, 0.12f), R(1f, 1.45f), R(-0.12f, 0.12f));
                k.Tube(at, tip, 0.022f, 0.012f, 4, Pal.Sedge).Tube(Vector3.Lerp(at, tip, 0.76f), Vector3.Lerp(at, tip, 0.95f), 0.055f, 0.05f, 5, Pal.Reed);
                k.Tube(at, at + Around(i * 73f) * V(0, R(0.6f, 0.9f), 0.3f), 0.035f, 0.003f, 3, Pal.SedgeDark);
            }
        });

        Mesh Mushrooms(string name, Pal cap, Pal stem) => Shape(name, k =>
        {
            foreach (var (x, z, h) in new[] { (0f, 0f, 0.2f), (0.14f, 0.06f, 0.13f), (-0.1f, 0.11f, 0.1f) })
                k.Cone(V(x, 0, z), 0.025f, 0.02f, h, 5, stem).Cone(V(x, h - 0.01f, z), h * 0.42f, 0.015f, h * 0.42f, 6, cap);
        });

        // ---------- Крижані Карпати ----------

        BiomeArt FrostWorld() => new BiomeArt
        {
            trees = new[]
            {
                SnowSpruce("Snow Spruce A", 3.7f, 1.2f, 4, 71), SnowSpruce("Snow Spruce B", 4.4f, 1.3f, 5, 72), SnowSpruce("Snow Spruce C", 2.8f, 1.05f, 3, 73), SnowSpruce("Snow Spruce D", 3.3f, 0.95f, 4, 74),
                Shape("Frozen Tree", k => Bare(k, 75, 2.5f, Pal.Birch, 6, tip => k.Ball(tip, V(0.13f, 0.09f, 0.13f), 0, Pal.Snow, 0.2f, 76)))
            },
            rocks = new[]
            {
                SnowRock("Snow Rock A", 77, V(0.8f, 0.6f, 0.7f)), SnowRock("Snow Rock B", 78, V(0.65f, 0.85f, 0.6f)), SnowRock("Snow Rock C", 79, V(1f, 0.45f, 0.75f))
            },
            stumps = new[]
            {
                Shape("Ice Cluster", k =>
                {
                    for (int i = 0; i < 5; i++) k.Tube(Around(i * 72f) * V(0, -0.05f, 0.14f), Around(i * 72f + 12f) * V(0, 0.6f + i % 3 * 0.22f, 0.3f), 0.14f, 0.01f, 5, i % 2 == 0 ? Pal.Ice : Pal.IceDark);
                    k.Tube(Vector3.zero, V(0.04f, 1.15f, 0), 0.17f, 0.01f, 5, Pal.Ice);
                }),
                Shape("Snow Stump", k => k.Cone(V(0, -0.1f, 0), 0.44f, 0.34f, 0.46f, 7, Pal.TrunkDark).Ball(V(0, 0.38f, 0), V(0.4f, 0.13f, 0.4f), 1, Pal.Snow, 0.08f, 80))
            },
            bushes = new[]
            {
                Shape("Snow Mound", k => k.Ball(V(0, 0.02f, 0), V(0.7f, 0.26f, 0.55f), 1, Pal.Snow, 0.08f, 81).Ball(V(0.5f, 0f, 0.2f), V(0.36f, 0.16f, 0.32f), 1, Pal.SnowShade, 0.08f, 82)),
                Shape("Frozen Berries", k =>
                {
                    k.Ball(V(0, 0.24f, 0), V(0.4f, 0.34f, 0.4f), 1, Pal.PineDark, 0.14f, 83, Pal.Snow);
                    for (int i = 0; i < 8; i++) k.Ball(Quaternion.Euler(-28f, i * 45f, 0f) * V(0, 0, 0.42f) + V(0, 0.2f, 0), Vector3.one * 0.05f, 0, Pal.FlowerRed);
                }),
                Shape("Young Spruce", k => k.Cone(V(0, 0.05f, 0), 0.36f, 0.01f, 0.5f, 6, Pal.Pine, Pal.PineDark).Cone(V(0, 0.32f, 0), 0.25f, 0.01f, 0.42f, 6, Pal.Snow, Pal.PineDark))
            },
            grass = new[] { Blades("Frost Grass A", 84, Pal.DryGrass, 6, 0.36f, 0.026f), Blades("Frost Grass B", 85, Pal.SnowShade, 6, 0.3f, 0.028f), Blades("Frost Grass C", 86, Pal.DryGrass, 5, 0.44f, 0.022f, Pal.Snow) },
            flowers = new[]
            {
                Shape("Ice Crystals", k => { for (int i = 0; i < 4; i++) k.Gem(Around(i * 90f) * V(0, 0.08f, 0.12f), V(0.07f, 0.24f + i % 2 * 0.1f, 0.07f), i == 0 ? Pal.GlowIce : Pal.Ice); }),
                Flower("Snowdrop", Pal.Snow), Flower("Edelweiss", Pal.FlowerBlue)
            },
            hazards = new[] { Blob("Ice A", 91), Blob("Ice B", 92), Blob("Ice C", 93) },
            landmark = Shape("Ice Spire", k =>
            {
                k.Tube(V(0, -0.1f, 0), V(0.1f, 2.7f, 0), 0.5f, 0.02f, 6, Pal.Ice);
                for (int i = 0; i < 6; i++) k.Tube(Around(i * 60f) * V(0, -0.1f, 0.3f), Around(i * 60f + 10f) * V(0, 1f + i % 3 * 0.35f, 0.62f), 0.2f, 0.01f, 5, i % 2 == 0 ? Pal.IceDark : Pal.Ice);
                k.Gem(V(0.05f, 1.1f, 0.42f), V(0.2f, 0.4f, 0.2f), Pal.GlowIce).Ball(V(0, 0f, 0), V(0.85f, 0.2f, 0.8f), 1, Pal.Snow, 0.1f, 94);
            })
        };

        Mesh SnowSpruce(string name, float height, float width, int layers, int seed) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            k.Cone(V(0, -0.2f, 0), 0.2f, 0.12f, 1.1f, 6, Pal.TrunkDark);
            for (int i = 0; i < layers; i++)
            {
                float t = (float)i / layers, step = height / layers * 1.25f, r = Mathf.Lerp(width, width * 0.38f, t);
                k.At(V(0f, 0.6f + t * (height - 0.9f), 0f), V((float)random.NextDouble() * 6f - 3f, (float)random.NextDouble() * 90f, 0f));
                k.Cone(Vector3.zero, r, 0.02f, step, 7, i % 2 == 0 ? Pal.Pine : Pal.PineDark, Pal.PineDark);
                // Сніг лежить на верхівці кожного ярусу.
                k.Cone(V(0, step * 0.4f, 0), r * 0.64f, 0.02f, step * 0.64f, 7, Pal.Snow, Pal.SnowShade);
            }
            k.Reset();
        });

        Mesh SnowRock(string name, int seed, Vector3 size) => Shape(name, k => k
            .Ball(V(0, size.y * 0.4f, 0), size, 1, Pal.Stone, 0.14f, seed, Pal.Snow).Ball(V(0, size.y * 1.02f, 0), V(size.x * 0.62f, size.y * 0.3f, size.z * 0.62f), 1, Pal.Snow, 0.08f, seed + 3)
            .Ball(V(size.x * 0.8f, 0.05f, 0.3f), size * 0.4f, 0, Pal.SnowShade, 0.2f, seed + 5));

        // ---------- Пекельне згарище ----------

        BiomeArt AshesWorld() => new BiomeArt
        {
            trees = new[]
            {
                Charred("Charred A", 101, 2.7f, 6), Charred("Charred B", 102, 2.1f, 4), Charred("Charred C", 103, 3.3f, 7), Charred("Charred D", 104, 1.6f, 3),
                Shape("Broken Trunk", k => k.Cone(V(0, -0.2f, 0), 0.34f, 0.27f, 1.7f, 7, Pal.Char, Pal.GlowLava).Tube(V(0.1f, 1.4f, 0), V(0.22f, 1.95f, 0.05f), 0.1f, 0.01f, 4, Pal.Char).Tube(V(-0.12f, 1.4f, 0.06f), V(-0.2f, 1.75f, 0.1f), 0.09f, 0.01f, 4, Pal.Char)
                    .Gem(V(0.2f, 0.7f, 0.25f), V(0.07f, 0.5f, 0.07f), Pal.GlowLava))
            },
            rocks = new[] { Basalt("Basalt A", 105, 5), Basalt("Basalt B", 106, 3), Shape("Slag", k => k.Ball(V(0, 0.2f, 0), V(0.8f, 0.46f, 0.66f), 1, Pal.Basalt, 0.2f, 107, Pal.BasaltLight).Gem(V(0.3f, 0.35f, 0.44f), V(0.34f, 0.12f, 0.12f), Pal.GlowLava).Gem(V(-0.42f, 0.24f, 0.36f), V(0.12f, 0.3f, 0.1f), Pal.GlowLava)) },
            stumps = new[]
            {
                Shape("Burning Stump", k => k.Cone(V(0, -0.1f, 0), 0.44f, 0.34f, 0.5f, 7, Pal.Char, Pal.GlowLava).Gem(V(0, 0.62f, 0), V(0.26f, 0.5f, 0.26f), Pal.GlowFlame).Gem(V(0.13f, 0.52f, 0.05f), V(0.16f, 0.3f, 0.16f), Pal.GlowCore)),
                Shape("Bones", k =>
                {
                    k.Ball(V(0, 0.18f, 0.35f), V(0.24f, 0.22f, 0.26f), 1, Pal.Bone, 0.05f, 108).Gem(V(0.09f, 0.2f, 0.58f), V(0.09f, 0.1f, 0.08f), Pal.Black).Gem(V(-0.09f, 0.2f, 0.58f), V(0.09f, 0.1f, 0.08f), Pal.Black);
                    for (int i = 0; i < 4; i++) foreach (int side in Sides) k.Tube(V(0, 0.08f, -i * 0.2f), V(side * 0.32f, 0.38f - i * 0.05f, -0.04f - i * 0.2f), 0.045f, 0.012f, 4, Pal.Bone);
                    k.Tube(V(0, 0.08f, 0.2f), V(0, 0.06f, -0.75f), 0.06f, 0.03f, 5, Pal.Bone);
                })
            },
            bushes = new[]
            {
                Shape("Ember Heap", k =>
                {
                    k.Ball(V(0, 0.02f, 0), V(0.5f, 0.18f, 0.46f), 1, Pal.AshDark, 0.18f, 109);
                    for (int i = 0; i < 6; i++) k.Gem(Around(i * 60f) * V(0, 0.15f, 0.2f + i % 2 * 0.12f), V(0.13f, 0.1f, 0.13f), i % 2 == 0 ? Pal.GlowLava : Pal.GlowRed);
                }),
                Shape("Thorn", k => { for (int i = 0; i < 8; i++) k.Tube(V(0, 0.02f, 0), Around(i * 45f) * V(0, 0.5f + i % 3 * 0.14f, 0.42f), 0.04f, 0.004f, 3, Pal.Char); }),
                Shape("Ash Drift", k => k.Ball(V(0, 0f, 0), V(0.72f, 0.18f, 0.5f), 1, Pal.Ash, 0.1f, 110).Ball(V(0.45f, 0f, 0.2f), V(0.36f, 0.12f, 0.32f), 1, Pal.AshDark, 0.1f, 111))
            },
            grass = new[] { Blades("Burnt Grass A", 112, Pal.Char, 6, 0.34f, 0.028f), Blades("Burnt Grass B", 113, Pal.AshDark, 7, 0.3f, 0.03f), Blades("Burnt Grass C", 114, Pal.Char, 5, 0.4f, 0.026f, Pal.GlowLava) },
            flowers = new[]
            {
                Shape("Small Flame", k => k.Gem(V(0, 0.16f, 0), V(0.14f, 0.34f, 0.14f), Pal.GlowFlame).Gem(V(0.05f, 0.1f, 0.05f), V(0.09f, 0.2f, 0.09f), Pal.GlowCore)),
                Flower("Ash Poppy", Pal.FlowerRed), Mushrooms("Ember Mushrooms", Pal.GlowLava, Pal.AshDark)
            },
            hazards = new[] { Blob("Lava A", 121), Blob("Lava B", 122), Blob("Lava C", 123) },
            // Від згорілої хати лишився тільки комин.
            landmark = Shape("Chimney", k =>
            {
                k.Box(V(0, 0.42f, 0), V(1.25f, 0.95f, 0.95f), Pal.BrickDark).Box(V(0, 0.36f, 0.42f), V(0.56f, 0.5f, 0.2f), Pal.Black).Gem(V(0, 0.28f, 0.5f), V(0.36f, 0.34f, 0.14f), Pal.GlowLava);
                k.Cone(V(0, 0.86f, -0.1f), 0.5f, 0.34f, 0.5f, 4, Pal.Brick).Box(V(0, 1.75f, -0.1f), V(0.48f, 1.1f, 0.46f), Pal.Brick, V(0, 45f, 0)).Box(V(0.05f, 2.3f, -0.1f), V(0.58f, 0.16f, 0.56f), Pal.BrickDark, V(0, 45f, 4f));
                for (int i = 0; i < 5; i++) k.Box(Around(i * 75f + 30f) * V(0, 0.08f, 0.92f), V(0.3f, 0.17f, 0.18f), i % 2 == 0 ? Pal.Brick : Pal.BrickDark, V(0, i * 50f, 12f));
                k.Tube(V(-0.9f, 0.05f, 0.4f), V(0.5f, 0.24f, 0.95f), 0.1f, 0.07f, 5, Pal.Char, Pal.GlowLava);
            })
        };

        Mesh Charred(string name, int seed, float height, int branches) => Shape(name, k =>
        {
            int i = 0;
            Bare(k, seed, height, Pal.Char, branches, tip => { if (i++ % 3 == 0) k.Gem(tip, V(0.1f, 0.16f, 0.1f), Pal.GlowLava); });
            for (int c = 0; c < 3; c++) k.Gem(Around(c * 125f) * V(0, 0.35f + c * 0.3f, 0.2f), V(0.06f, 0.36f, 0.06f), Pal.GlowLava);
        });

        Mesh Basalt(string name, int seed, int columns) => Shape(name, k =>
        {
            var random = new System.Random(seed);
            for (int i = 0; i < columns; i++)
                k.At(Around(i * 360f / columns) * V(0, 0, i == 0 ? 0f : 0.42f), V(0, i * 17f, 0)).Cone(V(0, -0.1f, 0), 0.32f, 0.3f, 0.55f + (float)random.NextDouble() * 0.8f, 6, i % 2 == 0 ? Pal.Basalt : Pal.Char, Pal.BasaltLight);
            k.Reset().Gem(V(0.2f, 0.12f, 0.6f), V(0.4f, 0.12f, 0.1f), Pal.GlowLava);
        });

        // ---------- Брама ----------

        void BuildGate()
        {
            var gate = new GameObject("Gate");
            Part(gate.transform, "Gate", "Arch", Vector3.zero, k =>
            {
                foreach (int side in Sides)
                {
                    k.Box(V(side * 1.55f, 0.5f, 0), V(0.72f, 1.1f, 0.72f), Pal.StoneDark, V(0, 6f * side, 0)).Box(V(side * 1.6f, 1.45f, 0), V(0.6f, 0.95f, 0.6f), Pal.Stone, V(0, -8f * side, 0)).Box(V(side * 1.45f, 2.2f, 0), V(0.58f, 0.7f, 0.56f), Pal.StoneDark, V(0, 5f, side * 16f));
                    k.Ball(V(side * 1.75f, 0.12f, 0.4f), V(0.42f, 0.24f, 0.36f), 0, Pal.Stone, 0.2f, 130 + side).Ball(V(side * 1.7f, 1.02f, 0.1f), V(0.34f, 0.12f, 0.36f), 0, Pal.Moss, 0.2f, 132 + side);
                    // Різьблені знаки світяться навіть тоді, коли брама спить.
                    k.Gem(V(side * 1.55f, 0.62f, 0.38f), V(0.14f, 0.3f, 0.05f), Pal.GlowGold).Gem(V(side * 1.58f, 1.5f, 0.32f), V(0.12f, 0.26f, 0.05f), Pal.GlowGold);
                }
                for (int i = -2; i <= 2; i++)
                    k.Box(V(i * 0.56f, 2.92f - Mathf.Abs(i) * Mathf.Abs(i) * 0.13f, 0), V(0.58f, 0.56f, 0.6f), i % 2 == 0 ? Pal.Stone : Pal.StoneLight, V(0, 0, -i * 17f));
                k.Gem(V(0, 2.96f, 0.32f), V(0.26f, 0.36f, 0.08f), Pal.GlowGold);
                k.Cone(V(0, -0.05f, 0), 1.9f, 1.75f, 0.13f, 12, Pal.StoneDark, Pal.Stone);
            });
            Swirl(gate.transform, "Swirl", 5, 0f);
            Swirl(gate.transform, "Swirl Inner", 3, 0.06f);
            AddLight(gate.transform, V(0, 1.6f, 1.2f), Color.white, 26f, 11f, false).enabled = false;
            art.gate = Save(gate);
        }

        /// <summary>Спіральний вир у площині XY. Колір дає MaterialPropertyBlock.</summary>
        void Swirl(Transform parent, string name, int arms, float forward)
        {
            const int steps = 20;
            var points = new Vector3[arms * (steps + 1) * 2];
            var colors = new Color[points.Length];
            var triangles = new System.Collections.Generic.List<int>();
            for (int arm = 0, p = 0; arm < arms; arm++)
                for (int i = 0; i <= steps; i++, p += 2)
                {
                    float t = (float)i / steps, angle = arm * Mathf.PI * 2f / arms + t * 3.4f;
                    float width = Mathf.Lerp(0.25f, 2.1f, t) / arms;
                    for (int edge = 0; edge < 2; edge++)
                    {
                        float a = angle + edge * width;
                        points[p + edge] = V(Mathf.Cos(a), Mathf.Sin(a), 0f) * t;
                        colors[p + edge] = new Color(1f, 1f, 1f, edge == 0 ? Mathf.Sin(t * Mathf.PI) * 0.9f + 0.1f : 0.12f);
                    }
                    if (i < steps) triangles.AddRange(new[] { p, p + 1, p + 2, p + 1, p + 3, p + 2 });
                }
            var mesh = new Mesh { name = "Gate " + name, vertices = points, colors = colors, uv = new Vector2[points.Length], triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = V(0, 1.42f, forward);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(mesh);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = art.glowAdd;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------- Нетля ----------

        GameObject Moth()
        {
            var m = NewModel("Moth");
            m.visual.localPosition = V(0, 1.15f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Ball(V(0, 0, 0.06f), V(0.13f, 0.14f, 0.18f), 1, Pal.FurLight, 0.06f, 170).Tube(V(0, 0, -0.06f), V(0, -0.08f, -0.42f), 0.12f, 0.03f, 6, Pal.Fur);
                Eyes(k, V(0, 0.05f, 0.21f), 0.075f, 0.075f, Pal.GlowPurple);
                foreach (int side in Sides) k.Tube(V(side * 0.05f, 0.11f, 0.16f), V(side * 0.2f, 0.34f, 0.32f), 0.022f, 0.012f, 4, Pal.Bone).Gem(V(side * 0.2f, 0.35f, 0.33f), V(0.07f, 0.09f, 0.07f), Pal.Bone);
            });
            foreach (int side in Sides)
                Part(m, side < 0 ? "WingL" : "WingR", V(side * 0.08f, 0.05f, 0), k =>
                {
                    k.Sheet(Pal.Bone, V(0, 0, 0.12f), V(side * 0.52f, 0.05f, 0.34f), V(side * 0.66f, 0.03f, 0.02f), V(0, 0, -0.08f));
                    k.Sheet(Pal.FurLight, V(0, 0, -0.04f), V(side * 0.5f, 0.01f, -0.06f), V(side * 0.36f, 0, -0.42f), V(side * 0.08f, 0, -0.3f));
                    k.Gem(V(side * 0.42f, 0.06f, 0.14f), V(0.13f, 0.03f, 0.13f), Pal.GlowPurple);
                }, false);
            return SaveEnemy(m.root);
        }

        // ---------- Нечисть болота ----------

        GameObject Leech()
        {
            var m = NewModel("Leech");
            Part(m, "Body", V(0, 0.2f, 0), k => k.Ball(Vector3.zero, V(0.2f, 0.18f, 0.3f), 1, Pal.Leech, 0.05f, 140, Pal.LeechLight).Ball(V(0, 0.02f, -0.2f), V(0.17f, 0.15f, 0.2f), 1, Pal.LeechLight, 0.05f, 141));
            Part(m, "Head", V(0, 0.22f, 0.2f), k =>
            {
                k.Tube(Vector3.zero, V(0, 0.1f, 0.3f), 0.17f, 0.2f, 7, Pal.Leech).Tube(V(0, 0.1f, 0.29f), V(0, 0.115f, 0.34f), 0.15f, 0.13f, 7, Pal.Black);
                for (int i = 0; i < 6; i++) k.Tube(V(0, 0.115f, 0.33f) + Quaternion.Euler(0, 0, i * 60f) * V(0, 0.13f, 0), V(0, 0.115f, 0.4f) + Quaternion.Euler(0, 0, i * 60f) * V(0, 0.06f, 0), 0.03f, 0.003f, 3, Pal.Bone);
                Eyes(k, V(0, 0.26f, 0.2f), 0.09f, 0.07f, Pal.GlowGreen);
            });
            Part(m, "Tail", V(0, 0.2f, -0.28f), k => k.Tube(Vector3.zero, V(0, -0.04f, -0.32f), 0.15f, 0.11f, 6, Pal.Leech).Tube(V(0, -0.04f, -0.32f), V(0, -0.1f, -0.66f), 0.11f, 0.02f, 6, Pal.LeechLight));
            return SaveEnemy(m.root);
        }

        GameObject Drowned()
        {
            var m = NewModel("Drowned");
            Part(m, "Body", V(0, 0.42f, 0), k =>
            {
                k.Ball(V(0, 0.34f, 0.02f), V(0.42f, 0.42f, 0.38f), 1, Pal.Drowned, 0.05f, 142);
                k.Cone(V(0, 0f, 0), 0.4f, 0.36f, 0.26f, 8, Pal.Linen).Cone(V(0, 0.52f, 0), 0.4f, 0.2f, 0.22f, 8, Pal.DrownedDark);
                k.Ball(V(0, 0.9f, 0.08f), V(0.25f, 0.25f, 0.24f), 1, Pal.Drowned, 0.05f, 143).Box(V(0, 0.79f, 0.29f), V(0.2f, 0.1f, 0.08f), Pal.Black);
                Eyes(k, V(0, 0.93f, 0.3f), 0.1f, 0.09f, Pal.GlowTeal);
                for (int i = 0; i < 7; i++) k.Tube(V(0, 1.1f, 0) + Around(i * 51f) * V(0, 0, 0.12f), V(0, 0.55f + i % 3 * 0.12f, 0) + Around(i * 51f + 12f) * V(0, 0, 0.36f), 0.055f, 0.008f, 3, i % 2 == 0 ? Pal.Kelp : Pal.SickLeafDark);
                k.Tube(V(-0.36f, 0.6f, 0.1f), V(0.3f, 0.12f, 0.36f), 0.045f, 0.04f, 4, Pal.Kelp);
            });
            foreach (int side in Sides)
            {
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.18f, 0.46f, 0), k => k.Tube(Vector3.zero, V(0, -0.38f, 0), 0.13f, 0.11f, 6, Pal.MudDark).Box(V(0, -0.42f, 0.06f), V(0.2f, 0.09f, 0.3f), Pal.DrownedDark));
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.4f, 0.96f, 0.05f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 0.06f, -0.16f, 0.48f), 0.12f, 0.1f, 6, Pal.Drowned).Ball(V(side * 0.06f, -0.18f, 0.55f), Vector3.one * 0.13f, 0, Pal.DrownedDark);
                    k.Tube(V(side * 0.04f, -0.1f, 0.3f), V(side * 0.05f, -0.46f, 0.32f), 0.045f, 0.005f, 3, Pal.Kelp);
                });
            }
            return SaveEnemy(m.root);
        }

        GameObject Vodianyk()
        {
            var m = NewModel("Vodianyk");
            Part(m, "Body", V(0, 0.55f, 0), k =>
            {
                k.Ball(V(0, 0.85f, 0), V(1.25f, 1.05f, 1.1f), 2, Pal.Vodianyk, 0.05f, 144, Pal.VodianykDark).Ball(V(0, 0.68f, 0.42f), V(0.95f, 0.78f, 0.78f), 1, Pal.VodianykBelly, 0.04f, 145);
                k.Ball(V(0, 1.85f, 0.3f), V(0.82f, 0.58f, 0.7f), 1, Pal.Vodianyk, 0.04f, 146, Pal.VodianykDark);
                k.Box(V(0, 1.62f, 0.92f), V(1.05f, 0.12f, 0.2f), Pal.Black);
                foreach (int side in Sides)
                {
                    k.Ball(V(side * 0.42f, 2.28f, 0.5f), Vector3.one * 0.26f, 1, Pal.Vodianyk).Ball(V(side * 0.42f, 2.31f, 0.62f), Vector3.one * 0.2f, 1, Pal.GlowYellow).Gem(V(side * 0.42f, 2.31f, 0.82f), V(0.2f, 0.1f, 0.06f), Pal.Black);
                    k.Tube(V(side * 0.2f, 1.75f, 0.95f), V(side * 0.95f, 1.35f, 1f), 0.1f, 0.01f, 5, Pal.Kelp);
                }
                for (int i = -3; i <= 3; i++) k.Tube(V(i * 0.15f, 1.56f, 0.86f), V(i * 0.2f, 0.62f + Mathf.Abs(i) * 0.14f, 1.12f), 0.15f, 0.015f, 5, i % 2 == 0 ? Pal.Kelp : Pal.SickLeaf);
                // Вінець з очерету та латаття.
                k.Cone(V(0, 2.32f, 0.1f), 0.56f, 0.6f, 0.12f, 9, Pal.Sedge);
                for (int i = 0; i < 9; i++) k.Tube(V(0, 2.4f, 0.1f) + Around(i * 40f) * V(0, 0, 0.52f), V(0, 2.82f + i % 2 * 0.24f, 0.1f) + Around(i * 40f) * V(0, 0, 0.66f), 0.07f, 0.05f, 5, i % 2 == 0 ? Pal.Reed : Pal.Sedge);
                k.Gem(V(0, 2.46f, 0.74f), V(0.24f, 0.24f, 0.2f), Pal.FlowerWhite);
                for (int i = 0; i < 5; i++) k.Ball(Around(110f + i * 35f) * V(0, 1.1f + i % 2 * 0.35f, 0.98f), Vector3.one * 0.16f, 0, Pal.VodianykBelly);
            });
            foreach (int side in Sides)
            {
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 1.08f, 1.75f, 0.1f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 0.4f, -0.75f, 0.35f), 0.32f, 0.24f, 7, Pal.Vodianyk).Ball(V(side * 0.44f, -0.92f, 0.44f), V(0.3f, 0.26f, 0.32f), 1, Pal.VodianykDark);
                    for (int f = -1; f <= 1; f++) k.Tube(V(side * 0.44f + f * 0.14f, -1f, 0.65f), V(side * 0.46f + f * 0.26f, -1.12f, 1f), 0.09f, 0.02f, 4, Pal.VodianykBelly);
                });
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.62f, 0.62f, 0f), k => k.Tube(V(0, 0.1f, 0), V(side * 0.12f, -0.45f, 0.1f), 0.42f, 0.32f, 7, Pal.VodianykDark).Sheet(Pal.VodianykBelly, V(side * 0.12f, -0.5f, -0.1f), V(side * 0.12f + 0.42f, -0.55f, 0.62f), V(side * 0.12f, -0.55f, 0.85f), V(side * 0.12f - 0.42f, -0.55f, 0.62f)));
            }
            return SaveEnemy(m.root);
        }

        // ---------- Нечисть гір ----------

        GameObject Frostling()
        {
            var m = NewModel("Frostling");
            Part(m, "Body", V(0, 0.4f, 0), k =>
            {
                k.Ball(V(0, 0.3f, 0), V(0.4f, 0.4f, 0.34f), 1, Pal.Ice, 0.12f, 150, Pal.Snow).Ball(V(0, 0.76f, 0.06f), V(0.25f, 0.23f, 0.24f), 1, Pal.IceDark, 0.1f, 151, Pal.Snow);
                for (int i = 0; i < 5; i++) k.Tube(V((i - 2) * 0.13f, 0.5f, -0.18f), V((i - 2) * 0.24f, 1.02f - Mathf.Abs(i - 2) * 0.16f, -0.44f), 0.09f, 0.005f, 4, i % 2 == 0 ? Pal.Ice : Pal.GlowIce);
                Eyes(k, V(0, 0.79f, 0.28f), 0.1f, 0.09f, Pal.GlowBlue);
                for (int i = -1; i <= 1; i++) k.Tube(V(i * 0.09f, 0.64f, 0.24f), V(i * 0.1f, 0.42f - (1 - Mathf.Abs(i)) * 0.1f, 0.3f), 0.05f, 0.004f, 4, Pal.Snow);
            });
            foreach (int side in Sides)
            {
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.2f, 0.42f, 0), k => k.Tube(Vector3.zero, V(0, -0.38f, 0.02f), 0.13f, 0.17f, 5, Pal.IceDark));
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.38f, 0.86f, 0.02f), k => k.Ball(Vector3.zero, Vector3.one * 0.15f, 0, Pal.Snow).Tube(Vector3.zero, V(side * 0.16f, -0.34f, 0.2f), 0.1f, 0.14f, 5, Pal.Ice)
                    .Tube(V(side * 0.16f, -0.34f, 0.2f), V(side * 0.18f, -0.5f, 0.5f), 0.12f, 0.005f, 4, Pal.GlowIce));
            }
            return SaveEnemy(m.root);
        }

        GameObject SnowWisp()
        {
            var m = NewModel("Snow Wisp");
            m.visual.localPosition = V(0, 0.8f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Ball(Vector3.zero, V(0.2f, 0.22f, 0.2f), 1, Pal.Snow, 0.08f, 152);
                k.Tube(V(0, -0.08f, -0.05f), V(0, -0.5f, -0.24f), 0.17f, 0.01f, 6, Pal.SnowShade);
                Eyes(k, V(0, 0.04f, 0.18f), 0.075f, 0.075f, Pal.GlowBlue);
                k.Tube(V(0.06f, 0.18f, 0), V(0.12f, 0.4f, -0.08f), 0.05f, 0.004f, 4, Pal.Ice).Tube(V(-0.06f, 0.18f, 0), V(-0.12f, 0.4f, -0.08f), 0.05f, 0.004f, 4, Pal.Ice);
            });
            Part(m, "Ring", Vector3.zero, k => { for (int i = 0; i < 6; i++) k.Gem(Around(i * 60f) * V(0, Mathf.Sin(i * 2f) * 0.12f, 0.4f), V(0.08f, 0.18f, 0.08f), i % 2 == 0 ? Pal.GlowIce : Pal.Ice); }, false);
            return SaveEnemy(m.root);
        }

        GameObject Khuha()
        {
            var m = NewModel("Khuha");
            m.visual.localPosition = V(0, 0.4f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Cone(V(0, 0.2f, 0), 0.82f, 0.26f, 1.5f, 11, Pal.Snow, Pal.IceDark);
                for (int i = 0; i < 11; i++)
                {
                    var direction = Around(i * 32.7f) * Vector3.forward;
                    k.Tube(direction * 0.66f + V(0, 0.35f, 0), direction * 0.94f + V(0, i % 2 == 0 ? -0.35f : -0.12f, 0), 0.18f, 0.01f, 4, i % 2 == 0 ? Pal.Ice : Pal.SnowShade);
                }
                k.Cone(V(0, 1.42f, 0), 0.5f, 0.2f, 0.3f, 9, Pal.SnowShade).Ball(V(0, 2.02f, 0.04f), V(0.27f, 0.31f, 0.26f), 1, Pal.Ice);
                k.Ball(V(0, 2.12f, -0.07f), V(0.34f, 0.32f, 0.31f), 1, Pal.White, 0.06f, 153);
                foreach (int side in Sides)
                {
                    k.Tube(V(side * 0.25f, 2.1f, 0f), V(side * 0.62f, 1.25f, -0.25f), 0.15f, 0.02f, 5, Pal.White).Tube(V(side * 0.12f, 2.2f, -0.2f), V(side * 0.36f, 1.1f, -0.75f), 0.18f, 0.02f, 5, Pal.SnowShade);
                }
                Eyes(k, V(0, 2.05f, 0.29f), 0.1f, 0.11f, Pal.GlowBlue);
                k.Box(V(0, 1.86f, 0.27f), V(0.1f, 0.05f, 0.04f), Pal.IceDark);
                for (int i = -3; i <= 3; i++) k.Tube(V(i * 0.1f, 2.36f, 0.12f), V(i * 0.17f, 2.95f - Mathf.Abs(i) * 0.16f, 0.06f), 0.075f, 0.005f, 4, i % 2 == 0 ? Pal.GlowIce : Pal.Ice);
            });
            foreach (int side in Sides)
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.32f, 1.62f, 0.03f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 0.6f, -0.05f, 0.3f), 0.11f, 0.2f, 6, Pal.Snow).Tube(V(side * 0.58f, -0.05f, 0.29f), V(side * 0.74f, 0f, 0.42f), 0.06f, 0.05f, 5, Pal.Ice);
                    for (int f = -1; f <= 1; f++) k.Tube(V(side * 0.74f, f * 0.05f, 0.42f), V(side * 1f, f * 0.13f, 0.66f), 0.035f, 0.003f, 4, Pal.GlowIce);
                });
            Part(m, "Ring", V(0, 0.75f, 0), k => { for (int i = 0; i < 10; i++) k.Tube(Around(i * 36f) * V(0, Mathf.Sin(i * 1.9f) * 0.3f - 0.2f, 1.25f), Around(i * 36f + 10f) * V(0, Mathf.Sin(i * 1.9f) * 0.3f + 0.22f, 1.25f), 0.09f, 0.005f, 4, i % 2 == 0 ? Pal.GlowIce : Pal.Ice); }, false);
            return SaveEnemy(m.root);
        }

        // ---------- Нечисть згарища ----------

        GameObject Imp()
        {
            var m = NewModel("Imp");
            Part(m, "Body", V(0, 0.5f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.2f, 0.27f, 0.42f, 8, Pal.Imp).Cone(V(0, -0.06f, 0), 0.24f, 0.22f, 0.16f, 8, Pal.ImpDark);
                k.Ball(V(0, 0.64f, 0.05f), V(0.23f, 0.22f, 0.22f), 1, Pal.Imp, 0.05f, 160, Pal.ImpDark);
                // П'ятачок і роги.
                k.Tube(V(0, 0.58f, 0.2f), V(0, 0.57f, 0.38f), 0.1f, 0.085f, 7, Pal.SkinDark).Gem(V(0.035f, 0.57f, 0.39f), Vector3.one * 0.035f, Pal.Black).Gem(V(-0.035f, 0.57f, 0.39f), Vector3.one * 0.035f, Pal.Black);
                foreach (int side in Sides)
                {
                    k.Tube(V(side * 0.12f, 0.8f, 0.02f), V(side * 0.26f, 1f, 0f), 0.06f, 0.04f, 5, Pal.Bone).Tube(V(side * 0.26f, 1f, 0f), V(side * 0.2f, 1.2f, 0.08f), 0.04f, 0.004f, 5, Pal.Bone);
                    k.Tube(V(side * 0.2f, 0.66f, 0f), V(side * 0.4f, 0.72f, -0.06f), 0.055f, 0.005f, 4, Pal.ImpDark);
                }
                Eyes(k, V(0, 0.71f, 0.24f), 0.09f, 0.08f, Pal.GlowYellow);
                k.Tube(V(0, 0.05f, -0.2f), V(0.1f, 0.12f, -0.52f), 0.035f, 0.025f, 4, Pal.ImpDark).Tube(V(0.1f, 0.12f, -0.52f), V(0.06f, 0.42f, -0.68f), 0.025f, 0.02f, 4, Pal.ImpDark).Gem(V(0.06f, 0.47f, -0.7f), V(0.12f, 0.16f, 0.1f), Pal.GlowLava);
            });
            foreach (int side in Sides)
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.13f, 0.5f, 0), k => k.Tube(Vector3.zero, V(0, -0.24f, 0.08f), 0.11f, 0.07f, 5, Pal.ImpDark).Tube(V(0, -0.24f, 0.08f), V(0, -0.42f, -0.03f), 0.065f, 0.045f, 5, Pal.ImpDark).Box(V(0, -0.46f, 0f), V(0.1f, 0.08f, 0.13f), Pal.Black));
            Part(m, "ArmL", V(-0.27f, 0.88f, 0), k => k.Tube(Vector3.zero, V(-0.16f, -0.3f, 0.12f), 0.075f, 0.055f, 5, Pal.Imp).Ball(V(-0.17f, -0.33f, 0.13f), Vector3.one * 0.065f, 0, Pal.ImpDark));
            Part(m, "ArmR", V(0.27f, 0.88f, 0), k =>
            {
                k.Tube(Vector3.zero, V(0.14f, -0.22f, 0.24f), 0.075f, 0.055f, 5, Pal.Imp).Ball(V(0.15f, -0.24f, 0.27f), Vector3.one * 0.065f, 0, Pal.ImpDark);
                k.Tube(V(0.15f, -0.72f, 0.2f), V(0.15f, 0.44f, 0.36f), 0.025f, 0.025f, 4, Pal.TrunkDark).Box(V(0.15f, 0.44f, 0.36f), V(0.3f, 0.045f, 0.045f), Pal.Iron);
                for (int i = -1; i <= 1; i++) k.Tube(V(0.15f + i * 0.13f, 0.44f, 0.36f), V(0.15f + i * 0.13f, 0.74f, 0.4f), 0.025f, 0.003f, 4, i == 0 ? Pal.GlowLava : Pal.Iron);
            });
            return SaveEnemy(m.root);
        }

        GameObject Ashling()
        {
            var m = NewModel("Ashling");
            Part(m, "Body", Vector3.zero, k =>
            {
                k.Cone(V(0, 0.1f, 0), 0.4f, 0.24f, 0.5f, 8, Pal.AshDark, Pal.Char).Ball(V(0, 0.72f, 0.02f), V(0.33f, 0.3f, 0.31f), 1, Pal.Char, 0.12f, 161, Pal.Ash);
                for (int i = 0; i < 6; i++) k.Tube(Around(i * 60f) * V(0, 0.2f, 0.28f), Around(i * 60f) * V(0, 0.02f, 0.5f), 0.13f, 0.01f, 4, Pal.Char);
                // Жар просвічує крізь тріщини: скоро вибухне.
                for (int i = 0; i < 5; i++) k.Gem(Around(i * 72f + 36f) * V(0, 0.36f, 0.31f), V(0.09f, 0.3f, 0.07f), Pal.GlowLava);
                k.Gem(V(0.16f, 0.9f, 0.16f), V(0.09f, 0.16f, 0.08f), Pal.GlowLava).Gem(V(-0.18f, 0.6f, 0.2f), V(0.08f, 0.14f, 0.08f), Pal.GlowLava);
                Eyes(k, V(0, 0.74f, 0.3f), 0.12f, 0.11f, Pal.GlowCore);
                k.Gem(V(0, 1.12f, -0.02f), V(0.24f, 0.46f, 0.24f), Pal.GlowFlame).Gem(V(0.08f, 1.04f, 0.04f), V(0.13f, 0.26f, 0.13f), Pal.GlowCore);
            });
            return SaveEnemy(m.root);
        }

        GameObject Witch()
        {
            var m = NewModel("Witch");
            m.visual.localPosition = V(0, 0.55f, 0);
            Part(m, "Body", Vector3.zero, k =>
            {
                // Ступа.
                k.Cone(V(0, -0.35f, 0), 0.26f, 0.42f, 0.7f, 9, Pal.Wood, Pal.TrunkDark).Cone(V(0, 0.27f, 0), 0.45f, 0.45f, 0.09f, 9, Pal.TrunkDark).Cone(V(0, -0.2f, 0), 0.33f, 0.345f, 0.07f, 9, Pal.Iron);
                k.Cone(V(0, 0.2f, 0), 0.3f, 0.16f, 0.62f, 8, Pal.Hag).Box(V(0, 0.5f, 0.17f), V(0.24f, 0.36f, 0.06f), Pal.Linen, V(-13f, 0, 0));
                k.Ball(V(0, 0.98f, 0.06f), V(0.18f, 0.2f, 0.18f), 1, Pal.Upyr).Tube(V(0, 0.98f, 0.22f), V(0.01f, 0.91f, 0.42f), 0.055f, 0.01f, 5, Pal.UpyrDark);
                k.Ball(V(0, 1.05f, -0.02f), V(0.25f, 0.23f, 0.23f), 1, Pal.Red, 0.03f, 162).Tube(V(0, 0.84f, 0.14f), V(0.1f, 0.68f, 0.22f), 0.07f, 0.01f, 4, Pal.Red);
                foreach (int side in Sides) k.Tube(V(side * 0.15f, 0.95f, 0.1f), V(side * 0.26f, 0.56f, 0.12f), 0.06f, 0.01f, 4, Pal.Grey);
                Eyes(k, V(0, 1.02f, 0.23f), 0.075f, 0.065f, Pal.GlowPurple);
            });
            Part(m, "ArmL", V(-0.2f, 0.72f, 0.02f), k => k.Tube(Vector3.zero, V(-0.22f, -0.1f, 0.24f), 0.07f, 0.09f, 5, Pal.Hag).Ball(V(-0.26f, -0.1f, 0.3f), Vector3.one * 0.06f, 0, Pal.Upyr).Gem(V(-0.28f, 0.08f, 0.34f), V(0.16f, 0.22f, 0.16f), Pal.GlowPurple));
            Part(m, "ArmR", V(0.2f, 0.72f, 0.02f), k =>
            {
                k.Tube(Vector3.zero, V(0.24f, -0.14f, 0.08f), 0.07f, 0.09f, 5, Pal.Hag).Ball(V(0.27f, -0.15f, 0.08f), Vector3.one * 0.06f, 0, Pal.Upyr);
                k.Tube(V(0.24f, 0.55f, 0.24f), V(0.36f, -1f, -0.3f), 0.025f, 0.025f, 4, Pal.WoodLight);
                for (int i = 0; i < 6; i++) k.Tube(V(0.35f, -0.88f, -0.25f), V(0.4f, -1.3f, -0.42f) + Around(i * 60f) * V(0, 0, 0.12f), 0.05f, 0.015f, 3, Pal.Straw);
            });
            return SaveEnemy(m.root);
        }

        GameObject Zmii()
        {
            var m = NewModel("Zmii");
            Part(m, "Body", V(0, 1.25f, 0), k =>
            {
                k.Ball(Vector3.zero, V(1.05f, 0.95f, 1.45f), 2, Pal.Scale, 0.05f, 163, Pal.ScaleDark).Ball(V(0, -0.22f, 0.35f), V(0.8f, 0.75f, 1.15f), 1, Pal.ScaleBelly, 0.04f, 164);
                for (int i = 0; i < 6; i++) k.Tube(V(0, 0.78f - Mathf.Abs(i - 2) * 0.07f, 0.85f - i * 0.4f), V(0, 1.24f - Mathf.Abs(i - 2) * 0.12f, 0.62f - i * 0.4f), 0.17f, 0.01f, 4, Pal.ScaleDark);
                k.Gem(V(0, -0.1f, 1.48f), V(0.4f, 0.55f, 0.14f), Pal.GlowLava);
            });
            Head(m, "HeadL", V(-0.62f, 1.75f, 1f), -26f, 0.88f);
            Head(m, "Head", V(0, 1.95f, 1.1f), 0f, 1.08f);
            Head(m, "HeadR", V(0.62f, 1.75f, 1f), 26f, 0.88f);
            Part(m, "Tail", V(0, 1.1f, -1.2f), k => k.Tube(V(0, 0, 0.15f), V(0, -0.35f, -0.95f), 0.6f, 0.36f, 7, Pal.Scale).Tube(V(0, -0.35f, -0.95f), V(0.1f, -0.6f, -1.9f), 0.36f, 0.14f, 6, Pal.Scale)
                .Tube(V(0.1f, -0.6f, -1.9f), V(0.16f, -0.35f, -2.5f), 0.14f, 0.04f, 5, Pal.ScaleDark).Gem(V(0.17f, -0.28f, -2.62f), V(0.4f, 0.3f, 0.6f), Pal.GlowLava));
            foreach (int side in Sides)
            {
                Part(m, side < 0 ? "WingL" : "WingR", V(side * 0.7f, 1.95f, -0.1f), k =>
                {
                    k.Tube(Vector3.zero, V(side * 1.25f, 0.75f, -0.1f), 0.13f, 0.08f, 5, Pal.ScaleDark).Tube(V(side * 1.25f, 0.75f, -0.1f), V(side * 2.5f, 0.3f, -0.5f), 0.08f, 0.015f, 5, Pal.ScaleDark);
                    k.Sheet(Pal.Scale, V(0, 0, 0.05f), V(side * 1.25f, 0.75f, -0.1f), V(side * 1.35f, 0.1f, -1.35f), V(0, -0.1f, -1f));
                    k.Sheet(Pal.ScaleDark, V(side * 1.25f, 0.75f, -0.1f), V(side * 2.5f, 0.3f, -0.5f), V(side * 2.15f, 0.05f, -1.3f), V(side * 1.35f, 0.1f, -1.35f));
                });
                foreach (bool front in new[] { true, false })
                    Part(m, (side < 0 ? "LegL" : "LegR") + (front ? "" : "2"), V(side * 0.78f, 0.95f, front ? 0.7f : -0.65f), k =>
                    {
                        k.Tube(V(0, 0.12f, 0), V(side * 0.14f, -0.45f, 0.06f), 0.36f, 0.24f, 6, Pal.Scale).Tube(V(side * 0.14f, -0.45f, 0.06f), V(side * 0.14f, -0.88f, 0.02f), 0.22f, 0.2f, 6, Pal.ScaleDark);
                        for (int c = -1; c <= 1; c++) k.Tube(V(side * 0.14f + c * 0.12f, -0.86f, 0.12f), V(side * 0.14f + c * 0.16f, -0.93f, 0.46f), 0.08f, 0.01f, 4, Pal.Bone);
                    });
            }
            return SaveEnemy(m.root);
        }

        void Head(Model m, string name, Vector3 pivot, float yaw, float s) => Part(m, name, pivot, k =>
        {
            k.At(Vector3.zero, V(0, yaw, 0), s);
            k.Tube(V(0, -0.2f, -0.25f), V(0, 0.62f, 0.42f), 0.36f, 0.25f, 7, Pal.Scale).Tube(V(0, 0.62f, 0.42f), V(0, 1.1f, 0.72f), 0.25f, 0.2f, 7, Pal.Scale);
            for (int i = 0; i < 4; i++) k.Tube(V(0, 0.2f + i * 0.25f, 0f + i * 0.16f), V(0, 0.46f + i * 0.25f, -0.24f + i * 0.16f), 0.09f, 0.005f, 4, Pal.ScaleDark);
            k.Ball(V(0, 1.2f, 0.86f), V(0.31f, 0.27f, 0.34f), 1, Pal.Scale, 0.04f, 165, Pal.ScaleDark);
            k.Tube(V(0, 1.2f, 1.02f), V(0, 1.12f, 1.56f), 0.24f, 0.15f, 6, Pal.Scale).Tube(V(0, 1.02f, 0.92f), V(0, 0.9f, 1.42f), 0.18f, 0.1f, 6, Pal.ScaleBelly).Gem(V(0, 1.02f, 1.36f), V(0.2f, 0.12f, 0.4f), Pal.GlowFlame);
            foreach (int side in Sides)
            {
                k.Tube(V(side * 0.16f, 1.38f, 0.74f), V(side * 0.34f, 1.78f, 0.4f), 0.085f, 0.008f, 5, Pal.Bone).Tube(V(side * 0.1f, 1.08f, 1.5f), V(side * 0.1f, 0.92f, 1.52f), 0.035f, 0.004f, 3, Pal.Bone);
                k.Gem(V(side * 0.21f, 1.31f, 1.04f), V(0.1f, 0.13f, 0.18f), Pal.GlowYellow);
            }
            k.Reset();
        });
    }
}
