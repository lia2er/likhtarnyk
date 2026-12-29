using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Малює іконки та елементи інтерфейсу полями відстаней.</summary>
    public sealed class IconBaker
    {
        /// <summary>Полотно від –1 до 1; відстань менша за нуль — усередині фігури.</summary>
        sealed class Canvas
        {
            readonly List<(Func<Vector2, float> shape, Color color)> layers = new List<(Func<Vector2, float>, Color)>();

            public Canvas Add(Func<Vector2, float> shape, int hex, float alpha = 1f)
            {
                layers.Add((shape, new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, alpha)));
                return this;
            }

            public Color[] Render(int size, float outline)
            {
                var pixels = new Color[size * size];
                float soft = 2.2f / size;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                        var pixel = new Color(0.06f, 0.05f, 0.09f, 0f);
                        if (outline > 0f)
                        {
                            float nearest = float.MaxValue;
                            foreach (var layer in layers) nearest = Mathf.Min(nearest, layer.shape(p));
                            pixel.a = Mathf.Clamp01(0.5f - (nearest - outline) / soft);
                        }
                        foreach (var (shape, color) in layers)
                        {
                            float cover = Mathf.Clamp01(0.5f - shape(p) / soft) * color.a;
                            // Легке світло зверху, щоб іконки не були пласкими.
                            var lit = color * (1f + 0.18f * p.y);
                            float alpha = cover + pixel.a * (1f - cover);
                            if (alpha <= 0f) continue;
                            pixel = new Color((lit.r * cover + pixel.r * pixel.a * (1f - cover)) / alpha, (lit.g * cover + pixel.g * pixel.a * (1f - cover)) / alpha,
                                (lit.b * cover + pixel.b * pixel.a * (1f - cover)) / alpha, alpha);
                        }
                        pixels[y * size + x] = pixel;
                    }
                return pixels;
            }
        }

        readonly string folder;

        public IconBaker(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(folder);
        }

        // ---------- Фігури ----------

        static Vector2 P(float x, float y) => new Vector2(x, y);
        static Func<Vector2, float> Circle(float x, float y, float r) => p => (p - P(x, y)).magnitude - r;
        static Func<Vector2, float> Line(Vector2 a, Vector2 b, float r0, float r1) => p =>
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * t).magnitude - Mathf.Lerp(r0, r1, t);
        };
        static Func<Vector2, float> Line(Vector2 a, Vector2 b, float r) => Line(a, b, r, r);
        static Func<Vector2, float> Rect(float x, float y, float w, float h, float round = 0f, float degrees = 0f) => p =>
        {
            var q = (Vector2)(Quaternion.Euler(0, 0, -degrees) * (p - P(x, y)));
            var d = new Vector2(Mathf.Abs(q.x) - w + round, Mathf.Abs(q.y) - h + round);
            return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
        };
        static Func<Vector2, float> Arc(float x, float y, float r, float width, float from, float to) => p =>
        {
            var q = p - P(x, y);
            float angle = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg;
            float middle = (from + to) / 2f, half = (to - from) / 2f;
            float delta = Mathf.DeltaAngle(middle, angle);
            if (Mathf.Abs(delta) <= half) return Mathf.Abs(q.magnitude - r) - width;
            float end = (middle + Mathf.Sign(delta) * half) * Mathf.Deg2Rad;
            return (q - new Vector2(Mathf.Cos(end), Mathf.Sin(end)) * r).magnitude - width;
        };
        static Func<Vector2, float> Poly(params float[] xy) => p =>
        {
            int n = xy.Length / 2;
            float distance = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = P(xy[i * 2], xy[i * 2 + 1]), b = P(xy[j * 2], xy[j * 2 + 1]);
                var e = b - a;
                var w = p - a;
                distance = Mathf.Min(distance, (w - e * Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude)).magnitude);
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -distance : distance;
        };
        static Func<Vector2, float> Cut(Func<Vector2, float> a, Func<Vector2, float> b) => p => Mathf.Max(a(p), -b(p));
        static Func<Vector2, float> Drop(float x, float y, float r, float height) => p =>
            Mathf.Min(Circle(x, y, r)(p), Line(P(x, y), P(x, y + height), r * 0.93f, 0.01f)(p));

        static Canvas Flame(Canvas c, float x, float y, float s) => c
            .Add(Drop(x, y, 0.32f * s, 0.85f * s), 0xFF7A1F).Add(Drop(x + 0.02f * s, y - 0.04f * s, 0.2f * s, 0.5f * s), 0xFFC23C).Add(Drop(x, y - 0.08f * s, 0.1f * s, 0.24f * s), 0xFFF3C0);

        static Canvas Heart(Canvas c, float x, float y, float s, int hex) => c
            .Add(p => Mathf.Min(Circle(x - 0.27f * s, y + 0.18f * s, 0.34f * s)(p), Mathf.Min(Circle(x + 0.27f * s, y + 0.18f * s, 0.34f * s)(p),
                Poly(x - 0.575f * s, y + 0.03f * s, x, y - 0.68f * s, x + 0.575f * s, y + 0.03f * s, x, y + 0.35f * s)(p))), hex)
            .Add(Circle(x - 0.3f * s, y + 0.28f * s, 0.1f * s), 0xFFFFFF, 0.55f);

        static Canvas CoinShape(Canvas c, float x, float y, float s) => c
            .Add(Circle(x, y, 0.72f * s), 0xC98A1E).Add(Circle(x, y, 0.6f * s), 0xFFC94A).Add(Arc(x, y, 0.46f * s, 0.035f * s, 0, 359), 0xC98A1E)
            .Add(Rect(x, y, 0.07f * s, 0.27f * s, 0.03f * s), 0xA86C12).Add(Line(P(x - 0.2f * s, y + 0.2f * s), P(x, y - 0.24f * s), 0.05f * s), 0xA86C12).Add(Line(P(x + 0.2f * s, y + 0.2f * s), P(x, y - 0.24f * s), 0.05f * s), 0xA86C12);

        // ---------- Набори ----------

        public Sprite[] Weapons()
        {
            var fireflies = new Canvas();
            foreach (var (x, y, s) in new[] { (-0.35f, 0.3f, 1f), (0.38f, 0.42f, 0.7f), (0.12f, -0.4f, 1.15f) })
                fireflies.Add(Circle(x, y, 0.36f * s), 0xFFB52E, 0.28f).Add(Rect(x - 0.17f * s, y + 0.17f * s, 0.2f * s, 0.08f * s, 0.08f * s, 35f), 0xCFE8FF, 0.9f)
                    .Add(Rect(x + 0.17f * s, y + 0.17f * s, 0.2f * s, 0.08f * s, 0.08f * s, -35f), 0xCFE8FF, 0.9f).Add(Circle(x, y, 0.17f * s), 0xFFD54A).Add(Circle(x, y - 0.03f * s, 0.08f * s), 0xFFFBE0);
            return new[]
            {
                Icon("Weapon Fireflies", fireflies),
                Icon("Weapon Saber", new Canvas()
                    .Add(Cut(Circle(-0.52f, 0.5f, 1.18f), Circle(-0.68f, 0.68f, 1.16f)), 0x000000, 0f)
                    .Add(p => Mathf.Max(Cut(Circle(-0.45f, 0.35f, 1.05f), Circle(-0.62f, 0.5f, 1.0f))(p), Rect(0.25f, 0.18f, 0.62f, 0.68f)(p)), 0xDCE6F2)
                    .Add(Line(P(-0.2f, -0.72f), P(-0.62f, -0.78f), 0.09f), 0x7A4A28).Add(Line(P(-0.3f, -0.42f), P(-0.12f, -0.92f), 0.07f), 0xE8B23A)),
                Icon("Weapon Lightning", new Canvas().Add(Poly(0.18f, 0.92f, -0.55f, -0.08f, -0.06f, -0.08f, -0.3f, -0.92f, 0.58f, 0.2f, 0.06f, 0.2f, 0.42f, 0.92f), 0x6FC3FF).Add(Poly(0.12f, 0.7f, -0.3f, 0.04f, 0.1f, 0.04f, -0.08f, -0.5f, 0.32f, 0.1f, -0.04f, 0.1f, 0.24f, 0.7f), 0xE6F6FF)),
                Icon("Weapon Bonfire", Flame(new Canvas().Add(Arc(0, 0, 0.8f, 0.06f, 0, 359), 0xFF8A24).Add(Arc(0, 0, 0.8f, 0.025f, 0, 359), 0xFFE08A), 0f, -0.22f, 1f)),
                Icon("Weapon Horseshoes", new Canvas().Add(Arc(0, 0.1f, 0.52f, 0.2f, -50f, 230f), 0xB9C3D2).Add(Arc(0, 0.1f, 0.52f, 0.05f, -45f, 225f), 0x7C8698)
                    .Add(Circle(0, 0.62f, 0.055f), 0x3B4250).Add(Circle(0.45f, 0.36f, 0.055f), 0x3B4250).Add(Circle(-0.45f, 0.36f, 0.055f), 0x3B4250).Add(Circle(0.5f, -0.1f, 0.055f), 0x3B4250).Add(Circle(-0.5f, -0.1f, 0.055f), 0x3B4250)),
                Icon("Weapon Water", new Canvas().Add(Drop(0f, -0.25f, 0.55f, 1.1f), 0x3C9BE8).Add(Drop(-0.04f, -0.24f, 0.42f, 0.8f), 0x7CC8FF).Add(Rect(0, -0.24f, 0.075f, 0.32f, 0.03f), 0xFFFFFF).Add(Rect(0, -0.15f, 0.23f, 0.075f, 0.03f), 0xFFFFFF)),
                Icon("Weapon Bell", new Canvas().Add(Circle(0, -0.62f, 0.15f), 0x8A5A16).Add(Arc(0, 0.72f, 0.12f, 0.05f, 0, 359), 0xC98A1E)
                    .Add(Poly(-0.7f, -0.5f, -0.45f, -0.2f, -0.38f, 0.3f, -0.18f, 0.6f, 0.18f, 0.6f, 0.38f, 0.3f, 0.45f, -0.2f, 0.7f, -0.5f), 0xF0B93E).Add(Rect(0, -0.5f, 0.74f, 0.08f, 0.08f), 0xC98A1E).Add(Line(P(-0.2f, 0.36f), P(-0.28f, -0.16f), 0.05f), 0xFFE9B0)),
                Icon("Weapon Axe", new Canvas().Add(Line(P(-0.6f, -0.82f), P(0.3f, 0.72f), 0.08f), 0x8B5A33)
                    .Add(Poly(0.0f, 0.42f, 0.22f, 0.02f, 0.62f, -0.2f, 0.9f, 0.1f, 0.88f, 0.52f, 0.66f, 0.9f, 0.32f, 0.72f), 0xC9D3E0).Add(Poly(0.62f, -0.2f, 0.9f, 0.1f, 0.88f, 0.52f, 0.66f, 0.9f, 0.76f, 0.5f, 0.76f, 0.14f), 0xF4F8FF).Add(Circle(0.12f, 0.42f, 0.08f), 0xE8B23A))
            };
        }

        public Sprite[] Passives()
        {
            var necklace = new Canvas();
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.Lerp(200f, 340f, i / 10f) * Mathf.Deg2Rad;
                float r = i == 5 ? 0.17f : 0.115f;
                necklace.Add(Circle(Mathf.Cos(a) * 0.72f, 0.38f + Mathf.Sin(a) * 0.95f, r), i % 5 == 0 ? 0xE8B23A : 0xD8342F);
            }
            necklace.Add(Line(P(-0.66f, 0.1f), P(-0.34f, 0.82f), 0.03f), 0xE8B23A).Add(Line(P(0.66f, 0.1f), P(0.34f, 0.82f), 0.03f), 0xE8B23A);
            var viburnum = new Canvas().Add(Line(P(0, 0.85f), P(0, 0.1f), 0.035f), 0x4E7A3A).Add(Rect(-0.42f, 0.5f, 0.36f, 0.17f, 0.17f, -25f), 0x4E9A4A).Add(Rect(0.42f, 0.5f, 0.36f, 0.17f, 0.17f, 25f), 0x3C8040);
            foreach (var (x, y) in new[] { (-0.42f, -0.05f), (0f, 0.02f), (0.42f, -0.05f), (-0.22f, -0.34f), (0.22f, -0.34f), (0f, -0.66f) })
                viburnum.Add(Circle(x, y, 0.21f), 0xD8261F).Add(Circle(x - 0.06f, y + 0.07f, 0.05f), 0xFFC9BF);
            var embroidery = new Canvas().Add(Rect(0, 0, 0.8f, 0.8f, 0.08f), 0xF1EBDD);
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                    if ((Mathf.Abs(i) + Mathf.Abs(j)) % 2 == 0) embroidery.Add(Rect(i * 0.29f, j * 0.29f, 0.115f, 0.115f, 0f, 45f), Mathf.Abs(i) + Mathf.Abs(j) == 2 ? 0x1F1B24 : 0xC8322F);
            var flint = new Canvas().Add(Poly(-0.85f, -0.7f, -0.7f, -0.15f, -0.2f, 0.05f, 0.35f, -0.25f, 0.45f, -0.75f), 0x6F7480).Add(Poly(-0.7f, -0.15f, -0.2f, 0.05f, 0.35f, -0.25f, -0.2f, -0.3f), 0x9AA1AF);
            foreach (var (x, y, s) in new[] { (0.35f, 0.35f, 0.42f), (-0.2f, 0.62f, 0.24f), (0.75f, 0.0f, 0.18f) })
                flint.Add(Poly(x, y + s, x - s * 0.22f, y + s * 0.22f, x - s, y, x - s * 0.22f, y - s * 0.22f, x, y - s, x + s * 0.22f, y - s * 0.22f, x + s, y, x + s * 0.22f, y + s * 0.22f), 0xFFC23C);
            var amulet = new Canvas().Add(Line(P(-0.45f, 0.9f), P(0f, 0.35f), 0.03f), 0x9A6A3A).Add(Line(P(0.45f, 0.9f), P(0f, 0.35f), 0.03f), 0x9A6A3A).Add(Circle(0, -0.22f, 0.62f), 0xC98A1E).Add(Circle(0, -0.22f, 0.5f), 0xFFD061);
            for (int i = 0; i < 8; i++) amulet.Add(Line(P(0, -0.22f), P(Mathf.Cos(i * Mathf.PI / 4f) * 0.4f, -0.22f + Mathf.Sin(i * Mathf.PI / 4f) * 0.4f), 0.045f), 0xC8322F);
            amulet.Add(Circle(0, -0.22f, 0.17f), 0xFFF0C0);
            return new[]
            {
                Icon("Passive Flint", flint),
                Icon("Passive Boots", Boot(new Canvas(), 0xB5402E)),
                Icon("Passive Hourglass", new Canvas().Add(Poly(-0.5f, 0.72f, 0.5f, 0.72f, 0.06f, 0f, 0.5f, -0.72f, -0.5f, -0.72f, -0.06f, 0f), 0xCFE6F5).Add(Poly(-0.3f, 0.4f, 0.3f, 0.4f, 0f, -0.02f), 0xF0B93E).Add(Poly(-0.42f, -0.72f, 0.42f, -0.72f, 0f, -0.36f), 0xF0B93E)
                    .Add(Rect(0, 0.8f, 0.62f, 0.09f, 0.05f), 0x8B5A33).Add(Rect(0, -0.8f, 0.62f, 0.09f, 0.05f), 0x8B5A33)),
                Icon("Passive Amulet", amulet), Icon("Passive Embroidery", embroidery), Icon("Passive Necklace", necklace), Icon("Passive Viburnum", viburnum),
                Icon("Passive Candle", Flame(new Canvas().Add(Rect(0, -0.42f, 0.24f, 0.46f, 0.06f), 0xF3E3B8).Add(Rect(-0.12f, -0.2f, 0.07f, 0.24f, 0.07f), 0xFFF6DC).Add(Rect(0, -0.86f, 0.5f, 0.07f, 0.05f), 0xC98A1E).Add(Line(P(0, 0.02f), P(0, 0.18f), 0.03f), 0x3A271C), 0f, 0.3f, 0.75f))
            };
        }

        static Canvas Boot(Canvas c, int hex) => c
            .Add(Poly(-0.42f, 0.8f, 0.2f, 0.8f, 0.18f, -0.1f, 0.74f, -0.32f, 0.82f, -0.62f, -0.44f, -0.62f), hex).Add(Rect(0.18f, -0.7f, 0.66f, 0.1f, 0.05f), 0x4A3222)
            .Add(Rect(-0.11f, 0.72f, 0.38f, 0.12f, 0.05f), 0xE8B23A).Add(Line(P(-0.25f, 0.5f), P(-0.27f, -0.35f), 0.04f), 0xFFFFFF, 0.3f);

        public Sprite[] Meta()
        {
            var roots = Heart(new Canvas().Add(Line(P(0, -0.3f), P(0, -0.9f), 0.07f, 0.02f), 0x7A5232).Add(Line(P(0, -0.35f), P(-0.45f, -0.85f), 0.06f, 0.015f), 0x7A5232).Add(Line(P(0, -0.35f), P(0.45f, -0.85f), 0.06f, 0.015f), 0x7A5232), 0f, 0.2f, 1f, 0x5FB35A);
            var hand = new Canvas().Add(Rect(0, -0.35f, 0.36f, 0.36f, 0.16f), 0xE8B48C).Add(Line(P(-0.3f, -0.3f), P(-0.62f, 0.08f), 0.1f, 0.085f), 0xE8B48C);
            for (int i = 0; i < 4; i++) hand.Add(Line(P(-0.26f + i * 0.175f, -0.1f), P(-0.32f + i * 0.215f, 0.42f - Mathf.Abs(i - 1.4f) * 0.09f), 0.09f, 0.075f), 0xE8B48C);
            hand.Add(Circle(0.02f, 0.78f, 0.14f), 0x55B8FF).Add(Circle(0.02f, 0.78f, 0.06f), 0xE6F6FF).Add(Rect(0, -0.78f, 0.34f, 0.12f, 0.04f), 0xC8322F);
            return new[]
            {
                Icon("Meta Health", roots),
                Icon("Meta Power", Flame(Heart(new Canvas(), 0f, 0f, 1.15f, 0xC8322F), 0f, -0.16f, 0.62f)),
                Icon("Meta Speed", Boot(new Canvas().Add(Line(P(-0.9f, 0.3f), P(-0.55f, 0.3f), 0.045f), 0xCFE8FF).Add(Line(P(-0.95f, 0f), P(-0.55f, 0f), 0.045f), 0xCFE8FF).Add(Line(P(-0.9f, -0.3f), P(-0.6f, -0.3f), 0.045f), 0xCFE8FF), 0x3A66B0)),
                Icon("Meta Magnet", hand),
                Icon("Meta Greed", CoinShape(CoinShape(new Canvas(), -0.25f, -0.25f, 0.75f), 0.28f, 0.28f, 0.75f)),
                Icon("Meta Reroll", new Canvas().Add(Rect(-0.24f, 0.02f, 0.36f, 0.56f, 0.08f, 14f), 0x6A4E9A).Add(Rect(0.2f, -0.02f, 0.36f, 0.56f, 0.08f, -10f), 0xF1EBDD).Add(Rect(0.2f, -0.02f, 0.15f, 0.15f, 0f, 35f), 0xC8322F)),
                Icon("Meta Revive", new Canvas().Add(Drop(0f, -0.25f, 0.55f, 1.1f), 0x2FB5A8).Add(Drop(-0.04f, -0.24f, 0.42f, 0.8f), 0x8AF0DF).Add(p => Heart0(p), 0xFFFFFF)),
                Icon("Meta Wormwood", Wormwood())
            };
        }

        static Canvas Wormwood()
        {
            var c = new Canvas().Add(Line(P(0, -0.92f), P(0.04f, 0.86f), 0.045f, 0.03f), 0x6E8A5E);
            for (int i = 0; i < 6; i++)
            {
                float y = -0.5f + i * 0.24f, reach = 0.62f - i * 0.075f;
                foreach (int side in new[] { -1, 1 })
                    c.Add(Line(P(0, y), P(side * reach, y + 0.26f), 0.075f, 0.02f), i % 2 == 0 ? 0x9DB88C : 0x86A578).Add(Line(P(side * reach * 0.5f, y + 0.12f), P(side * reach * 0.62f, y + 0.36f), 0.05f, 0.015f), 0xB4CBA2);
            }
            foreach (var (x, y) in new[] { (0.04f, 0.84f), (-0.16f, 0.66f), (0.2f, 0.62f), (-0.08f, 0.48f) }) c.Add(Circle(x, y, 0.085f), 0xF0D860);
            return c;
        }

        // ---------- Світи, чари, страви ----------

        static Canvas Snowflake(Canvas c, float x, float y, float s, int hex)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + Mathf.PI / 6f;
                var d = P(Mathf.Cos(a), Mathf.Sin(a));
                var center = P(x, y);
                c.Add(Line(center, center + d * (0.82f * s), 0.055f * s), hex);
                foreach (float turn in new[] { -0.75f, 0.75f }) c.Add(Line(center + d * (0.46f * s), center + d * (0.46f * s) + P(Mathf.Cos(a + turn), Mathf.Sin(a + turn)) * (0.28f * s), 0.042f * s), hex);
            }
            return c.Add(Circle(x, y, 0.13f * s), 0xFFFFFF);
        }

        static Canvas Spruce(Canvas c, float x, float y, float s, int leaf, int light)
        {
            c.Add(Rect(x, y - 0.72f * s, 0.08f * s, 0.2f * s), 0x5C4232);
            for (int i = 0; i < 3; i++)
            {
                float bottom = y - 0.56f * s + i * 0.4f * s, half = (0.56f - i * 0.13f) * s;
                c.Add(Poly(x - half, bottom, x + half, bottom, x, bottom + 0.66f * s), leaf).Add(Poly(x - half, bottom, x, bottom + 0.06f * s, x, bottom + 0.66f * s), light);
            }
            return c;
        }

        public Sprite[] Worlds()
        {
            var swamp = new Canvas().Add(Rect(0, -0.56f, 0.86f, 0.24f, 0.24f), 0x3A4A2A).Add(Rect(-0.1f, -0.5f, 0.6f, 0.1f, 0.1f), 0x5C7038);
            foreach (var (x, lean, h) in new[] { (-0.42f, -0.12f, 0.62f), (0.02f, 0.06f, 0.92f), (0.44f, 0.16f, 0.5f) })
                swamp.Add(Line(P(x, -0.5f), P(x + lean, h), 0.035f), 0x8FA04A).Add(Line(P(x + lean * 0.62f, h - 0.44f), P(x + lean * 0.9f, h - 0.14f), 0.105f), 0x8A5C36);
            swamp.Add(Line(P(-0.42f, -0.5f), P(-0.74f, 0.12f), 0.05f, 0.01f), 0x8FA04A).Add(Line(P(0.44f, -0.5f), P(0.82f, 0.0f), 0.05f, 0.01f), 0x8FA04A).Add(Circle(0.3f, -0.5f, 0.07f), 0xA8E05A).Add(Circle(0.45f, -0.4f, 0.045f), 0xA8E05A);
            var frost = new Canvas().Add(Poly(-0.95f, -0.62f, -0.36f, 0.5f, 0.05f, -0.2f, 0.36f, 0.86f, 0.95f, -0.62f), 0x5E7FA8).Add(Poly(0.36f, 0.86f, 0.1f, 0.12f, 0.28f, 0.26f, 0.42f, 0.08f, 0.62f, 0.2f), 0xF2F8FF).Add(Poly(-0.36f, 0.5f, -0.6f, 0.05f, -0.42f, 0.14f, -0.28f, 0f, -0.14f, 0.12f), 0xF2F8FF).Add(Rect(0, -0.66f, 0.92f, 0.12f, 0.1f), 0xDCEAF8);
            Snowflake(frost, -0.58f, 0.68f, 0.3f, 0xDFF2FF);
            var ashes = Flame(new Canvas().Add(Poly(-0.92f, -0.7f, -0.3f, 0.36f, 0.3f, 0.36f, 0.92f, -0.7f), 0x4A3A40).Add(Poly(-0.3f, 0.36f, 0.3f, 0.36f, 0.14f, 0.12f, 0.02f, 0.26f, -0.12f, 0.02f), 0xFF7A1F).Add(Line(P(0.1f, 0.2f), P(0.24f, -0.62f), 0.075f, 0.05f), 0xFF7A1F).Add(Line(P(-0.12f, 0.1f), P(-0.36f, -0.6f), 0.06f, 0.035f), 0xFFC23C), 0f, 0.42f, 0.55f);
            return new[]
            {
                Icon("World Forest", Spruce(Spruce(Spruce(new Canvas(), -0.42f, -0.1f, 0.78f, 0x2F6B4A, 0x3A7D52), 0.46f, -0.14f, 0.72f, 0x2F6B4A, 0x3A7D52), 0.02f, 0.02f, 1f, 0x3A7D52, 0x57A56C)),
                Icon("World Swamp", swamp), Icon("World Frost", frost), Icon("World Ashes", ashes)
            };
        }

        public Sprite[] DebuffSet()
        {
            var poison = new Canvas().Add(Drop(0f, -0.25f, 0.55f, 1.1f), 0x3F9A34).Add(Drop(-0.04f, -0.24f, 0.42f, 0.8f), 0x74D84A)
                .Add(Circle(0, -0.16f, 0.27f), 0xF2F6E8).Add(Rect(0, -0.44f, 0.15f, 0.13f, 0.04f), 0xF2F6E8).Add(Circle(-0.105f, -0.19f, 0.075f), 0x1F3A1C).Add(Circle(0.105f, -0.19f, 0.075f), 0x1F3A1C);
            var mire = Boot(new Canvas(), 0x8A6A44).Add(Rect(0.1f, -0.62f, 0.86f, 0.3f, 0.28f), 0x4E5A2C).Add(Rect(0.0f, -0.5f, 0.62f, 0.1f, 0.1f), 0x7C8A44).Add(Circle(0.62f, -0.28f, 0.08f), 0x7C8A44).Add(Circle(-0.56f, -0.24f, 0.06f), 0x7C8A44);
            var curse = new Canvas().Add(Poly(-0.95f, 0f, -0.5f, 0.42f, 0f, 0.56f, 0.5f, 0.42f, 0.95f, 0f, 0.5f, -0.42f, 0f, -0.56f, -0.5f, -0.42f), 0xD9A8FF).Add(Circle(0, 0, 0.42f), 0x7A2FC0).Add(Circle(0, 0, 0.29f), 0xB860FF).Add(Rect(0, 0, 0.07f, 0.3f, 0.07f), 0x1B0F28).Add(Circle(0.12f, 0.14f, 0.06f), 0xFFFFFF);
            foreach (float x in new[] { -0.5f, 0f, 0.5f }) curse.Add(Line(P(x * 0.9f, 0.6f - Mathf.Abs(x) * 0.2f), P(x * 1.25f, 0.9f - Mathf.Abs(x) * 0.25f), 0.05f, 0.02f), 0xD9A8FF);
            return new[]
            {
                Icon("Debuff Poison", poison), Icon("Debuff Mire", mire), Icon("Debuff Chill", Snowflake(new Canvas(), 0f, 0f, 1.08f, 0x9AD8FF)),
                Icon("Debuff Burn", Flame(Flame(new Canvas(), -0.36f, -0.3f, 0.72f), 0.12f, -0.36f, 1.24f)), Icon("Debuff Curse", curse)
            };
        }

        static Canvas Bowl(Canvas c, int body, int soup) => c
            .Add(p => Mathf.Max(Circle(0, -0.06f, 0.82f)(p), p.y + 0.06f), body).Add(Rect(0, -0.84f, 0.34f, 0.08f, 0.05f), body).Add(Rect(0, -0.06f, 0.88f, 0.13f, 0.13f), 0xF1EBDD).Add(Rect(0, -0.05f, 0.76f, 0.08f, 0.08f), soup);

        public Sprite[] Meals()
        {
            var borshch = Bowl(new Canvas(), 0x3A66B0, 0xB3202A).Add(Circle(0.12f, 0.04f, 0.17f), 0xF7F4EC).Add(Circle(0.2f, 0.12f, 0.06f), 0x5FB35A).Add(Circle(0.03f, 0.13f, 0.05f), 0x5FB35A);
            foreach (float x in new[] { -0.4f, 0f, 0.4f }) borshch.Add(Line(P(x, 0.32f), P(x + 0.1f, 0.54f), 0.04f), 0xFFFFFF, 0.6f).Add(Line(P(x + 0.1f, 0.54f), P(x, 0.8f), 0.04f, 0.015f), 0xFFFFFF, 0.6f);
            var uzvar = new Canvas().Add(Arc(0.56f, -0.1f, 0.26f, 0.07f, -100f, 100f), 0x9A4B35).Add(Poly(-0.5f, 0.42f, 0.5f, 0.42f, 0.62f, -0.3f, 0.4f, -0.82f, -0.4f, -0.82f, -0.62f, -0.3f), 0x9A4B35).Add(Rect(0, 0.44f, 0.56f, 0.12f, 0.12f), 0xC2694A).Add(Rect(0, 0.45f, 0.44f, 0.06f, 0.06f), 0x5A1F2A)
                .Add(Circle(-0.2f, -0.2f, 0.13f), 0xE8B23A).Add(Circle(0.12f, -0.32f, 0.1f), 0xD8342F).Add(Circle(0.24f, -0.06f, 0.09f), 0xD8342F).Add(Line(P(-0.2f, 0.6f), P(-0.12f, 0.9f), 0.04f, 0.015f), 0xFFFFFF, 0.6f).Add(Line(P(0.16f, 0.6f), P(0.26f, 0.92f), 0.04f, 0.015f), 0xFFFFFF, 0.6f);
            var honey = new Canvas().Add(Arc(0.52f, -0.12f, 0.3f, 0.08f, -95f, 95f), 0x8B5A33).Add(Rect(0, -0.14f, 0.52f, 0.66f, 0.1f), 0xB58A5A).Add(Rect(-0.24f, -0.2f, 0.05f, 0.5f), 0x8B5A33).Add(Rect(0.1f, -0.2f, 0.05f, 0.5f), 0x8B5A33).Add(Rect(0, -0.56f, 0.55f, 0.07f, 0.03f), 0x5B5F6B).Add(Rect(0, 0.2f, 0.55f, 0.07f, 0.03f), 0x5B5F6B)
                .Add(p => Mathf.Min(Circle(-0.3f, 0.54f, 0.22f)(p), Mathf.Min(Circle(0.02f, 0.62f, 0.27f)(p), Circle(0.34f, 0.54f, 0.21f)(p))), 0xFFF3C8).Add(Rect(-0.42f, 0.28f, 0.1f, 0.24f, 0.1f), 0xFFF3C8);
            var varenyky = new Canvas().Add(Rect(0, -0.46f, 0.94f, 0.2f, 0.2f), 0x3A66B0).Add(Rect(0, -0.4f, 0.84f, 0.12f, 0.12f), 0xF1EBDD);
            foreach (var (x, y) in new[] { (-0.42f, -0.18f), (0.42f, -0.18f), (0f, 0.02f), (0f, -0.24f) })
            {
                varenyky.Add(p => Mathf.Max(Circle(x, y - 0.12f, 0.42f)(p), y - 0.12f - p.y), 0xF3E3B8).Add(Arc(x, y - 0.12f, 0.35f, 0.025f, 14f, 166f), 0xC9AE78);
                for (int i = 1; i < 6; i++) varenyky.Add(Circle(x + Mathf.Cos(i * Mathf.PI / 6f) * 0.4f, y - 0.12f + Mathf.Sin(i * Mathf.PI / 6f) * 0.4f, 0.055f), 0xFFF3D2);
            }
            return new[] { Icon("Meal Borshch", borshch), Icon("Meal Uzvar", uzvar), Icon("Meal Honey", honey), Icon("Meal Varenyky", varenyky) };
        }

        static float Heart0(Vector2 p) => Mathf.Min(Circle(-0.12f, -0.17f, 0.15f)(p), Mathf.Min(Circle(0.12f, -0.17f, 0.15f)(p), Poly(-0.25f, -0.24f, 0f, -0.55f, 0.25f, -0.24f, 0f, -0.1f)(p)));

        public void Common(Art art)
        {
            art.heart = Icon("Heart", Heart(new Canvas(), 0f, 0.05f, 1.2f, 0xE0403A));
            art.coinIcon = Icon("Coin", CoinShape(new Canvas(), 0f, 0f, 1.15f));
            art.skull = Icon("Skull", new Canvas().Add(Circle(0, 0.18f, 0.62f), 0xE3DAC2).Add(Rect(0, -0.45f, 0.34f, 0.3f, 0.08f), 0xE3DAC2).Add(Circle(-0.25f, 0.1f, 0.18f), 0x1B1A20).Add(Circle(0.25f, 0.1f, 0.18f), 0x1B1A20)
                .Add(Poly(0, -0.05f, -0.09f, -0.24f, 0.09f, -0.24f), 0x1B1A20).Add(Rect(-0.12f, -0.6f, 0.03f, 0.14f), 0x1B1A20).Add(Rect(0.12f, -0.6f, 0.03f, 0.14f), 0x1B1A20));
            art.lantern = Icon("Lantern", LanternIcon());
            var gate = new Canvas().Add(p => Mathf.Min(Circle(0, 0.1f, 0.82f)(p), Rect(0, -0.42f, 0.82f, 0.5f, 0.05f)(p)), 0x6F7480).Add(p => Mathf.Min(Circle(0, 0.1f, 0.54f)(p), Rect(0, -0.42f, 0.54f, 0.5f)(p)), 0x2A1650);
            for (int i = 0; i < 3; i++) gate.Add(Arc(0, -0.06f, 0.14f + i * 0.15f, 0.045f, i * 110f, i * 110f + 215f), i == 1 ? 0xD9A8FF : 0x8FD8FF);
            art.gateIcon = Icon("Gate", gate.Add(Circle(0, -0.06f, 0.075f), 0xFFFFFF).Add(Rect(0, 0.78f, 0.13f, 0.15f, 0.04f), 0xE8B23A));
            art.emberIcon = Icon("Ember", Flame(new Canvas().Add(Circle(0, -0.2f, 0.74f), 0xFF8A24, 0.35f).Add(Circle(0, -0.24f, 0.54f), 0x8A2A18).Add(Circle(-0.03f, -0.22f, 0.45f), 0xE8501C), 0f, -0.2f, 1.15f));
            art.circle = Save("Circle", 256, new Canvas().Add(Circle(0, 0, 0.98f), 0xFFFFFF).Render(256, 0f), 0);
            art.pointer = Save("Pointer", 128, new Canvas().Add(Poly(0f, 0.98f, -0.34f, 0.62f, 0.34f, 0.62f), 0xFFFFFF).Add(Arc(0, 0, 0.56f, 0.045f, 0, 359), 0xFFFFFF, 0.8f).Render(128, 0f), 0);

            const int size = 128;
            var glow = new Color[size * size];
            var panel = new Color[size * size];
            var shape = Rect(0, 0, 0.97f, 0.97f, 0.34f);
            for (int i = 0; i < glow.Length; i++)
            {
                var p = new Vector2((i % size + 0.5f) / size * 2f - 1f, (i / size + 0.5f) / size * 2f - 1f);
                float fade = Mathf.Clamp01(1f - p.magnitude);
                glow[i] = new Color(1f, 1f, 1f, fade * fade);
                float d = shape(p);
                float body = Mathf.Clamp01(0.5f - d * size / 2.2f);
                float edge = Mathf.Clamp01(1f - Mathf.Abs(d + 0.035f) * 32f);
                float tone = 0.86f + 0.14f * edge;
                panel[i] = new Color(tone, tone, tone, body);
            }
            art.glow = Save("Glow", size, glow, 0);
            art.panel = Save("Panel", size, panel, 30);
        }

        static Canvas LanternIcon() => Flame(new Canvas().Add(Arc(0, 0.62f, 0.2f, 0.05f, 0, 180), 0x8E93A0).Add(Circle(0, -0.18f, 0.6f), 0xFFB52E, 0.25f).Add(Rect(0, -0.16f, 0.36f, 0.48f, 0.06f), 0xFFE7A8)
            .Add(Poly(-0.52f, 0.3f, 0.52f, 0.3f, 0.16f, 0.62f, -0.16f, 0.62f), 0x5B5F6B).Add(Rect(0, -0.7f, 0.5f, 0.1f, 0.04f), 0x5B5F6B).Add(Rect(-0.36f, -0.16f, 0.04f, 0.5f), 0x5B5F6B).Add(Rect(0.36f, -0.16f, 0.04f, 0.5f), 0x5B5F6B), 0f, -0.36f, 0.55f);

        /// <summary>Іконка програми: ліхтар на нічному тлі.</summary>
        public Texture2D AppIcon()
        {
            const int size = 256;
            var pixels = LanternIcon().Render(size, 0.05f);
            var back = Rect(0, 0, 0.98f, 0.98f, 0.36f);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = new Vector2((i % size + 0.5f) / size * 2f - 1f, (i / size + 0.5f) / size * 2f - 1f);
                float glow = Mathf.Clamp01(1f - (p - new Vector2(0f, -0.15f)).magnitude);
                var color = Color.Lerp(new Color(0.06f, 0.06f, 0.14f), new Color(0.62f, 0.36f, 0.12f), glow * glow);
                color = Color.Lerp(color, pixels[i], pixels[i].a);
                color.a = Mathf.Clamp01(0.5f - back(p) * size / 2.2f);
                pixels[i] = color;
            }
            return Save("App Icon", size, pixels, 0).texture;
        }

        /// <summary>Портрет із заокругленими кутами: зменшує знімок удвічі для гладких країв.</summary>
        public Sprite Portrait(string name, Color[] shot, int shotSize)
        {
            int size = shotSize / 2;
            var pixels = new Color[size * size];
            var frame = Rect(0, 0, 0.98f, 0.98f, 0.2f);
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % size, y = i / size, at = y * 2 * shotSize + x * 2;
                pixels[i] = (shot[at] + shot[at + 1] + shot[at + shotSize] + shot[at + shotSize + 1]) / 4f;
                var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                pixels[i] *= 1.12f - 0.34f * p.sqrMagnitude * 0.6f;
                pixels[i].a = Mathf.Clamp01(0.5f - frame(p) * size / 2.2f);
            }
            return Save("Portrait " + name, size, pixels, 0);
        }

        Sprite Icon(string name, Canvas canvas) => Save(name, 160, canvas.Render(160, 0.07f), 0);

        Sprite Save(string name, int size, Color[] pixels, int border)
        {
            string path = $"{folder}/{name}.png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = border == 0;
            importer.spriteBorder = Vector4.one * border * size / 128f;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
