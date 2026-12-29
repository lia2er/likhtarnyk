using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    public enum StationId { Door, Barkeep, Stove, Board, Book, Heroes, Kobzar }

    /// <summary>Місце в шинку, з яким можна щось робити.</summary>
    public sealed class Station
    {
        public StationId id;
        string nameKey, actionKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        public string action { get => L.T(actionKey); set => actionKey = value; }
        /// <summary>Де стати герою.</summary>
        public Vector2 spot;
        /// <summary>Над чим висить підпис.</summary>
        public Vector3 label;
    }

    /// <summary>Шинок «Під ліхтарем»: перепочинок між ночами. Герой ходить і підходить до столів та людей.</summary>
    public sealed class Tavern
    {
        const float Reach = 1.45f;
        /// <summary>Звідки чути врятованого.</summary>
        const float Earshot = 1.1f;
        const float Speed = 4.6f;
        const float HalfWidth = 7.1f, Front = -4.1f, Back = 4.1f;

        public static readonly Station[] Stations =
        {
            new Station { id = StationId.Door, name = "Двері в ніч", action = "Вийти в ніч", spot = new Vector2(5.5f, 3.3f), label = new Vector3(5.5f, 3f, 4.4f) },
            new Station { id = StationId.Barkeep, name = "Шинкар", action = "Поторгуватися", spot = new Vector2(-0.6f, 1.5f), label = new Vector3(-0.6f, 2.5f, 3.3f) },
            new Station { id = StationId.Stove, name = "Піч", action = "Замовити страву", spot = new Vector2(-4.6f, 1.2f), label = new Vector3(-5.4f, 2.6f, 2.9f) },
            new Station { id = StationId.Board, name = "Дошка викликів", action = "Почитати", spot = new Vector2(2.9f, 3.3f), label = new Vector3(2.9f, 2.9f, 4.4f) },
            new Station { id = StationId.Book, name = "Книга нечисті", action = "Погортати", spot = new Vector2(5.4f, 0.4f), label = new Vector3(6.4f, 1.9f, 0.4f) },
            new Station { id = StationId.Heroes, name = "Товариство", action = "Підсісти", spot = new Vector2(-3.9f, -0.75f), label = new Vector3(-3.9f, 2.2f, -2f) },
            new Station { id = StationId.Kobzar, name = "Кобзар", action = "Послухати", spot = new Vector2(3.3f, -2f), label = new Vector3(4.6f, 2.1f, -2f) }
        };

        // Меблі: центр x, z і половини розмірів. Нульова друга половина — коло.
        static readonly Vector4[] Furniture =
        {
            new Vector4(-0.6f, 2.55f, 2.15f, 0.42f), // шинквас
            new Vector4(-0.6f, 3.7f, 2.1f, 0.9f),    // за шинквасом
            new Vector4(-5.9f, 3f, 1.45f, 1.35f),    // піч
            new Vector4(-3.9f, -2.1f, 0.95f, 0f),    // стіл
            new Vector4(-5.35f, -2.1f, 0.5f, 0f), new Vector4(-2.45f, -2.1f, 0.5f, 0f),
            new Vector4(4.7f, -2f, 0.6f, 0f),        // кобзар
            new Vector4(6.4f, 0.4f, 0.45f, 0f),      // книга
            new Vector4(6.6f, -3.6f, 0.7f, 0f), new Vector4(-6.6f, -3.8f, 0.6f, 0f) // діжки
        };

        readonly GameObject go;
        readonly Rig hero, barkeep, kobzar;
        readonly List<Rig> guests = new List<Rig>();
        readonly List<Rig> villagers = new List<Rig>();
        /// <summary>Де стають урятовані: x, z, поворот.</summary>
        static readonly Vector3[] Places =
        {
            new Vector3(5.7f, -3.1f, 320f), new Vector3(3.9f, -3.5f, 20f), new Vector3(6.4f, -1.1f, 240f),
            new Vector3(-6.4f, 0.4f, 60f), new Vector3(-5f, -3.7f, 25f), new Vector3(1.2f, -3.6f, 335f), new Vector3(-1.9f, -3.5f, 300f)
        };
        readonly Transform marker;
        readonly Light fire;
        readonly float firePower;
        readonly AudioHub audio;
        Vector3 velocity;
        float walk, idle, step;

        public Vector3 Position { get; private set; } = new Vector3(0.9f, 0f, -0.6f);
        public Vector3 Facing { get; private set; } = Vector3.back;
        public Station Near { get; private set; }
        /// <summary>Місце врятованого, що стоїть поруч, або –1.</summary>
        public int NearVillager { get; private set; }
        /// <summary>На широкому екрані видно всю кімнату, тож камера лише трохи хилиться за героєм; на вузькому йде за ним.</summary>
        public Vector3 CameraFocus(float aspect) => new Vector3(Position.x * Mathf.Lerp(0.8f, 0.35f, Mathf.InverseLerp(1.1f, 1.75f, aspect)), 0f, Position.z * 0.3f);

        /// <param name="sun">Сонце повернулося: у вікнах день.</param>
        public Tavern(Art art, AudioHub audio, HeroId selected, int rescued, bool sun, Transform parent)
        {
            this.audio = audio;
            go = Object.Instantiate(art.tavern, parent);
            go.transform.Find("Day").gameObject.SetActive(sun);
            fire = go.transform.Find("Fire").GetComponentInChildren<Light>();
            firePower = fire.intensity;
            hero = Person(art.heroes[(int)selected]);
            barkeep = Person(art.barkeep);
            Put(barkeep, new Vector3(-0.6f, 0f, 3.35f), 180f);
            kobzar = Person(art.kobzar);
            Put(kobzar, new Vector3(4.7f, 0f, -2f), 235f);
            for (int i = 0, seat = 0; i < art.heroes.Length; i++)
            {
                if (i == (int)selected) continue;
                var guest = Person(art.heroes[i]);
                Put(guest, new Vector3(seat == 0 ? -5.35f : -2.45f, 0.08f, -2.1f), seat == 0 ? 90f : 270f);
                guest.Turn("LegL", -78f);
                guest.Turn("LegR", -78f);
                guests.Add(guest);
                seat++;
            }
            for (int i = 0; i < Mathf.Min(rescued, Places.Length); i++)
            {
                var person = Person(art.villagers[i % art.villagers.Length]);
                Put(person, new Vector3(Places[i].x, 0f, Places[i].y), Places[i].z);
                villagers.Add(person);
            }
            marker = Object.Instantiate(art.marker, go.transform).transform;
            Tick(Vector2.zero, 0f);
        }

        public void Destroy() => Object.Destroy(go);

        Rig Person(GameObject prefab)
        {
            var rig = new Rig(prefab, go.transform);
            // Ліхтарі героїв розраховані на темний ліс, у кімнаті вони засліплюють.
            foreach (var light in rig.go.GetComponentsInChildren<Light>()) light.enabled = false;
            return rig;
        }

        static void Put(Rig rig, Vector3 position, float yaw) => rig.root.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        /// <summary>Переносить героя до потрібного місця: бічні кнопки або натискання на підпис.</summary>
        public void GoTo(Station station)
        {
            Position = new Vector3(station.spot.x, 0f, station.spot.y);
            Face(station);
            velocity = Vector3.zero;
            Tick(Vector2.zero, 0f);
        }

        public void Step(int direction)
        {
            int index = Near == null ? (direction > 0 ? -1 : 0) : System.Array.IndexOf(Stations, Near);
            GoTo(Stations[(index + direction + Stations.Length) % Stations.Length]);
        }

        public void Face(Station station)
        {
            var to = new Vector3(station.label.x, 0f, station.label.z) - Position;
            if (to.sqrMagnitude > 0.01f) Facing = to.normalized;
        }

        public void Tick(Vector2 move, float dt)
        {
            var wanted = Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.y), 1f);
            if (wanted.sqrMagnitude > 0.02f) Facing = wanted.normalized;
            velocity = Vector3.MoveTowards(velocity, wanted * Speed, 45f * dt);
            var next = Position + velocity * dt;
            foreach (var person in villagers)
            {
                var away = next - person.root.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.36f && away.sqrMagnitude > 0.0001f) next = person.root.position + away.normalized * 0.6f;
            }
            Position = Resolve(next);

            float pace = Mathf.Clamp01(velocity.magnitude / Speed);
            walk += dt * (2.5f + 9f * pace);
            hero.Walk(walk, pace);
            hero.root.SetPositionAndRotation(Position, Quaternion.Slerp(hero.root.rotation, Quaternion.LookRotation(Facing), dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f));
            step -= dt * pace;
            if (step < 0f)
            {
                step = 0.36f;
                audio.Play(Sound.Hit, 0.07f, 0.55f);
            }

            FindNearest();
            Animate(dt);
        }

        void FindNearest()
        {
            Near = null;
            float best = Reach;
            foreach (var station in Stations)
            {
                float distance = Vector2.Distance(station.spot, new Vector2(Position.x, Position.z));
                if (distance >= best) continue;
                best = distance;
                Near = station;
            }
            NearVillager = -1;
            best = Earshot;
            for (int i = 0; i < villagers.Count; i++)
            {
                float distance = Vector3.Distance(villagers[i].root.position, Position);
                if (distance >= best) continue;
                best = distance;
                NearVillager = i;
            }
        }

        void Animate(float dt)
        {
            idle += dt;
            float time = idle;
            fire.intensity = firePower * (1f + 0.1f * Mathf.Sin(time * 9f) + 0.07f * Mathf.Sin(time * 21f));
            barkeep.Hover(time * 1.7f, 0.015f, 0f);
            barkeep.Turn("ArmR", Mathf.Sin(time * 2.6f) * 14f, Mathf.Cos(time * 2.6f) * 12f);
            barkeep.Turn("Head", 0f, Mathf.Clamp(Mathf.DeltaAngle(180f, Yaw(barkeep.root.position)), -55f, 55f));
            kobzar.Hover(time * 1.3f, 0.01f, 0f);
            kobzar.Turn("ArmR", Mathf.Sin(time * 7.4f) * 13f);
            kobzar.Turn("Head", 7f + 5f * Mathf.Sin(time * 1.85f), Mathf.Sin(time * 0.9f) * 10f);
            for (int i = 0; i < guests.Count; i++)
            {
                guests[i].Hover(time * 1.4f + i * 2f, 0.018f, 0f);
                guests[i].Turn("ArmL", -26f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 0.7f + i * 3f)), 6f));
            }
            for (int i = 0; i < villagers.Count; i++)
            {
                villagers[i].Hover(time * 1.5f + i * 1.3f, 0.015f, 0f);
                villagers[i].Turn("ArmL", -10f + 10f * Mathf.Sin(time * 1.1f + i * 2f));
            }
            marker.gameObject.SetActive(Near != null);
            if (Near == null) return;
            marker.position = new Vector3(Near.label.x, Near.label.y - 0.35f + 0.08f * Mathf.Sin(time * 4f), Near.label.z);
            marker.rotation = Quaternion.Euler(0f, time * 110f, 0f);
        }

        /// <summary>У який бік дивитися, щоб бачити героя.</summary>
        float Yaw(Vector3 from) => Quaternion.LookRotation(new Vector3(Position.x - from.x, 0f, Position.z - from.z)).eulerAngles.y;

        /// <summary>Не пускає крізь стіни й меблі.</summary>
        public static Vector3 Resolve(Vector3 position)
        {
            const float radius = 0.36f;
            var p = new Vector2(position.x, position.z);
            foreach (var f in Furniture)
            {
                var from = p - new Vector2(f.x, f.y);
                if (f.w <= 0f)
                {
                    float min = f.z + radius;
                    if (from.magnitude < min) p = new Vector2(f.x, f.y) + (from.sqrMagnitude > 0.0001f ? from.normalized : Vector2.down) * min;
                    continue;
                }
                float dx = f.z + radius - Mathf.Abs(from.x), dy = f.w + radius - Mathf.Abs(from.y);
                if (dx <= 0f || dy <= 0f) continue;
                if (dx < dy) p.x += from.x < 0f ? -dx : dx;
                else p.y += from.y < 0f ? -dy : dy;
            }
            return new Vector3(Mathf.Clamp(p.x, -HalfWidth + radius, HalfWidth - radius), 0f, Mathf.Clamp(p.y, Front + radius, Back - radius));
        }
    }
}
