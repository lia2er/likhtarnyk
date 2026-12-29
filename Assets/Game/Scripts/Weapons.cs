using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>Автоматична зброя героя.</summary>
    public sealed class Weapons
    {
        sealed class Puddle
        {
            public GameObject go;
            public MeshRenderer renderer;
            public Vector3 center;
            public float radius, life, age, tick, damage;
            public bool slows;
        }

        const float PuddleTick = 0.4f;
        const float MinCooldown = 0.14f;

        readonly Run run;
        readonly float[] timers = new float[Defs.Weapons.Length];
        readonly List<Transform> horseshoes = new List<Transform>();
        readonly List<Puddle> puddles = new List<Puddle>();
        readonly Stack<Puddle> freePuddles = new Stack<Puddle>();
        readonly GameObject aura;
        float orbit;

        public Weapons(Run run)
        {
            this.run = run;
            aura = FlatShape("Aura", run.art.disc, new Color(1f, 0.38f, 0.08f, 0.075f));
            var edge = FlatShape("Edge", run.art.ring, new Color(1.6f, 0.6f, 0.14f, 0.3f));
            edge.transform.SetParent(aura.transform, false);
            aura.SetActive(false);
            OnLoadoutChanged();
        }

        public void OnLoadoutChanged()
        {
            if (run.Outcome != Outcome.None) return;
            aura.SetActive(run.loadout.Weapon(WeaponId.Bonfire) > 0);
            int wanted = run.loadout.Weapon(WeaponId.Horseshoes) > 0 ? run.loadout.Level(WeaponId.Horseshoes).count : 0;
            while (horseshoes.Count < wanted) horseshoes.Add(Object.Instantiate(run.art.horseshoe, run.root).transform);
        }

        /// <summary>Ніч скінчилася: прибирає все, що видно довкола героя.</summary>
        public void Stop()
        {
            aura.SetActive(false);
            foreach (var horseshoe in horseshoes) horseshoe.gameObject.SetActive(false);
            foreach (var puddle in puddles) puddle.go.SetActive(false);
        }

        /// <summary>Інший світ: калюжі лишаються позаду.</summary>
        public void ClearGround()
        {
            foreach (var puddle in puddles)
            {
                puddle.go.SetActive(false);
                freePuddles.Push(puddle);
            }
            puddles.Clear();
        }

        public void Tick(float dt)
        {
            foreach (var id in run.loadout.WeaponOrder)
            {
                var level = run.loadout.Level(id);
                if (id == WeaponId.Horseshoes) { TickHorseshoes(level, dt); continue; }
                if (id == WeaponId.Bonfire) aura.transform.position = run.hero.Position + Vector3.up * 0.05f;

                timers[(int)id] -= dt;
                if (timers[(int)id] > 0f) continue;
                bool fired = Fire(id, level, run.loadout.IsEvolved(id));
                // Немає цілі — перевіряємо знову за мить, а не чекаємо повного перезаряджання.
                timers[(int)id] = fired ? Mathf.Max(MinCooldown, level.cooldown * run.Stats.cooldown / run.hero.debuffs.AttackRate) : 0.12f;
            }
            TickPuddles(dt);
        }

        bool Fire(WeaponId id, WeaponLevel level, bool evolved)
        {
            switch (id)
            {
                case WeaponId.Fireflies: return FireFireflies(level, evolved);
                case WeaponId.Saber: return FireSaber(level, evolved);
                case WeaponId.Lightning: return FireLightning(level, evolved);
                case WeaponId.Bonfire: return FireBonfire(level);
                case WeaponId.Water: return FireWater(level, evolved);
                case WeaponId.Bell: return FireBell(level, evolved);
                default: return FireAxe(level, evolved);
            }
        }

        bool FireFireflies(WeaponLevel level, bool evolved)
        {
            var hero = run.hero.Position;
            var target = run.enemies.Nearest(hero, 13f);
            if (target == null) return false;
            var direction = (target.position - hero).normalized;
            for (int i = 0; i < level.count; i++)
            {
                float angle = (i - (level.count - 1) / 2f) * 26f;
                run.projectiles.Firefly(hero + Vector3.up * 0.9f, Quaternion.Euler(0f, angle, 0f) * direction, level, evolved);
            }
            run.audio.Play(Sound.Bolt, 0.4f, evolved ? 0.75f : 1f);
            return true;
        }

        bool FireSaber(WeaponLevel level, bool evolved)
        {
            const float halfAngle = 72f;
            var hero = run.hero.Position;
            float radius = level.area * run.Stats.area;
            var target = run.enemies.Nearest(hero, radius + 1.2f);
            if (target == null) return false;
            var forward = (target.position - hero).normalized;
            for (int i = 0; i < (evolved ? 3 : level.count); i++)
            {
                float yaw = Quaternion.LookRotation(forward).eulerAngles.y + i * (evolved ? 120f : 180f);
                run.fx.Slash(hero, yaw, radius, 0.22f, evolved ? new Color(1.6f, 1.2f, 2.4f, 0.9f) : new Color(1.3f, 1.6f, 2f, 0.85f));
            }
            foreach (var enemy in new List<Enemy>(run.enemies.Query(hero, radius)))
            {
                var to = enemy.position - hero;
                float angle = Vector3.Angle(forward, to);
                bool hit = evolved || angle < halfAngle || (level.count > 1 && angle > 180f - halfAngle);
                if (hit) run.enemies.Hurt(enemy, level.damage, WeaponId.Saber, to, level.knockback);
            }
            run.audio.Play(Sound.Slash, 0.6f, evolved ? 0.85f : 1f);
            return true;
        }

        bool FireLightning(WeaponLevel level, bool evolved)
        {
            var candidates = new List<Enemy>(run.enemies.Query(run.hero.Position, 11f));
            if (candidates.Count == 0) return false;
            float radius = level.area * run.Stats.area;
            for (int i = 0; i < level.count && candidates.Count > 0; i++)
            {
                int index = run.random.Next(candidates.Count);
                var center = candidates[index].position;
                candidates.RemoveAt(index);
                var sky = center + new Vector3(run.Range(-2f, 2f), 11f, run.Range(0f, 3f));
                run.fx.Lightning(sky, center, evolved ? new Color(2.6f, 2.1f, 0.9f, 1f) : new Color(1.1f, 1.7f, 3f, 1f), evolved ? 0.42f : 0.3f);
                run.fx.Ring(center, 0.2f, radius, 0.28f, new Color(0.9f, 1.4f, 2.4f, 0.9f));
                run.fx.Burst(center + Vector3.up * 0.3f, new Color(1f, 1.5f, 2.6f), 8);
                foreach (var enemy in new List<Enemy>(run.enemies.Query(center, radius)))
                    run.enemies.Hurt(enemy, level.damage, WeaponId.Lightning, enemy.position - center, level.knockback);
            }
            run.audio.Play(Sound.Thunder, 0.5f);
            return true;
        }

        bool FireBonfire(WeaponLevel level)
        {
            var hero = run.hero.Position;
            float radius = level.area * run.Stats.area;
            aura.transform.localScale = Vector3.one * radius;
            for (int i = 0; i < 3; i++) run.fx.Embers(run.OnCircle(hero, radius * run.Range(0.4f, 1f)), new Color(2.2f, 1f, 0.3f), 1, 0.1f);
            foreach (var enemy in new List<Enemy>(run.enemies.Query(hero, radius)))
                run.enemies.Hurt(enemy, level.damage, WeaponId.Bonfire, enemy.position - hero, 0.6f);
            return true;
        }

        void TickHorseshoes(WeaponLevel level, float dt)
        {
            orbit += level.speed * dt / Mathf.Max(0.4f, run.Stats.cooldown);
            float radius = level.area * run.Stats.area;
            for (int i = 0; i < horseshoes.Count; i++)
            {
                float angle = orbit + i * Mathf.PI * 2f / horseshoes.Count;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                var position = run.hero.Position + offset;
                horseshoes[i].SetPositionAndRotation(position + Vector3.up * 0.7f, Quaternion.Euler(0f, -angle * Mathf.Rad2Deg * 3f, 0f));
                foreach (var enemy in run.enemies.Query(position, 0.45f * run.Stats.area))
                {
                    if (enemy.shoeReadyAt > enemy.age) continue;
                    enemy.shoeReadyAt = enemy.age + level.cooldown;
                    run.enemies.Hurt(enemy, level.damage, WeaponId.Horseshoes, enemy.position - run.hero.Position, level.knockback);
                }
            }
        }

        bool FireWater(WeaponLevel level, bool evolved)
        {
            var candidates = run.enemies.Query(run.hero.Position, 8.5f);
            if (candidates.Count == 0) return false;
            var centers = new List<Vector3>();
            for (int i = 0; i < level.count; i++) centers.Add(candidates[run.random.Next(candidates.Count)].position + run.OnCircle(Vector3.zero, i == 0 ? 0f : 1.6f));
            foreach (var center in centers)
            {
                var puddle = freePuddles.Count > 0 ? freePuddles.Pop() : NewPuddle();
                // Що більше калюж, то прозоріша кожна: під ними має бути видно ворогів.
                Paint(puddle.renderer, new Color(0.2f, 0.65f, 1.5f, 0.17f / Mathf.Sqrt(1f + puddles.Count * 0.7f)));
                puddle.center = center;
                puddle.radius = level.area * run.Stats.area;
                puddle.life = level.duration;
                puddle.age = 0f;
                puddle.tick = 0f;
                puddle.damage = level.damage;
                puddle.slows = evolved;
                puddle.go.transform.position = center + Vector3.up * 0.04f;
                puddle.go.SetActive(true);
                puddles.Add(puddle);
                run.fx.Ring(center, 0.3f, puddle.radius, 0.35f, new Color(0.7f, 1.6f, 2.4f, 0.9f));
                run.fx.Burst(center, new Color(0.6f, 1.4f, 2.2f), 10);
            }
            run.audio.Play(Sound.Splash, 0.6f);
            return true;
        }

        void TickPuddles(float dt)
        {
            for (int i = puddles.Count - 1; i >= 0; i--)
            {
                var puddle = puddles[i];
                puddle.age += dt;
                if (puddle.age >= puddle.life)
                {
                    puddle.go.SetActive(false);
                    freePuddles.Push(puddle);
                    puddles.RemoveAt(i);
                    continue;
                }
                float edge = Mathf.Min(1f, puddle.age * 6f) * Mathf.Min(1f, (puddle.life - puddle.age) * 3f);
                puddle.go.transform.localScale = Vector3.one * (puddle.radius * edge);
                puddle.tick -= dt;
                if (puddle.tick > 0f) continue;
                puddle.tick = PuddleTick;
                foreach (var enemy in new List<Enemy>(run.enemies.Query(puddle.center, puddle.radius)))
                {
                    if (puddle.slows) enemy.slowTime = 0.6f;
                    run.enemies.Hurt(enemy, puddle.damage, WeaponId.Water, Vector3.zero, 0f);
                }
            }
        }

        bool FireBell(WeaponLevel level, bool evolved)
        {
            var hero = run.hero.Position;
            float radius = level.area * run.Stats.area;
            var hits = new List<Enemy>(run.enemies.Query(hero, radius));
            if (hits.Count == 0) return false;
            run.fx.Ring(hero, 0.5f, radius, 0.45f, new Color(2f, 1.5f, 0.6f, 1f));
            run.fx.Ring(hero, 0.2f, radius * 0.7f, 0.45f, new Color(2f, 1.5f, 0.6f, 0.6f));
            foreach (var enemy in hits)
            {
                if (evolved && !enemy.IsBoss) enemy.stunTime = level.duration;
                run.enemies.Hurt(enemy, level.damage, WeaponId.Bell, enemy.position - hero, level.knockback);
            }
            run.audio.Play(Sound.Bell, 0.7f, evolved ? 0.8f : 1f);
            return true;
        }

        bool FireAxe(WeaponLevel level, bool evolved)
        {
            var hero = run.hero.Position;
            var target = run.enemies.Nearest(hero, 10f);
            if (target == null) return false;
            var forward = (target.position - hero).normalized;
            float step = evolved ? 360f / level.count : 28f;
            for (int i = 0; i < level.count; i++)
            {
                float angle = evolved ? i * step : (i - (level.count - 1) / 2f) * step;
                run.projectiles.Axe(hero + Vector3.up * 0.7f, Quaternion.Euler(0f, angle, 0f) * forward, level, evolved);
            }
            run.audio.Play(Sound.Axe, 0.5f);
            return true;
        }

        Puddle NewPuddle()
        {
            var go = FlatShape("Puddle", run.art.disc, Color.clear);
            return new Puddle { go = go, renderer = go.GetComponent<MeshRenderer>() };
        }

        static void Paint(MeshRenderer renderer, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }

        GameObject FlatShape(string name, Mesh mesh, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(run.root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = run.art.glowAdd;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Paint(renderer, color);
            return go;
        }
    }
}
