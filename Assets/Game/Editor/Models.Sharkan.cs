using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Likhtarnyk.EditorTools
{
    /// <summary>
    /// Шаркань: ящірка, що дев'ять літ не чула людського голосу й виросла в триголове чудовисько.
    /// З вигляду — плямиста карпатська саламандра.
    /// </summary>
    public sealed partial class Models
    {
        // Бічні голови дивляться туди, куди б'ють бічні конуси вогню в BossBrains.
        const float SharkanSpread = 52f;

        GameObject Zmii()
        {
            var m = NewModel("Zmii");
            Limb(m, "Body", V(0, 0.6f, 0), SharkanBody);
            Limb(m, "Head", V(0, 0.72f, 0.92f), (k, hide) => SharkanHead(k, hide, 0, 1f));
            Limb(m, "Tail", V(0, 0.58f, -1.3f), SharkanTail);
            foreach (int side in Sides)
            {
                Limb(m, side < 0 ? "HeadL" : "HeadR", V(side * 0.56f, 0.7f, 0.66f), (k, hide) => SharkanHead(k, hide, side, 0.92f), side * SharkanSpread);
                Limb(m, side < 0 ? "LegL" : "LegR", V(side * 0.6f, 0.62f, 0.12f), (k, hide) => SharkanLeg(k, hide, side, 0.62f,
                    V(side * 0.6f, 0.2f, -0.16f), V(side * 0.98f, -0.44f, 0.12f), 35f));
                Limb(m, side < 0 ? "LegL2" : "LegR2", V(side * 0.46f, 0.58f, -1f), (k, hide) => SharkanLeg(k, hide, side, 0.58f,
                    V(side * 0.66f, 0.2f, 0.2f), V(side * 1f, -0.4f, -0.14f), 65f));
            }
            return SaveEnemy(m.root);
        }

        void SharkanBody(MeshKit k, Hide hide)
        {
            // Приплюснуте: найширше в ребрах, вузьке в попереку.
            hide.Shape(k, 12, 0.75f, (0f, 0f, -1.6f, 0.34f, 0.28f), (0f, 0.02f, -1.2f, 0.56f, 0.39f), (0f, 0.03f, -0.65f, 0.7f, 0.45f), (0f, 0.04f, -0.08f, 0.88f, 0.5f),
                (0f, 0.04f, 0.45f, 0.88f, 0.48f), (0f, 0.02f, 0.88f, 0.72f, 0.41f), (0f, 0.08f, 1.08f, 0.3f, 0.2f));
            // Темна смуга вздовж хребта, світліші боки: контур видно й на бурій землі.
            hide.Cover((ring, side) => side == 0 || side == 5 || side == 6 || side == 11 ? Pal.ScaleDark : Pal.Scale);
            // Найбільші плями на спині, врозбій; дрібні поміж ними.
            hide.Spot(1.15f, 0.8f, 0.19f, Pal.ScaleBelly).Spot(2.1f, -0.7f, 0.27f, Pal.ScaleBelly).Spot(3f, 1f, 0.31f, Pal.ScaleBelly).Spot(3.95f, -1f, 0.25f, Pal.ScaleBelly).Spot(4.75f, 0.7f, 0.17f, Pal.ScaleBelly);
            hide.Spot(1.25f, -1.3f, 0.11f, Pal.ScaleBelly).Spot(2.25f, 1.6f, 0.12f, Pal.ScaleBelly).Spot(3.05f, -1.7f, 0.13f, Pal.ScaleBelly).Spot(4.1f, 1.9f, 0.1f, Pal.ScaleBelly);
            hide.Spot(1.7f, 0.4f, 0.07f, Pal.ScaleBelly).Spot(2.75f, -0.3f, 0.08f, Pal.ScaleBelly).Spot(3.65f, 0.1f, 0.07f, Pal.ScaleBelly).Spot(4.65f, -0.8f, 0.08f, Pal.ScaleBelly).Spot(5.2f, -0.2f, 0.06f, Pal.ScaleBelly);
            foreach (int side in Sides) hide.Spot(2.9f + side * 0.2f, side * 2.8f, 0.14f, Pal.GlowFlame);
        }

        /// <summary>Голова; which (-1, 0, 1) розводить плями трьох голів, щоб вони не були однакові.</summary>
        void SharkanHead(MeshKit k, Hide hide, int which, float s)
        {
            k.At(Vector3.zero, default, s);
            hide.Shape(k, 8, 0.75f, (0f, -0.04f, -0.45f, 0.34f, 0.26f), (0f, 0f, 0.02f, 0.42f, 0.35f), (0f, 0.14f, 0.36f, 0.4f, 0.31f), (0f, 0.21f, 0.62f, 0.48f, 0.3f),
                (0f, 0.19f, 0.88f, 0.52f, 0.32f), (0f, 0.24f, 1.14f, 0.48f, 0.23f), (0f, 0.21f, 1.38f, 0.36f, 0.16f), (0f, 0.16f, 1.56f, 0.2f, 0.12f));
            // Піднебіння темне, жар — лише в глибині горлянки.
            hide.Cover((ring, side) => side == 3 || side == 4 ? ring > 4 ? Pal.DarkRed : ring == 4 ? Pal.GlowLava : Pal.ScaleDark : side == 0 || side == 7 ? Pal.ScaleDark : Pal.Scale).Close(Pal.Scale);
            foreach (int side in Sides)
            {
                hide.Eye(5f, side * 1.12f, Pal.ScaleBelly, Pal.GlowYellow).Spot(6.7f, side * 0.7f, 0.028f, Pal.Black).Spot(1.9f, side * 2.7f, 0.13f, Pal.GlowFlame);
                for (int i = 0; i < 5; i++) hide.Tooth(4.75f + i * 0.48f, side * 2.6f, i % 2 == 0 ? -0.12f : -0.08f);
                hide.Tooth(7f, side * 3.3f, -0.1f);
            }
            hide.Spot(2.8f, 1.1f, 0.16f + 0.05f * which, Pal.ScaleBelly).Spot(2.7f, -1.1f, 0.15f - 0.05f * which, Pal.ScaleBelly).Spot(1.3f, which == 0 ? -0.6f : which * 0.7f, 0.13f, Pal.ScaleBelly).Spot(3.4f, which == 0 ? 0.2f : which * -0.2f, 0.075f, Pal.ScaleBelly);
            // Нижня щелепа вужча за верхню й майже стулена: згори її не видно, а кутики рота опущені.
            hide.Shape(k, 8, 1.35f, (0f, -0.06f, 0.64f, 0.4f, 0.13f), (0f, -0.08f, 0.88f, 0.45f, 0.11f), (0f, -0.03f, 1.14f, 0.41f, 0.09f), (0f, -0.025f, 1.36f, 0.32f, 0.075f), (0f, -0.03f, 1.49f, 0.17f, 0.06f));
            hide.Cover((ring, side) => side == 0 || side == 7 ? ring == 0 ? Pal.GlowFlame : ring == 1 ? Pal.GlowLava : Pal.DarkRed : Pal.Scale).Close(Pal.Scale);
            foreach (int side in Sides) hide.Tooth(2.1f, side * 1.25f, 0.1f).Tooth(3f, side * 1.25f, 0.11f).Tooth(3.8f, side * 1.1f, 0.09f);
            k.Reset();
        }

        void SharkanTail(MeshKit k, Hide hide)
        {
            hide.Shape(k, 8, 0.8f, (0f, 0f, 0.35f, 0.44f, 0.33f), (0f, -0.02f, -0.1f, 0.42f, 0.34f), (-0.05f, -0.1f, -0.5f, 0.37f, 0.32f), (-0.14f, -0.2f, -0.92f, 0.3f, 0.28f),
                (-0.14f, -0.28f, -1.32f, 0.23f, 0.22f), (0f, -0.35f, -1.68f, 0.16f, 0.16f), (0.2f, -0.42f, -1.94f, 0.06f, 0.07f));
            hide.Cover((ring, side) => side == 0 || side == 3 || side == 4 || side == 7 ? Pal.ScaleDark : Pal.Scale).Close(Pal.Scale);
            hide.Spot(1.25f, 0.9f, 0.19f, Pal.ScaleBelly).Spot(1.8f, -1.2f, 0.12f, Pal.ScaleBelly).Spot(2.6f, 1.2f, 0.08f, Pal.ScaleBelly).Spot(2.9f, -0.9f, 0.15f, Pal.ScaleBelly).Spot(3.8f, 1f, 0.12f, Pal.ScaleBelly).Spot(4.3f, -1.1f, 0.07f, Pal.ScaleBelly);
            hide.Fin(k, Pal.ScaleBelly, 0f, 0.05f, 0.11f, 0.15f, 0.16f, 0.13f, 0f);
        }

        /// <summary>Розчепірена лапа: лікоть вище плеча, пальці віялом.</summary>
        void SharkanLeg(MeshKit k, Hide hide, int side, float ground, Vector3 elbow, Vector3 wrist, float turn)
        {
            var shin = Vector3.Lerp(elbow, wrist, 0.45f);
            hide.Shape(k, 6, 1f, (0f, -0.02f, 0f, 0.31f, 0.27f), (elbow.x * 0.55f, elbow.y * 0.7f, elbow.z * 0.55f, 0.27f, 0.24f), (elbow.x, elbow.y, elbow.z, 0.22f, 0.21f),
                (shin.x + side * 0.05f, shin.y, shin.z, 0.2f, 0.19f), (wrist.x, wrist.y, wrist.z, 0.14f, 0.13f));
            hide.Cover((ring, facet) => Pal.Scale);
            hide.Spot(1.2f, side * 0.4f, 0.09f, Pal.ScaleBelly).Spot(1.7f, side * -0.5f, 0.06f, Pal.ScaleBelly).Spot(2.5f, side * 0.5f, 0.07f, Pal.ScaleBelly).Spot(3.3f, side * 0.1f, 0.05f, Pal.ScaleBelly);
            var foot = V(wrist.x + side * 0.04f, 0.11f - ground, wrist.z + 0.04f);
            k.Ball(foot, V(0.2f, 0.1f, 0.2f), 0, Pal.Scale);
            for (int i = -2; i <= 2; i++)
            {
                var way = Around(side * turn + i * 33f) * Vector3.forward;
                float reach = 0.42f - Mathf.Abs(i) * 0.04f;
                k.Tube(foot + way * 0.08f, foot + way * reach + V(0, -0.02f, 0), 0.085f, 0.055f, 4, Pal.Scale).Tube(foot + way * (reach - 0.03f), foot + way * (reach + 0.17f) + V(0, -0.06f, 0), 0.055f, 0f, 4, Pal.Bone);
            }
        }

        /// <summary>Частина моделі, у якої поверх простих тіл є суцільна шкіра.</summary>
        void Limb(Model m, string name, Vector3 pivot, Action<MeshKit, Hide> build, float yaw = 0f)
        {
            var hide = new Hide();
            hide.Sew(Part(m, name, pivot, k => build(k, hide), true, V(0, yaw, 0)).GetComponent<MeshFilter>().sharedMesh);
        }

        /// <summary>
        /// Суцільна шкіра за перерізами. Труби MeshKit на згинах розходяться, а тут сусідні перерізи мають спільні точки:
        /// кожну луску можна пофарбувати окремо, а плями, очі й зуби лягають просто на поверхню.
        /// </summary>
        sealed class Hide
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            Vector3[,] points;
            Vector3[] centers;
            int sides;

            /// <summary>Перерізи: центр, півширина й піввисота. flat стискає низ, щоб черево було пласке.</summary>
            public Hide Shape(MeshKit k, int sides, float flat, params (float x, float y, float z, float w, float h)[] cuts)
            {
                this.sides = sides;
                points = new Vector3[cuts.Length, sides];
                centers = new Vector3[cuts.Length];
                Vector3 At(int i) => V(cuts[i].x, cuts[i].y, cuts[i].z);
                var axis = (At(1) - At(0)).normalized;
                var up = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                for (int i = 0; i < cuts.Length; i++)
                {
                    var next = (At(Mathf.Min(i + 1, cuts.Length - 1)) - At(Mathf.Max(i - 1, 0))).normalized;
                    up = Quaternion.FromToRotation(axis, next) * up;
                    axis = next;
                    var right = Vector3.Cross(up, axis);
                    centers[i] = k.Space.MultiplyPoint3x4(At(i));
                    for (int j = 0; j < sides; j++)
                    {
                        float angle = j * Mathf.PI * 2f / sides, rise = Mathf.Cos(angle);
                        points[i, j] = k.Space.MultiplyPoint3x4(At(i) + right * (Mathf.Sin(angle) * cuts[i].w) + up * (rise * cuts[i].h * (rise < 0f ? flat : 1f)));
                    }
                }
                return this;
            }

            /// <summary>Обтягує перерізи. Луска 0 — праворуч від хребта, далі за годинниковою стрілкою.</summary>
            public Hide Cover(Func<int, int, Pal> paint, bool closed = false)
            {
                int last = centers.Length - 1;
                for (int i = 0; i < last; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        Vector3 a = points[i, j], b = points[i, (j + 1) % sides], c = points[i + 1, j], d = points[i + 1, (j + 1) % sides], middle = (centers[i] + centers[i + 1]) / 2f;
                        // Діагональ дзеркальна, щоб обидва боки були однакові.
                        if (j < sides / 2) { Tri(a, b, c, middle, paint(i, j)); Tri(b, d, c, middle, paint(i, j)); }
                        else { Tri(a, b, d, middle, paint(i, j)); Tri(a, d, c, middle, paint(i, j)); }
                    }
                return closed ? Close(paint(last - 1, 0)) : this;
            }

            /// <summary>Затуляє останній переріз.</summary>
            public Hide Close(Pal pal)
            {
                int last = centers.Length - 1;
                for (int j = 1; j < sides - 1; j++) Tri(points[last, 0], points[last, j], points[last, j + 1], centers[last - 1], pal);
                return this;
            }

            /// <summary>Точка на шкірі; дробові значення — між перерізами й між ребрами.</summary>
            Vector3 On(float ring, float side)
            {
                side = Mathf.Repeat(side, sides);
                int i = Mathf.Clamp((int)ring, 0, centers.Length - 2), j = (int)side % sides;
                float v = side - (int)side;
                return Vector3.Lerp(Vector3.Lerp(points[i, j], points[i, (j + 1) % sides], v), Vector3.Lerp(points[i + 1, j], points[i + 1, (j + 1) % sides], v), ring - i);
            }

            /// <summary>Те саме, але підняте над шкірою на lift.</summary>
            Vector3 On(float ring, float side, float lift)
            {
                int i = Mathf.Clamp((int)ring, 0, centers.Length - 2);
                var at = On(ring, side);
                var normal = Vector3.Cross(On(ring, side + 0.3f) - On(ring, side - 0.3f), On(ring + 0.15f, side) - On(ring - 0.15f, side)).normalized;
                return at + normal * (Vector3.Dot(normal, at - Vector3.Lerp(centers[i], centers[i + 1], ring - i)) < 0f ? -lift : lift);
            }

            /// <summary>Точка на шкірі за зсувом у метрах уздовж тіла й упоперек.</summary>
            Vector3 Near(float ring, float side, float along, float across, float lift)
            {
                float length = (On(ring + 0.2f, side) - On(ring - 0.2f, side)).magnitude / 0.4f, girth = (On(ring, side + 0.2f) - On(ring, side - 0.2f)).magnitude / 0.4f;
                return On(ring + along / length, side + across / girth, lift);
            }

            /// <summary>Нерівна пляма, що огинає тіло.</summary>
            public Hide Spot(float ring, float side, float radius, Pal pal)
            {
                bool small = radius < 0.1f;
                int corners = small ? 6 : 8;
                Vector3 center = On(ring, side, 0.035f), below = On(ring, side, -0.4f);
                Vector3 Corner(int i, float part, float lift)
                {
                    float angle = i % corners * Mathf.PI * 2f / corners, r = radius * part * (1f + 0.22f * Mathf.Sin(i % corners * 2.4f + ring * 5f));
                    return Near(ring, side, Mathf.Cos(angle) * r * 1.15f, Mathf.Sin(angle) * r * Mathf.Sign(side), lift);
                }
                for (int i = 0; i < corners; i++)
                {
                    Vector3 c = Corner(i, 1f, 0.012f), d = Corner(i + 1, 1f, 0.012f);
                    if (small) { Tri(center, c, d, below, pal); continue; }
                    // У великої два кола точок, щоб вона облягала ребра, а не ховалася під ними.
                    Vector3 a = Corner(i, 0.55f, 0.032f), b = Corner(i + 1, 0.55f, 0.032f);
                    Tri(center, a, b, below, pal);
                    Tri(a, c, d, below, pal);
                    Tri(a, d, b, below, pal);
                }
                return this;
            }

            /// <summary>Вузьке око під навислою бровою. Брови сходяться до перенісся, тож погляд злий і згори.</summary>
            public Hide Eye(float ring, float side, Pal skin, Pal glow)
            {
                const float slant = 0.04f;
                Vector3 At(float along, float across, float lift) => Near(ring, side, along, (across + along * slant) * Mathf.Sign(side), lift);
                var below = On(ring, side, -0.4f);
                Vector3[] socket = { At(0.21f, 0.03f, 0.01f), At(0.08f, 0.13f, 0.01f), At(-0.09f, 0.14f, 0.01f), At(-0.21f, 0.03f, 0.01f) };
                Vector3[] eye = { At(0.16f, 0.015f, 0.04f), At(0.06f, 0.085f, 0.06f), At(-0.07f, 0.09f, 0.06f), At(-0.16f, 0.015f, 0.045f), At(-0.06f, -0.01f, 0.065f), At(0.07f, -0.01f, 0.065f) };
                for (int i = 0; i < 3; i++)
                {
                    Tri(eye[i], socket[i], socket[i + 1], below, Pal.Char);
                    Tri(eye[i], socket[i + 1], eye[i + 1], below, Pal.Char);
                }
                for (int i = 0; i < eye.Length; i++) Tri(At(0f, 0.035f, 0.085f), eye[i], eye[(i + 1) % eye.Length], below, glow);
                Vector3 left = At(-0.018f, 0.04f, 0.096f), right = At(0.018f, 0.04f, 0.096f);
                Tri(At(0f, -0.01f, 0.078f), left, right, below, Pal.Black);
                Tri(At(0f, 0.09f, 0.07f), left, right, below, Pal.Black);

                // Брова: клин, що спереду сходить на перенісся, а край нависає над оком.
                var stations = new[] { (0.42f, 0.25f), (0.14f, 1f), (-0.1f, 1f), (-0.27f, 0.45f) };
                Vector3[] Cut((float along, float size) station) => new[]
                {
                    At(station.along, -0.105f * station.size, -0.01f), At(station.along, -0.05f * station.size, 0.115f * station.size),
                    At(station.along, 0.005f, 0.09f * station.size), At(station.along, 0f, 0f)
                };
                for (int i = 0; i < 3; i++)
                {
                    Vector3[] a = Cut(stations[i]), b = Cut(stations[i + 1]);
                    var middle = (a[0] + a[1] + a[2] + a[3] + b[0] + b[1] + b[2] + b[3]) / 8f;
                    for (int j = 0; j < 3; j++) { Tri(a[j], a[j + 1], b[j], middle, skin); Tri(a[j + 1], b[j + 1], b[j], middle, skin); }
                    if (i == 1) continue;
                    var end = i == 0 ? a : b;
                    Tri(end[0], end[1], end[2], middle, skin);
                    Tri(end[0], end[2], end[3], middle, skin);
                }
                return this;
            }

            /// <summary>Дрібний зуб: height нижче нуля — донизу, вище — догори.</summary>
            public Hide Tooth(float ring, float side, float height)
            {
                Vector3 front = Near(ring, side, 0.042f, 0f, 0f), back = Near(ring, side, -0.042f, 0f, 0f), outer = On(ring, side, 0.04f), tip = On(ring, side, 0.03f) + Vector3.up * height;
                var inside = On(ring, side, -0.1f);
                Tri(front, outer, tip, inside, Pal.Bone);
                Tri(outer, back, tip, inside, Pal.Bone);
                Tri(back, front, tip, outer, Pal.Bone);
                return this;
            }

            /// <summary>Низький плавець уздовж хребта: висота над кожним перерізом.</summary>
            public Hide Fin(MeshKit k, Pal pal, params float[] heights)
            {
                for (int i = 0; i < heights.Length - 1; i++)
                    if (heights[i] + heights[i + 1] > 0f) k.Sheet(pal, On(i, 0f, -0.03f), On(i, 0f, heights[i]), On(i + 1, 0f, heights[i + 1]), On(i + 1, 0f, -0.03f));
                return this;
            }

            /// <summary>Трикутник, повернутий назовні від inside.</summary>
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Pal pal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
                vertices.AddRange(new[] { a, b, c });
                for (int i = 0; i < 3; i++) uvs.Add(Palette.Uv(pal));
            }

            /// <summary>Пришиває шкіру до сітки з простими тілами.</summary>
            public void Sew(Mesh mesh)
            {
                vertices.InsertRange(0, mesh.vertices);
                uvs.InsertRange(0, mesh.uv);
                var triangles = new int[vertices.Count];
                for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.triangles = triangles;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
            }
        }
    }
}
