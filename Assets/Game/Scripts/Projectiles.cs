using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    public enum ProjectileKind { Firefly, Firebird, Axe, GoldenAxe, Spit, Orb, Shard, Fireball }

    public sealed class Projectiles
    {
        sealed class Projectile
        {
            public ProjectileKind kind;
            public Transform transform;
            public Vector3 position, velocity;
            public float damage, radius, life, age, knockback, explosion;
            public int pierce;
            public DebuffId? debuff;
            public bool returning;
            public readonly List<Enemy> hits = new List<Enemy>();
        }

        readonly Run run;
        readonly List<Projectile> active = new List<Projectile>();
        readonly Dictionary<ProjectileKind, Stack<Projectile>> pools = new Dictionary<ProjectileKind, Stack<Projectile>>();

        public Projectiles(Run run) => this.run = run;

        public int Count => active.Count;

        public void Firefly(Vector3 position, Vector3 direction, WeaponLevel level, bool evolved)
        {
            var p = Launch(evolved ? ProjectileKind.Firebird : ProjectileKind.Firefly, position, direction * level.speed, 2.6f, level.damage);
            p.pierce = level.pierce;
            p.radius = evolved ? 0.4f : 0.28f;
            p.explosion = evolved ? level.area * run.Stats.area : 0f;
            p.knockback = level.knockback;
        }

        public void Axe(Vector3 position, Vector3 direction, WeaponLevel level, bool evolved)
        {
            var p = Launch(evolved ? ProjectileKind.GoldenAxe : ProjectileKind.Axe, position, direction * level.speed, 4f, level.damage);
            p.pierce = int.MaxValue;
            p.radius = level.area * run.Stats.area;
            p.knockback = 3f;
            p.transform.localScale = Vector3.one * Mathf.Min(1.9f, p.radius / (evolved ? 0.95f : 0.65f));
        }

        /// <summary>Ворожий снаряд, що накладає чари.</summary>
        public void Hostile(ProjectileKind kind, Vector3 position, Vector3 direction, float speed, float damage, DebuffId? debuff)
        {
            var p = Launch(kind, position, direction * speed, kind == ProjectileKind.Orb ? 4.5f : 3.2f, damage);
            p.radius = kind == ProjectileKind.Orb ? 0.3f : 0.26f;
            p.debuff = debuff;
        }

        /// <summary>Чи пролетить ворожий снаряд поблизу точки за вказаний час (для бота).</summary>
        internal bool WillHit(Vector3 point, float seconds)
        {
            foreach (var p in active)
            {
                if (!IsHostile(p.kind)) continue;
                var from = new Vector3(p.position.x, 0f, p.position.z);
                var step = p.velocity * seconds;
                float t = Mathf.Clamp01(Vector3.Dot(point - from, step) / step.sqrMagnitude);
                if ((from + step * t - point).sqrMagnitude < 0.95f * 0.95f) return true;
            }
            return false;
        }

        public void ClearHostile()
        {
            for (int i = active.Count - 1; i >= 0; i--)
                if (IsHostile(active[i].kind)) Release(i);
        }

        public void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(i);
        }

        Projectile Launch(ProjectileKind kind, Vector3 position, Vector3 velocity, float life, float damage)
        {
            if (!pools.TryGetValue(kind, out var pool)) pools[kind] = pool = new Stack<Projectile>();
            var p = pool.Count > 0 ? pool.Pop() : new Projectile { kind = kind, transform = Object.Instantiate(Prefab(kind), run.root).transform };
            p.position = position;
            p.velocity = velocity;
            p.life = life;
            p.damage = damage;
            p.age = 0f;
            p.pierce = 1;
            p.debuff = null;
            p.explosion = 0f;
            p.returning = false;
            p.hits.Clear();
            p.transform.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));
            p.transform.gameObject.SetActive(true);
            foreach (var trail in p.transform.GetComponentsInChildren<TrailRenderer>()) trail.Clear();
            active.Add(p);
            return p;
        }

        public void Tick(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                // Вибух боса може очистити список просто посеред кроку.
                if (i >= active.Count) continue;
                var p = active[i];
                p.age += dt;
                bool alive = p.age < p.life;
                if (alive)
                {
                    if (IsHostile(p.kind)) alive = TickHostile(p, dt);
                    else if (p.kind == ProjectileKind.Axe || p.kind == ProjectileKind.GoldenAxe) alive = TickAxe(p, dt);
                    else alive = TickFirefly(p, dt);
                }
                if (alive) p.transform.position = p.position;
                else if (i < active.Count && active[i] == p) Release(i);
            }
        }

        bool TickHostile(Projectile p, float dt)
        {
            p.position += p.velocity * dt;
            var flat = new Vector3(p.position.x, 0f, p.position.z);
            if (Vector3.Distance(flat, run.hero.Position) < p.radius + Hero.Radius)
            {
                if (run.hero.Hurt(p.damage) && p.debuff.HasValue) run.hero.debuffs.Apply(p.debuff.Value);
                run.fx.Burst(p.position, p.debuff.HasValue ? Debuffs.Of(p.debuff.Value).color : new Color(0.6f, 1.2f, 2f), 8);
                return false;
            }
            return p.kind == ProjectileKind.Orb || run.world.IsFree(flat, 0.1f);
        }

        bool TickFirefly(Projectile p, float dt)
        {
            var flat = new Vector3(p.position.x, 0f, p.position.z);
            var target = run.enemies.Nearest(flat, 11f, p.hits);
            if (target != null)
            {
                var wanted = (target.position - flat).normalized * p.velocity.magnitude;
                // Що довше летить, то крутіше повертає — не кружлятиме довкола цілі.
                p.velocity = Vector3.RotateTowards(p.velocity, wanted, (5f + p.age * 9f) * dt, 0f);
                p.transform.rotation = Quaternion.LookRotation(p.velocity);
            }
            p.position += p.velocity * dt;
            flat = new Vector3(p.position.x, 0f, p.position.z);

            foreach (var enemy in run.enemies.Query(flat, p.radius))
            {
                if (p.hits.Contains(enemy)) continue;
                p.hits.Add(enemy);
                p.pierce--;
                if (p.explosion > 0f)
                {
                    Explode(p, flat);
                    return p.pierce > 0;
                }
                run.enemies.Hurt(enemy, p.damage, WeaponId.Fireflies, p.velocity, p.knockback);
                run.fx.Burst(p.position, new Color(2f, 1.6f, 0.5f), 4, 0.8f);
                return p.pierce > 0;
            }
            return true;
        }

        void Explode(Projectile p, Vector3 center)
        {
            run.fx.Ring(center, 0.2f, p.explosion, 0.3f, new Color(2.6f, 1.2f, 0.3f, 1f));
            run.fx.Burst(p.position, new Color(2.4f, 1.1f, 0.3f), 12);
            run.audio.Play(Sound.Boom, 0.35f, 1.6f, 0.09f);
            foreach (var enemy in new List<Enemy>(run.enemies.Query(center, p.explosion)))
                run.enemies.Hurt(enemy, p.damage, WeaponId.Fireflies, enemy.position - center, 3f);
        }

        bool TickAxe(Projectile p, float dt)
        {
            const float outward = 0.6f;
            if (!p.returning && p.age > outward)
            {
                p.returning = true;
                p.hits.Clear();
            }
            var hero = run.hero.Position + Vector3.up * 0.7f;
            if (p.returning)
            {
                float speed = Mathf.Min(26f, p.velocity.magnitude + 34f * dt);
                p.velocity = (hero - p.position).normalized * Mathf.Max(6f, speed);
                if (Vector3.Distance(p.position, hero) < 0.8f) return false;
            }
            else p.velocity *= Mathf.Exp(-1.6f * dt);

            p.position += p.velocity * dt;
            p.transform.rotation = Quaternion.Euler(0f, p.age * 1100f, 0f);
            var flat = new Vector3(p.position.x, 0f, p.position.z);
            foreach (var enemy in run.enemies.Query(flat, p.radius))
            {
                if (p.hits.Contains(enemy)) continue;
                p.hits.Add(enemy);
                run.enemies.Hurt(enemy, p.damage, WeaponId.Axe, p.velocity, p.knockback);
            }
            return true;
        }

        void Release(int index)
        {
            var p = active[index];
            p.transform.gameObject.SetActive(false);
            pools[p.kind].Push(p);
            active.RemoveAt(index);
        }

        static bool IsHostile(ProjectileKind kind) => kind >= ProjectileKind.Spit;

        GameObject Prefab(ProjectileKind kind)
        {
            switch (kind)
            {
                case ProjectileKind.Firefly: return run.art.firefly;
                case ProjectileKind.Firebird: return run.art.firebird;
                case ProjectileKind.Axe: return run.art.axe;
                case ProjectileKind.GoldenAxe: return run.art.goldenAxe;
                case ProjectileKind.Spit: return run.art.spit;
                case ProjectileKind.Shard: return run.art.shard;
                case ProjectileKind.Fireball: return run.art.fireball;
                default: return run.art.orb;
            }
        }
    }
}
