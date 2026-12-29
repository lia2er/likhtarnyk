using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Likhtarnyk.EditorTools
{
    /// <summary>Кольори єдиної палітри. Після Glow — ті, що світяться.</summary>
    public enum Pal
    {
        Skin, SkinDark, Linen, Red, DarkRed, Black, Brown, DarkBrown, Straw, Blue, DarkBlue, Green, Grey, White, Hair,
        Stone, StoneDark, StoneLight, Moss, Leaf1, Leaf2, Leaf3, LeafDark, LeafOlive, Trunk, TrunkDark, Birch, Wood, WoodLight,
        Grass1, Grass2, Grass3, FlowerBlue, FlowerWhite, FlowerRed, Mushroom,
        Shade, ShadeDark, ShadeLight, Bat, BatWing, Upyr, UpyrDark, UpyrCoat, Swamp, SwampDark, SwampLight,
        Fur, FurDark, FurLight, KingFur, KingDark, Bone, Dress, DressDark, Viy, ViyDark, Iron, Steel, Gold, Dough,
        Mud, MudDark, Reed, Sedge, SedgeDark, SickLeaf, SickLeafDark, Marigold,
        Snow, SnowShade, Ice, IceDark, Pine, PineDark, DryGrass,
        Ash, AshDark, Char, Basalt, BasaltLight, Brick, BrickDark,
        Leech, LeechLight, Drowned, DrownedDark, Kelp, Imp, ImpDark, Vodianyk, VodianykDark, VodianykBelly, Scale, ScaleDark, ScaleBelly, Hag,
        Plaster, PlasterDark, Plank, PlankDark, Beam, Tile, Night, Beer,
        GlowYellow, GlowRed, GlowGreen, GlowBlue, GlowFlame, GlowCore, GlowGold, GlowWhite, GlowViy, GlowDress,
        GlowTeal, GlowIce, GlowLava, GlowPurple
    }

    public static class Palette
    {
        public const int Size = 16; // клітинок на сторону

        static readonly Dictionary<Pal, Color> Colors = new Dictionary<Pal, Color>
        {
            [Pal.Skin] = C(0xE8B48C), [Pal.SkinDark] = C(0xC98F68), [Pal.Linen] = C(0xEDE6D6), [Pal.Red] = C(0xC8322F),
            [Pal.DarkRed] = C(0x7E2026), [Pal.Black] = C(0x1B1A20), [Pal.Brown] = C(0x7A5232), [Pal.DarkBrown] = C(0x4A3222),
            [Pal.Straw] = C(0xDDB865), [Pal.Blue] = C(0x3A66B0), [Pal.DarkBlue] = C(0x24365E), [Pal.Green] = C(0x3F6B45),
            [Pal.Grey] = C(0x7F8088), [Pal.White] = C(0xF4F3F0), [Pal.Hair] = C(0x3A271C),
            [Pal.Stone] = C(0x6F7480), [Pal.StoneDark] = C(0x4C515D), [Pal.StoneLight] = C(0x8E93A0), [Pal.Moss] = C(0x55733F),
            [Pal.Leaf1] = C(0x2F6B4A), [Pal.Leaf2] = C(0x3A7D52), [Pal.Leaf3] = C(0x4B9160), [Pal.LeafDark] = C(0x244F3E), [Pal.LeafOlive] = C(0x6E8A3E),
            [Pal.Trunk] = C(0x5C4232), [Pal.TrunkDark] = C(0x3E2E27), [Pal.Birch] = C(0xD9D6CC), [Pal.Wood] = C(0x7D5A3A), [Pal.WoodLight] = C(0xB58A5A),
            [Pal.Grass1] = C(0x3C7348), [Pal.Grass2] = C(0x4C8A50), [Pal.Grass3] = C(0x2F5E44),
            [Pal.FlowerBlue] = C(0x6D8CF0), [Pal.FlowerWhite] = C(0xF2F0E2), [Pal.FlowerRed] = C(0xDE4B40), [Pal.Mushroom] = C(0xC9452F),
            [Pal.Shade] = C(0x4B3673), [Pal.ShadeDark] = C(0x30234E), [Pal.ShadeLight] = C(0x6A4E9A), [Pal.Bat] = C(0x5A3560), [Pal.BatWing] = C(0x8A4A78),
            [Pal.Upyr] = C(0xA9B59A), [Pal.UpyrDark] = C(0x7C8A73), [Pal.UpyrCoat] = C(0x6B2430),
            [Pal.Swamp] = C(0x5E8C3E), [Pal.SwampDark] = C(0x3F6433), [Pal.SwampLight] = C(0x9BBF55),
            [Pal.Fur] = C(0x77707A), [Pal.FurDark] = C(0x524C58), [Pal.FurLight] = C(0xA39CA2), [Pal.KingFur] = C(0x43303C), [Pal.KingDark] = C(0x2A1E28),
            [Pal.Bone] = C(0xE3DAC2), [Pal.Dress] = C(0xBFD3E6), [Pal.DressDark] = C(0x7E9CC0), [Pal.Viy] = C(0x6A5648), [Pal.ViyDark] = C(0x463A34),
            [Pal.Iron] = C(0x5B5F6B), [Pal.Steel] = C(0xC4CCD8), [Pal.Gold] = C(0xE8B23A), [Pal.Dough] = C(0xF0E2BE),
            [Pal.GlowYellow] = C(0xFFD54A), [Pal.GlowRed] = C(0xFF4030), [Pal.GlowGreen] = C(0x5CFF7A), [Pal.GlowBlue] = C(0x55B8FF),
            [Pal.GlowFlame] = C(0xFF8A24), [Pal.GlowCore] = C(0xFFE08A), [Pal.GlowGold] = C(0xFFC23C), [Pal.GlowWhite] = C(0xFFF6E0),
            [Pal.GlowViy] = C(0xFF6A1E), [Pal.GlowDress] = C(0x9FC8FF),
            [Pal.Mud] = C(0x4A4632), [Pal.MudDark] = C(0x2F2F24), [Pal.Reed] = C(0x6B4A2E), [Pal.Sedge] = C(0x6F7F3A), [Pal.SedgeDark] = C(0x4A5C34),
            [Pal.SickLeaf] = C(0x5C6E38), [Pal.SickLeafDark] = C(0x38492F), [Pal.Marigold] = C(0xE8C040),
            [Pal.Snow] = C(0xE6EEF8), [Pal.SnowShade] = C(0xAFC2DC), [Pal.Ice] = C(0x9FD4F0), [Pal.IceDark] = C(0x5E93C2), [Pal.Pine] = C(0x2F5A5C), [Pal.PineDark] = C(0x213F47), [Pal.DryGrass] = C(0xA9A58C),
            [Pal.Ash] = C(0x6A6266), [Pal.AshDark] = C(0x443E44), [Pal.Char] = C(0x262226), [Pal.Basalt] = C(0x3B363C), [Pal.BasaltLight] = C(0x585058), [Pal.Brick] = C(0x9A4B35), [Pal.BrickDark] = C(0x6A3228),
            [Pal.Leech] = C(0x5B2A3C), [Pal.LeechLight] = C(0x8F4658), [Pal.Drowned] = C(0x7FA8A0), [Pal.DrownedDark] = C(0x4F7A78), [Pal.Kelp] = C(0x3A6A48), [Pal.Imp] = C(0x8A3428), [Pal.ImpDark] = C(0x4E2220),
            [Pal.Vodianyk] = C(0x3F7A5A), [Pal.VodianykDark] = C(0x2A5546), [Pal.VodianykBelly] = C(0xA8C48A), [Pal.Scale] = C(0x6C7694), [Pal.ScaleDark] = C(0x343A50), [Pal.ScaleBelly] = C(0xFFB01E), [Pal.Hag] = C(0x5E4A78),
            [Pal.Plaster] = C(0xE2D5BC), [Pal.PlasterDark] = C(0xB8A88C), [Pal.Plank] = C(0x8A6340), [Pal.PlankDark] = C(0x6E4C32), [Pal.Beam] = C(0x4A3224), [Pal.Tile] = C(0x4F7FB0), [Pal.Night] = C(0x1C2A50), [Pal.Beer] = C(0xD89A34),
            [Pal.GlowTeal] = C(0x3CFFD0), [Pal.GlowIce] = C(0xA8E4FF), [Pal.GlowLava] = C(0xFF5A1E), [Pal.GlowPurple] = C(0xC060FF)
        };

        static Color C(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);

        public static Vector2 Uv(Pal pal)
        {
            int index = (int)pal;
            return new Vector2((index % Size + 0.5f) / Size, (index / Size + 0.5f) / Size);
        }

        public static Color Of(Pal pal) => Colors[pal];

        public static Color Emission(Pal pal)
        {
            if (pal < Pal.GlowYellow) return Color.black;
            return pal == Pal.GlowDress ? Colors[pal] * 0.35f : Colors[pal];
        }
    }

    /// <summary>Складає low-poly моделі з простих тіл. Нормалі пласкі, колір — через UV палітри.</summary>
    public sealed class MeshKit
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();

        /// <summary>Поточне перетворення для всіх нових тіл.</summary>
        public Matrix4x4 Space = Matrix4x4.identity;

        public MeshKit At(Vector3 position, Vector3 euler = default, float scale = 1f)
        {
            Space = Matrix4x4.TRS(position, Quaternion.Euler(euler), Vector3.one * scale);
            return this;
        }

        public MeshKit Reset()
        {
            Space = Matrix4x4.identity;
            return this;
        }

        /// <summary>Трикутник, повернутий назовні від center.</summary>
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 center, Pal pal)
        {
            a = Space.MultiplyPoint3x4(a);
            b = Space.MultiplyPoint3x4(b);
            c = Space.MultiplyPoint3x4(c);
            center = Space.MultiplyPoint3x4(center);
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(normal, (a + b + c) / 3f - center) < 0f) (b, c) = (c, b);
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            var uv = Palette.Uv(pal);
            uvs.Add(uv);
            uvs.Add(uv);
            uvs.Add(uv);
        }

        /// <summary>Зрізаний конус від точки до точки.</summary>
        public MeshKit Tube(Vector3 from, Vector3 to, float r0, float r1, int sides, Pal pal, Pal? cap = null)
        {
            var axis = to - from;
            var rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            var middle = (from + to) / 2f;
            for (int i = 0; i < sides; i++)
            {
                Vector3 p0 = rotation * Circle(i, sides), p1 = rotation * Circle(i + 1, sides);
                Vector3 a = from + p0 * r0, b = from + p1 * r0, c = to + p0 * r1, d = to + p1 * r1;
                Tri(a, b, c, middle, pal);
                Tri(b, d, c, middle, pal);
                Tri(from, a, b, middle, cap ?? pal);
                Tri(to, c, d, middle, cap ?? pal);
            }
            return this;
        }

        public MeshKit Cone(Vector3 at, float r0, float r1, float height, int sides, Pal pal, Pal? cap = null) =>
            Tube(at, at + Vector3.up * height, r0, r1, sides, pal, cap);

        public MeshKit Box(Vector3 center, Vector3 size, Pal pal, Vector3 euler = default)
        {
            var rotation = Quaternion.Euler(euler);
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = center + rotation * Vector3.Scale(size / 2f, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
            int[] quads = { 0, 1, 3, 2, 4, 5, 7, 6, 0, 1, 5, 4, 2, 3, 7, 6, 0, 2, 6, 4, 1, 3, 7, 5 };
            for (int i = 0; i < quads.Length; i += 4)
            {
                Tri(corners[quads[i]], corners[quads[i + 1]], corners[quads[i + 2]], center, pal);
                Tri(corners[quads[i]], corners[quads[i + 2]], corners[quads[i + 3]], center, pal);
            }
            return this;
        }

        public MeshKit Gem(Vector3 center, Vector3 size, Pal pal)
        {
            Vector3 up = center + Vector3.up * size.y / 2f, down = center - Vector3.up * size.y / 2f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = center + Vector3.Scale(Circle(i, 4), size / 2f), b = center + Vector3.Scale(Circle(i + 1, 4), size / 2f);
                Tri(up, a, b, center, pal);
                Tri(down, a, b, center, pal);
            }
            return this;
        }

        /// <summary>Ікосфера; jitter робить її схожою на камінь чи крону.</summary>
        public MeshKit Ball(Vector3 center, Vector3 radii, int detail, Pal pal, float jitter = 0f, int seed = 1, Pal? top = null)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var points = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
            var faces = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int step = 0; step < detail; step++)
            {
                var middles = new Dictionary<(int, int), int>();
                int Middle(int a, int b)
                {
                    var key = a < b ? (a, b) : (b, a);
                    if (middles.TryGetValue(key, out int index)) return index;
                    points.Add(((points[a] + points[b]) / 2f).normalized);
                    return middles[key] = points.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }
            var random = new System.Random(seed);
            var shaped = new Vector3[points.Count];
            for (int i = 0; i < points.Count; i++)
                shaped[i] = center + Vector3.Scale(points[i] * (1f + jitter * ((float)random.NextDouble() * 2f - 1f)), radii);
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = shaped[faces[i]], b = shaped[faces[i + 1]], c = shaped[faces[i + 2]];
                bool isTop = top.HasValue && ((points[faces[i]] + points[faces[i + 1]] + points[faces[i + 2]]) / 3f).y > 0.45f;
                Tri(a, b, c, center, isTop ? top.Value : pal);
            }
            return this;
        }

        /// <summary>Тонка двостороння пластина за контуром (опуклим).</summary>
        public MeshKit Sheet(Pal pal, params Vector3[] outline)
        {
            var normal = Vector3.Cross(outline[1] - outline[0], outline[2] - outline[0]).normalized * 0.01f;
            for (int i = 1; i < outline.Length - 1; i++)
            {
                Tri(outline[0], outline[i], outline[i + 1], outline[0] + normal, pal);
                Tri(outline[0], outline[i], outline[i + 1], outline[0] - normal, pal);
            }
            return this;
        }

        static Vector3 Circle(int i, int sides)
        {
            float angle = i * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        public Mesh Build(string name)
        {
            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- Пласкі фігури для ефектів (колір вершин = прозорість) ----------

        public static Mesh Flat(string name, int segments, float fromAngle, float toAngle, float inner, float outer, float innerAlpha, float outerAlpha, bool taper = false)
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = Mathf.Lerp(fromAngle, toAngle, t) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float thickness = taper ? Mathf.Sin(t * Mathf.PI) : 1f;
                points.Add(direction * Mathf.Lerp(outer, inner, thickness));
                points.Add(direction * outer);
                colors.Add(new Color(1f, 1f, 1f, innerAlpha));
                colors.Add(new Color(1f, 1f, 1f, outerAlpha));
                if (i == segments) break;
                int k = i * 2;
                triangles.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            return FlatMesh(name, points, colors, triangles);
        }

        public static Mesh Strip(string name, float length, float width)
        {
            float w = width / 2f;
            var points = new List<Vector3> { new Vector3(-w, 0, 0), new Vector3(w, 0, 0), new Vector3(-w, 0, length - w), new Vector3(w, 0, length - w), new Vector3(0, 0, length + w * 0.6f) };
            var full = Color.white;
            var faint = new Color(1f, 1f, 1f, 0.35f);
            return FlatMesh(name, points, new List<Color> { faint, faint, full, full, full }, new List<int> { 0, 2, 1, 1, 2, 3, 2, 4, 3 });
        }

        static Mesh FlatMesh(string name, List<Vector3> points, List<Color> colors, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, new Vector2[points.Count]);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
