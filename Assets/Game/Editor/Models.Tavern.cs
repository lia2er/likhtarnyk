using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Шинок «Під ліхтарем» і ті, хто в ньому живе. Розставлено за Tavern.Stations і Tavern.Furniture.</summary>
    public sealed partial class Models
    {
        static readonly Color Warm = new Color(1f, 0.66f, 0.36f);

        void BuildTavern()
        {
            var room = new GameObject("Tavern");
            var windows = new[] { (V(-3.7f, 1.75f, 4.4f), 0f), (V(7.3f, 1.75f, -2.2f), 90f), (V(-7.3f, 1.75f, -1.6f), -90f) };
            Part(room.transform, "Tavern", "Room", Vector3.zero, k =>
            {
                Walls(k);
                Door(k, V(5.5f, 0, 4.4f));
                foreach (var (at, yaw) in windows) NightWindow(k, at, yaw);
            });
            Part(room.transform, "Tavern", "Day", Vector3.zero, k => { foreach (var (at, yaw) in windows) DayWindow(k, at, yaw); }, false).SetActive(false);
            Part(room.transform, "Tavern", "Furniture", Vector3.zero, k =>
            {
                Rug(k, V(0.9f, 0f, -1.1f), 1.95f, 1.15f);
                StoveShape(k, V(-5.9f, 0, 3f));
                Bar(k, V(-0.6f, 0, 2.55f));
                Board(k, V(2.9f, 1.55f, 4.3f));
                Table(k, V(-3.9f, 0, -2.1f));
                foreach (int side in Sides) Stool(k, V(-3.9f + side * 1.45f, 0, -2.1f), 0.4f);
                Stool(k, V(4.7f, 0, -2f), 0.42f);
                Lectern(k, V(6.4f, 0, 0.4f));
                Barrel(k, V(6.6f, 0, -3.6f), 1.05f);
                Barrel(k, V(-6.6f, 0, -3.8f), 0.9f);
                Barrel(k, V(-6.75f, 0, -2.75f), 0.75f);
                k.At(V(-6.62f, 0.94f, -3.8f), V(0, 25f, 0)).Ball(V(0, 0.2f, 0), V(0.3f, 0.26f, 0.3f), 1, Pal.Marigold, 0.05f, 201).Cone(V(0, 0.42f, 0), 0.04f, 0.02f, 0.12f, 5, Pal.Sedge).Reset();
            });

            var fire = new GameObject("Fire").transform;
            fire.SetParent(room.transform, false);
            fire.localPosition = V(-5.9f, 0.62f, 1.5f);
            Part(fire, "Tavern", "Flames", Vector3.zero, k => k.Gem(V(0, 0.12f, 0.12f), V(0.44f, 0.6f, 0.3f), Pal.GlowFlame).Gem(V(0.2f, 0.06f, 0.1f), V(0.28f, 0.4f, 0.24f), Pal.GlowFlame).Gem(V(-0.2f, 0.05f, 0.1f), V(0.26f, 0.36f, 0.24f), Pal.GlowLava).Gem(V(0, 0.04f, 0.02f), V(0.22f, 0.34f, 0.18f), Pal.GlowCore), false);
            AddLight(fire, V(0.5f, 0.9f, -1.3f), new Color(1f, 0.52f, 0.24f), 11f, 7.5f, false);

            AddLight(room.transform, V(-0.6f, 2.5f, 1.9f), Warm, 9f, 6.5f, false);
            AddLight(room.transform, V(5.6f, 2.5f, 1.4f), Warm, 10f, 7.5f, false);
            // Головне світло згори дає м'які тіні під столами та людьми.
            var top = new GameObject("Ceiling").AddComponent<Light>();
            top.transform.SetParent(room.transform, false);
            top.transform.SetLocalPositionAndRotation(V(0, 9.5f, -2.2f), Quaternion.Euler(78f, 0, 0));
            top.type = LightType.Spot;
            top.spotAngle = 100f;
            top.innerSpotAngle = 62f;
            top.color = new Color(1f, 0.88f, 0.74f);
            top.intensity = 150f;
            top.range = 22f;
            top.shadows = LightShadows.Soft;
            top.shadowStrength = 0.7f;
            top.gameObject.AddComponent<UniversalAdditionalLightData>().renderingLayers = AllLights;
            art.tavern = Save(room);

            art.barkeep = Barkeep();
            art.kobzar = Kobzar();
            art.marker = Save(Simple("Marker", k => k.Tube(V(0, 0.13f, 0), V(0, -0.13f, 0), 0.13f, 0.005f, 4, Pal.GlowGold).Tube(V(0, 0.13f, 0), V(0, 0.2f, 0), 0.13f, 0.02f, 4, Pal.GlowCore)));
        }

        static void Walls(MeshKit k)
        {
            Pal[] tones = { Pal.Plank, Pal.PlankDark, Pal.Wood, Pal.Plank, Pal.PlankDark };
            for (int i = 0; i < 25; i++) k.Box(V(-7.2f + i * 0.6f, -0.1f, 0), V(0.575f, 0.2f, 9f), tones[i * 7 % 5]);
            k.Box(V(0, -0.24f, 0), V(15.2f, 0.12f, 9.3f), Pal.Black);

            k.Box(V(0, 1.6f, 4.62f), V(15.2f, 3.4f, 0.4f), Pal.Plaster).Box(V(0, 0.22f, 4.4f), V(14.8f, 0.45f, 0.06f), Pal.Tile).Box(V(0, 0.47f, 4.39f), V(14.8f, 0.06f, 0.07f), Pal.DarkRed);
            foreach (int side in Sides)
            {
                k.Box(V(side * 7.5f, 1.6f, 0), V(0.4f, 3.4f, 9.6f), Pal.PlasterDark).Box(V(side * 7.29f, 0.22f, 0), V(0.05f, 0.45f, 9.2f), Pal.Tile).Box(V(side * 7.28f, 0.47f, 0), V(0.06f, 0.06f, 9.2f), Pal.DarkRed);
                k.Box(V(side * 7.42f, 3.32f, 0), V(0.66f, 0.26f, 9.8f), Pal.Beam);
                foreach (float z in new[] { -4.5f, 1.2f }) k.Box(V(side * 7.3f, 1.6f, z), V(0.24f, 3.3f, 0.3f), Pal.Beam);
            }
            k.Box(V(0, 3.32f, 4.5f), V(15.4f, 0.28f, 0.7f), Pal.Beam);
            foreach (float x in new[] { -7.2f, -4.45f, -2.95f, 1.85f, 4.4f, 6.65f, 7.2f }) k.Box(V(x, 1.6f, 4.38f), V(0.24f, 3.3f, 0.18f), Pal.Beam);
            k.Box(V(0, 0.02f, -4.6f), V(15.4f, 0.34f, 0.3f), Pal.Beam);
            // В'язки трав, часнику та цибулі під стелею.
            for (int i = 0; i < 6; i++)
            {
                float x = -2.3f + i * 0.68f;
                k.Tube(V(x, 3.2f, 4.1f), V(x, 2.95f, 4.1f), 0.015f, 0.015f, 3, Pal.Straw);
                if (i % 2 == 0) for (int b = 0; b < 4; b++) k.Ball(V(x + (b % 2 - 0.5f) * 0.1f, 2.92f - b * 0.09f, 4.1f), Vector3.one * 0.075f, 0, b % 2 == 0 ? Pal.White : Pal.Linen);
                else k.Tube(V(x, 2.98f, 4.1f), V(x, 2.6f, 4.1f), 0.03f, 0.14f, 6, i == 3 ? Pal.FlowerBlue : Pal.LeafOlive);
            }
        }

        static void Door(MeshKit k, Vector3 at)
        {
            k.At(at);
            k.Box(V(0, 1.2f, -0.02f), V(1.7f, 2.5f, 0.2f), Pal.Beam);
            for (int i = 0; i < 5; i++) k.Box(V(-0.52f + i * 0.26f, 1.14f, -0.14f), V(0.24f, 2.2f, 0.08f), i % 2 == 0 ? Pal.DarkBlue : Pal.Blue);
            foreach (float y in new[] { 0.5f, 1.8f }) k.Box(V(0, y, -0.2f), V(1.24f, 0.12f, 0.05f), Pal.Iron);
            k.Tube(V(0.42f, 1.1f, -0.2f), V(0.42f, 1.1f, -0.3f), 0.07f, 0.07f, 6, Pal.Gold);
            k.Box(V(0, -0.02f, -0.35f), V(1.7f, 0.1f, 0.6f), Pal.StoneDark);
            // Підкова на щастя й ліхтар біля одвірка.
            for (int i = 0; i < 7; i++) k.Box(V(0, 2.62f, -0.14f) + Quaternion.Euler(0, 0, -120f + i * 40f) * V(0, 0.17f, 0), V(0.12f, 0.08f, 0.05f), Pal.Steel, V(0, 0, -120f + i * 40f));
            k.Reset();
            k.Tube(at + V(1.02f, 2.25f, 0f), at + V(1.02f, 2.25f, -0.4f), 0.03f, 0.03f, 4, Pal.Iron);
            LanternShape(k, at + V(1.02f, 2.02f, -0.4f), 1.7f);
        }

        /// <summary>Вікно, за яким ніч і місяць, з вишитими рушниками.</summary>
        static void NightWindow(MeshKit k, Vector3 at, float yaw)
        {
            k.At(at, V(0, yaw, 0));
            k.Box(V(0, 0, -0.02f), V(1.36f, 1.36f, 0.12f), Pal.Beam).Box(V(0, 0, -0.07f), V(1.12f, 1.12f, 0.06f), Pal.Night);
            k.Ball(V(0.24f, 0.22f, -0.1f), V(0.15f, 0.15f, 0.02f), 1, Pal.GlowWhite);
            foreach (var p in new[] { V(-0.3f, 0.32f, -0.11f), V(-0.12f, -0.2f, -0.11f), V(0.36f, -0.3f, -0.11f) }) k.Gem(p, Vector3.one * 0.05f, Pal.GlowWhite);
            k.Box(V(0, 0, -0.12f), V(0.07f, 1.16f, 0.05f), Pal.Beam).Box(V(0, 0, -0.12f), V(1.16f, 0.07f, 0.05f), Pal.Beam);
            foreach (int side in Sides)
            {
                k.Box(V(side * 0.66f, -0.02f, -0.16f), V(0.26f, 1.42f, 0.07f), Pal.Linen);
                for (int i = 0; i < 3; i++) k.Box(V(side * 0.66f, -0.62f + i * 0.13f, -0.2f), V(0.24f, 0.05f, 0.02f), i == 1 ? Pal.Black : Pal.Red);
            }
            k.Box(V(0, 0.68f, -0.17f), V(1.6f, 0.2f, 0.09f), Pal.Linen).Box(V(0, 0.62f, -0.22f), V(1.56f, 0.05f, 0.02f), Pal.Red);
            k.Reset();
        }

        /// <summary>День після фіналу: лягає поверх нічної шибки. Сонце стоїть над вербою, як каже шинкар.</summary>
        static void DayWindow(MeshKit k, Vector3 at, float yaw)
        {
            k.At(at, V(0, yaw, 0));
            k.Box(V(0, 0, -0.13f), V(1.12f, 1.12f, 0.02f), Pal.GlowDress).Box(V(0, -0.41f, -0.137f), V(1.12f, 0.3f, 0.02f), Pal.Grass2);
            k.Box(V(-0.26f, -0.2f, -0.145f), V(0.06f, 0.26f, 0.012f), Pal.Trunk).Ball(V(-0.26f, 0.02f, -0.148f), V(0.2f, 0.16f, 0.012f), 1, Pal.Leaf3);
            foreach (float x in new[] { -0.4f, -0.31f, -0.2f, -0.12f }) k.Box(V(x, -0.12f, -0.148f), V(0.045f, 0.22f, 0.012f), Pal.Leaf3);
            k.Ball(V(-0.24f, 0.36f, -0.148f), V(0.13f, 0.13f, 0.014f), 1, Pal.GlowYellow);
            k.Box(V(0, 0, -0.16f), V(0.07f, 1.16f, 0.05f), Pal.Beam).Box(V(0, 0, -0.16f), V(1.16f, 0.07f, 0.05f), Pal.Beam);
            k.Reset();
        }

        static void Rug(MeshKit k, Vector3 at, float w, float d)
        {
            k.At(at);
            k.Box(V(0, 0.012f, 0), V(w * 2f, 0.024f, d * 2f), Pal.DarkRed);
            for (int i = -4; i <= 4; i++)
            {
                k.Box(V(i * w / 4.6f, 0.03f, 0), V(0.09f, 0.014f, d * 1.9f), i % 2 == 0 ? Pal.Linen : Pal.Black);
                if (i < 4) foreach (float z in new[] { -0.5f, 0f, 0.5f }) k.Box(V((i + 0.5f) * w / 4.6f, 0.03f, z * d), V(0.17f, 0.016f, 0.17f), i % 2 == 0 ? Pal.Straw : Pal.Red, V(0, 45f, 0));
            }
            foreach (int side in Sides) for (int i = 0; i < 12; i++) k.Box(V(side * (w + 0.09f), 0.012f, -d + 0.1f + i * d * 2f / 12f), V(0.16f, 0.016f, 0.05f), Pal.Linen);
            k.Reset();
        }

        /// <summary>Біла мальована піч. Челюсті дивляться в кімнату.</summary>
        static void StoveShape(MeshKit k, Vector3 at)
        {
            k.At(at);
            k.Box(V(0, 0.5f, 0), V(2.8f, 1f, 2.6f), Pal.White).Box(V(0, 0.06f, -0.03f), V(2.86f, 0.14f, 2.66f), Pal.Tile);
            k.Box(V(0.1f, 1.3f, 0.2f), V(2.4f, 0.8f, 2.1f), Pal.Plaster).Box(V(0, 1.02f, 0), V(2.9f, 0.1f, 2.7f), Pal.PlasterDark);
            k.At(at + V(0.1f, 1.68f, 0.3f), V(0, 45f, 0)).Cone(Vector3.zero, 1.62f, 0.72f, 0.7f, 4, Pal.White);
            k.At(at).Box(V(0.1f, 2.75f, 0.3f), V(1f, 1f, 1f), Pal.Plaster).Box(V(0.1f, 2.42f, 0.3f), V(1.1f, 0.1f, 1.1f), Pal.Tile);
            // Челюсті та комин над ними.
            k.Box(V(0, 0.72f, -1.31f), V(1.1f, 0.74f, 0.06f), Pal.Black).Box(V(0, 1.14f, -1.34f), V(1.36f, 0.14f, 0.14f), Pal.Brick);
            foreach (int side in Sides) k.Box(V(side * 0.62f, 0.72f, -1.34f), V(0.14f, 0.78f, 0.14f), Pal.Brick);
            k.Box(V(0, 0.32f, -1.42f), V(1.5f, 0.1f, 0.34f), Pal.StoneDark);
            for (int i = 0; i < 3; i++) k.Tube(V(-0.32f + i * 0.3f, 0.4f, -1.42f), V(-0.24f + i * 0.3f, 0.42f, -1.2f), 0.06f, 0.05f, 5, Pal.TrunkDark, Pal.WoodLight);
            // Розпис: калина й барвінок.
            foreach (int side in Sides)
            {
                k.Tube(V(side * 1.02f, 0.3f, -1.32f), V(side * 1.02f, 0.86f, -1.32f), 0.018f, 0.018f, 3, Pal.Leaf2);
                for (int i = 0; i < 4; i++) k.Gem(V(side * 1.02f + (i % 2 * 2 - 1) * 0.12f, 0.42f + i * 0.12f, -1.32f), V(0.16f, 0.09f, 0.03f), i < 2 ? Pal.Leaf3 : Pal.Red);
                k.Ball(V(side * 1.02f, 0.92f, -1.31f), V(0.1f, 0.1f, 0.03f), 0, Pal.Blue);
            }
            // Горщики на припічку.
            k.Cone(V(-0.95f, 1.07f, -1f), 0.13f, 0.21f, 0.2f, 8, Pal.Brick).Cone(V(-0.95f, 1.27f, -1f), 0.21f, 0.14f, 0.1f, 8, Pal.Brick, Pal.DarkRed);
            k.Cone(V(0.98f, 1.07f, -1.02f), 0.12f, 0.17f, 0.18f, 8, Pal.StoneDark).Cone(V(0.98f, 1.25f, -1.02f), 0.17f, 0.1f, 0.08f, 8, Pal.StoneDark, Pal.Red);
            k.Reset();
        }

        static void Bar(MeshKit k, Vector3 at)
        {
            k.At(at);
            k.Box(V(0, 0.48f, 0), V(4.1f, 0.96f, 0.66f), Pal.Wood).Box(V(0, 1.02f, -0.02f), V(4.4f, 0.12f, 0.9f), Pal.WoodLight);
            for (int i = 0; i < 7; i++) k.Box(V(-1.86f + i * 0.62f, 0.5f, -0.35f), V(0.5f, 0.74f, 0.05f), i % 2 == 0 ? Pal.PlankDark : Pal.Plank);
            foreach (float x in new[] { -1.55f, -1.2f, 1.35f }) Mug(k, V(x, 1.08f, -0.12f));
            k.Cone(V(1.75f, 1.08f, 0.05f), 0.14f, 0.18f, 0.22f, 8, Pal.Blue).Cone(V(1.75f, 1.3f, 0.05f), 0.18f, 0.08f, 0.14f, 8, Pal.Blue);
            k.Cone(V(0.72f, 1.08f, 0f), 0.26f, 0.3f, 0.05f, 9, Pal.Linen);
            for (int i = 0; i < 5; i++) k.Ball(V(0.72f, 1.16f, 0f) + Around(i * 72f) * V(0, 0, 0.13f), V(0.11f, 0.06f, 0.07f), 0, Pal.Dough);
            // Полиці за спиною шинкаря.
            foreach (float y in new[] { 1.35f, 2.05f }) k.Box(V(0, y, 1.62f), V(4f, 0.08f, 0.42f), Pal.WoodLight);
            Pal[] glass = { Pal.Green, Pal.DarkRed, Pal.Blue, Pal.Beer, Pal.Leaf3, Pal.Brown };
            for (int i = 0; i < 13; i++)
            {
                var foot = V(-1.8f + i * 0.3f, i % 2 == 0 ? 1.39f : 2.09f, 1.58f);
                if (i % 5 == 3) k.Cone(foot, 0.12f, 0.15f, 0.2f, 7, Pal.Brick).Cone(foot + V(0, 0.2f, 0), 0.15f, 0.07f, 0.12f, 7, Pal.Brick);
                else k.Cone(foot, 0.085f, 0.08f, 0.26f, 6, glass[i % glass.Length]).Cone(foot + V(0, 0.26f, 0), 0.08f, 0.03f, 0.1f, 6, glass[i % glass.Length]).Cone(foot + V(0, 0.36f, 0), 0.034f, 0.034f, 0.06f, 5, Pal.WoodLight);
            }
            foreach (float x in new[] { -1.4f, -0.5f, 0.4f, 1.3f }) k.Tube(V(x, 0.42f, 1.25f), V(x, 0.42f, 1.8f), 0.38f, 0.38f, 10, Pal.Wood, Pal.WoodLight).Tube(V(x, 0.42f, 1.28f), V(x, 0.42f, 1.34f), 0.395f, 0.395f, 10, Pal.Iron).Tube(V(x, 0.3f, 1.25f), V(x, 0.3f, 1.12f), 0.035f, 0.03f, 5, Pal.Gold);
            // Лампи обабіч шинкваса, щоб не затуляли шинкаря.
            k.Reset();
            foreach (int side in Sides)
            {
                k.Tube(at + V(side * 1.75f, 3.3f, 1.2f), at + V(side * 1.75f, 2.55f, 0.75f), 0.014f, 0.014f, 3, Pal.Iron);
                LanternShape(k, at + V(side * 1.75f, 2.4f, 0.75f), 1.35f);
            }
        }

        static void Mug(MeshKit k, Vector3 at)
        {
            var space = k.Space;
            k.Cone(at, 0.09f, 0.1f, 0.2f, 8, Pal.WoodLight, Pal.Beer).Cone(at + V(0, 0.17f, 0), 0.095f, 0.09f, 0.06f, 7, Pal.White).Box(at + V(0.14f, 0.1f, 0), V(0.05f, 0.13f, 0.03f), Pal.WoodLight);
            k.Space = space;
        }

        static void Board(MeshKit k, Vector3 at)
        {
            k.At(at);
            k.Box(Vector3.zero, V(1.8f, 1.35f, 0.1f), Pal.Beam).Box(V(0, 0, -0.04f), V(1.62f, 1.18f, 0.08f), Pal.WoodLight).Box(V(0, 0.76f, -0.02f), V(2f, 0.14f, 0.3f), Pal.TrunkDark, V(-16f, 0, 0));
            var sheets = new[] { V(-0.52f, 0.22f, 6f), V(0.02f, 0.28f, -4f), V(0.54f, 0.2f, 3f), V(-0.4f, -0.3f, -5f), V(0.2f, -0.28f, 5f), V(0.62f, -0.34f, -8f) };
            for (int i = 0; i < sheets.Length; i++)
            {
                var center = V(sheets[i].x, sheets[i].y, -0.1f);
                k.Box(center, V(0.4f, 0.46f, 0.015f), i % 3 == 1 ? Pal.Straw : Pal.Linen, V(0, 0, sheets[i].z));
                for (int line = 0; line < 3; line++) k.Box(center + V(0, 0.08f - line * 0.09f, -0.012f), V(0.26f, 0.025f, 0.005f), Pal.Grey, V(0, 0, sheets[i].z));
                k.Ball(center + V(0, 0.18f, -0.02f), Vector3.one * 0.035f, 0, i % 2 == 0 ? Pal.Red : Pal.Gold);
            }
            k.Reset();
        }

        static void Table(MeshKit k, Vector3 at)
        {
            k.At(at);
            k.Cone(V(0, 0, 0), 0.34f, 0.14f, 0.7f, 8, Pal.TrunkDark).Cone(V(0, 0.7f, 0), 0.92f, 0.95f, 0.1f, 12, Pal.WoodLight).Cone(V(0, 0.795f, 0), 0.5f, 0.48f, 0.015f, 4, Pal.Linen).Cone(V(0, 0.8f, 0), 0.4f, 0.38f, 0.015f, 4, Pal.Red);
            k.Cone(V(0, 0.81f, 0), 0.05f, 0.045f, 0.22f, 6, Pal.Linen).Gem(V(0, 1.1f, 0), V(0.07f, 0.15f, 0.07f), Pal.GlowCore);
            Mug(k, V(-0.55f, 0.8f, 0.22f));
            Mug(k, V(0.55f, 0.8f, -0.1f));
            k.Cone(V(0.22f, 0.8f, 0.5f), 0.12f, 0.2f, 0.1f, 8, Pal.Brick, Pal.Red).Cone(V(-0.25f, 0.8f, -0.55f), 0.2f, 0.2f, 0.09f, 8, Pal.Brown, Pal.Straw);
            k.Reset();
        }

        static void Stool(MeshKit k, Vector3 at, float height)
        {
            k.At(at).Cone(V(0, height - 0.07f, 0), 0.3f, 0.31f, 0.08f, 9, Pal.WoodLight);
            for (int i = 0; i < 3; i++) k.Tube(Around(i * 120f) * V(0, height - 0.06f, 0.16f), Around(i * 120f) * V(0, 0, 0.27f), 0.045f, 0.035f, 5, Pal.TrunkDark);
            k.Reset();
        }

        static void Lectern(MeshKit k, Vector3 at)
        {
            k.At(at, V(0, -90f, 0));
            k.Cone(V(0, 0, 0), 0.32f, 0.12f, 0.16f, 6, Pal.TrunkDark).Cone(V(0, 0.1f, 0), 0.09f, 0.08f, 0.9f, 6, Pal.Wood);
            k.At(at + V(0, 1.06f, 0), V(24f, 90f, 0));
            k.Box(Vector3.zero, V(0.95f, 0.06f, 0.66f), Pal.Wood).Box(V(0, 0.01f, -0.33f), V(0.95f, 0.12f, 0.05f), Pal.Wood).Box(V(0, 0.05f, 0), V(0.82f, 0.05f, 0.56f), Pal.DarkRed);
            foreach (int side in Sides)
            {
                k.Box(V(side * 0.19f, 0.1f, 0), V(0.37f, 0.06f, 0.5f), Pal.Linen, V(0, 0, side * 6f));
                for (int i = 0; i < 4; i++) k.Box(V(side * 0.19f, 0.137f, 0.15f - i * 0.1f), V(0.26f, 0.008f, 0.03f), Pal.Grey, V(0, 0, side * 6f));
            }
            k.Box(V(0.02f, 0.13f, -0.2f), V(0.05f, 0.02f, 0.34f), Pal.Red);
            k.At(at + V(0.32f, 0, 0.62f)).Cone(Vector3.zero, 0.16f, 0.05f, 0.08f, 6, Pal.Iron).Cone(V(0, 0.05f, 0), 0.03f, 0.03f, 1.15f, 5, Pal.Iron).Cone(V(0, 1.18f, 0), 0.12f, 0.12f, 0.04f, 7, Pal.Iron).Cone(V(0, 1.2f, 0), 0.055f, 0.05f, 0.24f, 6, Pal.Linen).Gem(V(0, 1.53f, 0), V(0.08f, 0.17f, 0.08f), Pal.GlowCore);
            k.Reset();
        }

        static void Barrel(MeshKit k, Vector3 at, float s)
        {
            k.At(at, default, s).Cone(Vector3.zero, 0.4f, 0.5f, 0.5f, 10, Pal.Wood).Cone(V(0, 0.5f, 0), 0.5f, 0.4f, 0.5f, 10, Pal.Wood, Pal.WoodLight);
            foreach (float y in new[] { 0.14f, 0.8f }) k.Cone(V(0, y, 0), 0.455f, 0.455f, 0.07f, 10, Pal.Iron);
            k.Reset();
        }

        // ---------- Люди ----------

        /// <summary>Звичайна людина в кімнаті: освітлюється всім, силуетів крізь меблі не має.</summary>
        GameObject SavePerson(Model m) => Save(m.root);

        /// <summary>Люди, яких виводять із темряви: 0 — жінка, 1 — дід, 2 — дитина.</summary>
        GameObject Villager(string name, int look)
        {
            var m = NewModel(name);
            float s = look == 2 ? 0.74f : 1f;
            Pal coat = look == 0 ? Pal.DarkRed : look == 1 ? Pal.Brown : Pal.Linen, belt = look == 2 ? Pal.Red : Pal.Black;
            Part(m, "Body", V(0, 0.3f, 0) * s, k =>
            {
                k.At(Vector3.zero, default, s);
                k.Cone(V(0, look == 0 ? -0.14f : 0f, 0), look == 0 ? 0.37f : 0.28f, 0.17f, look == 0 ? 0.8f : 0.66f, 9, coat).Cone(V(0, 0.22f, 0), 0.28f, 0.26f, 0.07f, 9, belt);
                k.Ball(V(0, 0.84f, 0), V(0.18f, 0.2f, 0.18f), 1, Pal.Skin);
                Face(k, 0.84f, 0.16f);
                if (look == 0) k.Box(V(0, 0.2f, 0.26f), V(0.24f, 0.42f, 0.04f), Pal.Linen, V(-14f, 0, 0)).Ball(V(0, 0.92f, -0.03f), V(0.23f, 0.21f, 0.21f), 1, Pal.FlowerWhite, 0.03f, 180).Gem(V(0.1f, 1.02f, 0.13f), Vector3.one * 0.08f, Pal.FlowerRed).Gem(V(-0.08f, 1.04f, 0.13f), Vector3.one * 0.08f, Pal.FlowerRed);
                else if (look == 1) k.Tube(V(0, 0.78f, 0.14f), V(0, 0.5f, 0.2f), 0.1f, 0.02f, 6, Pal.Grey).Cone(V(0, 0.93f, 0), 0.22f, 0.19f, 0.16f, 9, Pal.FurDark);
                else k.Ball(V(0, 0.93f, -0.03f), V(0.2f, 0.15f, 0.19f), 1, Pal.Straw, 0.08f, 181);
                k.Reset();
            });
            foreach (int side in Sides)
            {
                Part(m, side < 0 ? "LegL" : "LegR", V(side * 0.11f, 0.34f, 0) * s, k => k.At(Vector3.zero, default, s).Tube(Vector3.zero, V(0, -0.26f, 0), 0.08f, 0.07f, 6, look == 1 ? Pal.Grey : Pal.DarkBlue).Box(V(0, -0.29f, 0.03f), V(0.12f, 0.1f, 0.2f), Pal.DarkBrown).Reset());
                Part(m, side < 0 ? "ArmL" : "ArmR", V(side * 0.21f, 0.86f, 0) * s, k => k.At(Vector3.zero, default, s).Tube(Vector3.zero, V(side * 0.08f, -0.34f, 0.05f), 0.07f, 0.06f, 6, look == 0 ? Pal.Linen : coat).Ball(V(side * 0.09f, -0.38f, 0.06f), Vector3.one * 0.055f, 0, Pal.Skin).Reset());
            }
            return SavePerson(m);
        }

        GameObject Barkeep()
        {
            var m = NewModel("Barkeep");
            Part(m, "Body", V(0, 0.3f, 0), k =>
            {
                k.Cone(V(0, -0.3f, 0), 0.3f, 0.32f, 0.4f, 9, Pal.DarkBlue).Ball(V(0, 0.42f, 0.04f), V(0.4f, 0.42f, 0.37f), 1, Pal.Linen, 0.02f, 210);
                k.Box(V(0, 0.36f, 0.36f), V(0.5f, 0.72f, 0.09f), Pal.White, V(-3f, 0, 0)).Box(V(0, 0.08f, 0.4f), V(0.5f, 0.06f, 0.05f), Pal.Red).Box(V(0, 0.16f, 0.4f), V(0.5f, 0.03f, 0.05f), Pal.Black);
                k.Cone(V(0, 0.72f, 0), 0.32f, 0.17f, 0.16f, 8, Pal.DarkRed);
            });
            Part(m, "Head", V(0, 1.14f, 0), k =>
            {
                k.Ball(V(0, 0.16f, 0), V(0.23f, 0.24f, 0.22f), 1, Pal.Skin);
                Face(k, 0.17f, 0.2f);
                foreach (int side in Sides)
                {
                    k.Tube(V(side * 0.02f, 0.09f, 0.23f), V(side * 0.2f, 0.02f, 0.2f), 0.045f, 0.012f, 5, Pal.Hair).Box(V(side * 0.08f, 0.26f, 0.2f), V(0.09f, 0.03f, 0.04f), Pal.Hair, V(0, 0, side * -10f));
                    k.Ball(V(side * 0.22f, 0.15f, 0), Vector3.one * 0.055f, 0, Pal.SkinDark);
                }
                k.Cone(V(0, 0.27f, -0.01f), 0.24f, 0.25f, 0.1f, 9, Pal.FurDark).Cone(V(0, 0.36f, -0.01f), 0.24f, 0.1f, 0.12f, 9, Pal.DarkBlue);
            });
            Part(m, "ArmL", V(-0.34f, 0.98f, 0), k => k.Tube(Vector3.zero, V(-0.1f, -0.2f, 0.32f), 0.11f, 0.09f, 6, Pal.Linen).Ball(V(-0.09f, -0.2f, 0.4f), Vector3.one * 0.08f, 0, Pal.Skin));
            Part(m, "ArmR", V(0.34f, 0.98f, 0), k =>
            {
                k.Tube(Vector3.zero, V(-0.02f, -0.16f, 0.34f), 0.11f, 0.09f, 6, Pal.Linen).Ball(V(-0.05f, -0.15f, 0.41f), Vector3.one * 0.08f, 0, Pal.Skin);
                Mug(k, V(-0.1f, -0.16f, 0.5f));
            });
            return SavePerson(m);
        }

        /// <summary>Старий кобзар сидить на ослоні з бандурою на колінах.</summary>
        GameObject Kobzar()
        {
            var m = NewModel("Kobzar");
            Part(m, "Body", V(0, 0.42f, 0), k =>
            {
                k.Cone(V(0, 0, 0), 0.3f, 0.2f, 0.58f, 9, Pal.Linen).Cone(V(0, 0.08f, 0), 0.3f, 0.28f, 0.1f, 9, Pal.DarkRed).Box(V(0, 0.38f, 0.2f), V(0.12f, 0.3f, 0.05f), Pal.Red, V(-8f, 0, 0));
                k.Cone(V(0, 0.36f, -0.03f), 0.29f, 0.2f, 0.2f, 8, Pal.Brown);
                foreach (int side in Sides)
                {
                    k.Tube(V(side * 0.13f, 0.02f, 0.05f), V(side * 0.18f, 0.03f, 0.44f), 0.13f, 0.11f, 6, Pal.DarkBlue).Tube(V(side * 0.18f, 0.03f, 0.44f), V(side * 0.18f, -0.34f, 0.46f), 0.1f, 0.08f, 6, Pal.DarkBlue).Box(V(side * 0.18f, -0.37f, 0.52f), V(0.13f, 0.11f, 0.26f), Pal.Brown);
                }
                // Бандура.
                k.At(V(0.02f, 0.3f, 0.34f), V(0, 0, 38f));
                k.Ball(Vector3.zero, V(0.25f, 0.31f, 0.09f), 1, Pal.Wood).Ball(V(0, 0, 0.04f), V(0.22f, 0.27f, 0.07f), 1, Pal.WoodLight).Cone(V(0, 0, 0.105f), 0.001f, 0.001f, 0.001f, 3, Pal.Black);
                k.Tube(V(0, 0, 0.09f), V(0, 0, 0.115f), 0.07f, 0.07f, 8, Pal.Black).Box(V(-0.02f, 0.5f, 0.02f), V(0.09f, 0.56f, 0.06f), Pal.TrunkDark).Box(V(-0.04f, 0.8f, 0.02f), V(0.16f, 0.14f, 0.07f), Pal.TrunkDark);
                for (int i = 0; i < 5; i++) k.Box(V(-0.05f + i * 0.03f, 0.22f, 0.125f), V(0.008f, 0.9f - i * 0.07f, 0.008f), Pal.Steel);
                k.Reset();
            });
            Part(m, "Head", V(0, 1.02f, 0.02f), k =>
            {
                k.Ball(V(0, 0.15f, 0), V(0.19f, 0.21f, 0.19f), 1, Pal.Skin);
                // Кобзар сліпий: замість очей — опущені повіки.
                k.Box(V(0f, 0.13f, 0.2f), V(0.05f, 0.07f, 0.07f), Pal.SkinDark);
                foreach (int side in Sides) k.Box(V(side * 0.075f, 0.175f, 0.172f), V(0.07f, 0.014f, 0.03f), Pal.SkinDark, V(0, 0, side * -8f));
                k.Ball(V(0, 0.24f, -0.05f), V(0.215f, 0.17f, 0.19f), 1, Pal.White, 0.06f, 211);
                foreach (int side in Sides) k.Tube(V(side * 0.02f, 0.08f, 0.2f), V(side * 0.13f, -0.16f, 0.2f), 0.045f, 0.01f, 5, Pal.White).Tube(V(side * 0.17f, 0.2f, -0.02f), V(side * 0.19f, -0.06f, -0.04f), 0.07f, 0.03f, 5, Pal.White);
                k.Tube(V(0, 0.02f, 0.14f), V(0, -0.2f, 0.2f), 0.1f, 0.02f, 6, Pal.White);
            });
            Part(m, "ArmL", V(-0.23f, 0.92f, 0), k => k.Tube(Vector3.zero, V(-0.12f, -0.14f, 0.24f), 0.085f, 0.075f, 6, Pal.Linen).Tube(V(-0.12f, -0.14f, 0.24f), V(-0.22f, 0.06f, 0.4f), 0.07f, 0.055f, 6, Pal.Linen).Ball(V(-0.24f, 0.08f, 0.42f), Vector3.one * 0.06f, 0, Pal.Skin));
            Part(m, "ArmR", V(0.23f, 0.92f, 0), k => k.Tube(Vector3.zero, V(0.12f, -0.22f, 0.22f), 0.085f, 0.075f, 6, Pal.Linen).Tube(V(0.12f, -0.22f, 0.22f), V(-0.04f, -0.22f, 0.5f), 0.07f, 0.055f, 6, Pal.Linen).Ball(V(-0.07f, -0.22f, 0.53f), Vector3.one * 0.06f, 0, Pal.Skin));
            return SavePerson(m);
        }
    }
}
