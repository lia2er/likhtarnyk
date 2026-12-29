using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>Поведінка босів і відкладені удари по землі.</summary>
    public sealed class BossBrains
    {
        const float GazeRange = 17f;
        const float GazeHalfAngle = 24f;
        static readonly Color GazeColor = new Color(1f, 0.5f, 0.16f, 1f);

        struct Strike
        {
            public Vector3 center, forward;
            public float delay, radius, damage, height;
            public DebuffId? debuff;
            public bool cone, hurtsEnemies;
        }

        readonly Run run;
        readonly Enemies enemies;
        readonly List<Strike> strikes = new List<Strike>();

        public BossBrains(Run run, Enemies enemies)
        {
            this.run = run;
            this.enemies = enemies;
        }

        public Vector3 Think(Enemy boss, Vector3 toward, float distance, float dt)
        {
            bool furious = boss.hp < boss.maxHp * 0.5f;
            switch (boss.kind)
            {
                case EnemyKind.WolfKing: return WolfKing(boss, toward, distance, furious, dt);
                case EnemyKind.Mara: return Mara(boss, toward, distance, furious, dt);
                case EnemyKind.Vodianyk: return Vodianyk(boss, toward, distance, furious, dt);
                case EnemyKind.Khuha: return Khuha(boss, toward, distance, furious, dt);
                case EnemyKind.Zmii: return Zmii(boss, toward, distance, furious, dt);
                default: return Viy(boss, toward, furious, dt);
            }
        }

        // Три стрибки поспіль, потім виття з викликом зграї.
        Vector3 WolfKing(Enemy boss, Vector3 toward, float distance, bool furious, float dt)
        {
            int before = boss.state;
            var move = enemies.Lunge(boss, toward, distance, dt, 11f, furious ? 0.5f : 0.7f, 0.5f, 17f, 0.5f);
            if (before == 2 && boss.state == 0 && ++boss.counter >= 3)
            {
                boss.counter = 0;
                boss.timer = furious ? 2.2f : 3.2f;
                run.audio.Play(Sound.Roar, 0.9f, 1.25f);
                run.fx.Ring(boss.position, 1f, 7f, 0.6f, new Color(1.6f, 0.5f, 0.4f, 0.9f));
                Summon(EnemyKind.Wolf, furious ? 3 : 2, boss.position, 4f);
            }
            return move;
        }

        // Тримає відстань, стріляє колами вогнів, щезає та з'являється поруч.
        Vector3 Mara(Enemy boss, Vector3 toward, float distance, bool furious, float dt)
        {
            boss.timer -= dt;
            if (boss.timer <= 0f)
            {
                boss.counter++;
                boss.timer = furious ? 1.5f : 2.1f;
                if (boss.counter % 4 == 0)
                {
                    run.fx.Burst(boss.position + Vector3.up, new Color(0.7f, 1.2f, 2f), 40, 1.3f);
                    boss.position = World.ClampToGlade(run.OnCircle(run.hero.Position, 7.5f), 1f);
                    run.fx.Burst(boss.position + Vector3.up, new Color(0.7f, 1.2f, 2f), 40, 1.3f);
                    run.audio.Play(Sound.Telegraph, 0.8f, 1.5f);
                    Summon(EnemyKind.Bat, 6, boss.position, 2.5f);
                }
                else OrbRing(boss, furious ? 16 : 11, furious ? 6.2f : 5.2f, 14f, ProjectileKind.Orb, DebuffId.Curse, run.Range(0f, 360f));
            }
            return Circle(boss, toward, distance, 4f, 7f);
        }

        // Водяник: хвилі твані, віяло отруйних плювків, важкий стрибок, поклик потопельників.
        Vector3 Vodianyk(Enemy boss, Vector3 toward, float distance, bool furious, float dt)
        {
            boss.stateTime -= dt;
            if (boss.state == 3)
            {
                // У стрибку летить туди, де щойно з'явилася позначка.
                if (boss.stateTime <= 0f) { boss.state = 0; return Vector3.zero; }
                var to = boss.dir - boss.position;
                return to.magnitude < 0.4f ? Vector3.zero : to / Mathf.Max(boss.stateTime, dt);
            }
            boss.timer -= dt * (furious ? 1.35f : 1f);
            if (boss.timer > 0f) return toward * boss.speed;

            boss.timer = 2.5f;
            switch (boss.counter++ % 4)
            {
                case 0:
                    run.audio.Play(Sound.Splash, 0.9f, 0.6f);
                    for (int i = 0; i < (furious ? 6 : 4); i++)
                        AddCircle(i == 0 ? run.hero.Position : Near(run.hero.Position, 2.5f, 6f), 2.1f, 0.9f + i * 0.14f, 15f, DebuffId.Mire);
                    break;
                case 1:
                    run.audio.Play(Sound.Bolt, 0.8f, 0.5f);
                    int spits = furious ? 9 : 6;
                    for (int i = 0; i < spits; i++)
                        run.projectiles.Hostile(ProjectileKind.Spit, boss.position + Vector3.up, Quaternion.Euler(0f, (i - (spits - 1) / 2f) * 13f, 0f) * toward, 7f, 11f, DebuffId.Poison);
                    break;
                case 2:
                    boss.state = 3;
                    boss.stateTime = 0.95f;
                    boss.dir = run.hero.Position;
                    AddCircle(boss.dir, 3f, 0.95f, 22f, DebuffId.Mire);
                    run.audio.Play(Sound.Telegraph, 0.9f, 0.8f);
                    break;
                default:
                    run.audio.Play(Sound.Roar, 0.9f, 0.85f);
                    Summon(EnemyKind.Leech, furious ? 8 : 5, boss.position, 3f);
                    Summon(EnemyKind.Drowned, furious ? 3 : 2, boss.position, 4f);
                    break;
            }
            return Vector3.zero;
        }

        // Хуга: спіралі скалок, доріжка крижаних ударів, морозний подих довкола себе.
        Vector3 Khuha(Enemy boss, Vector3 toward, float distance, bool furious, float dt)
        {
            boss.stateTime -= dt;
            if (boss.state == 3)
            {
                boss.timer -= dt;
                if (boss.timer <= 0f)
                {
                    boss.timer = 0.13f;
                    boss.dir = Quaternion.Euler(0f, 23f, 0f) * boss.dir;
                    for (int arm = 0; arm < (furious ? 4 : 3); arm++)
                        run.projectiles.Hostile(ProjectileKind.Shard, boss.position + Vector3.up, Quaternion.Euler(0f, arm * (furious ? 90f : 120f), 0f) * boss.dir, 6f, 10f, DebuffId.Chill);
                }
                if (boss.stateTime > 0f) return Vector3.zero;
                boss.state = 0;
                boss.timer = 2.2f;
            }
            boss.timer -= dt * (furious ? 1.3f : 1f);
            if (boss.timer > 0f) return Circle(boss, toward, distance, 4.5f, 7.5f);

            boss.timer = 2.4f;
            switch (boss.counter++ % 4)
            {
                case 0:
                    boss.state = 3;
                    boss.stateTime = furious ? 2.2f : 1.6f;
                    boss.dir = toward;
                    boss.timer = 0.35f;
                    run.audio.Play(Sound.Freeze, 0.6f, 0.7f);
                    break;
                case 1:
                    run.audio.Play(Sound.Telegraph, 0.8f, 1.3f);
                    for (int i = 0; i < 7; i++) AddCircle(World.ClampToGlade(boss.position + toward * (2.2f + i * 2.1f), 0f), 1.5f, 0.55f + i * 0.13f, 14f, DebuffId.Chill);
                    if (furious)
                        for (int i = 1; i < 6; i++) AddCircle(World.ClampToGlade(boss.position + Quaternion.Euler(0f, 90f, 0f) * toward * ((i % 2 == 0 ? -1f : 1f) * (1.5f + i * 1.4f)), 0f), 1.5f, 0.6f + i * 0.13f, 14f, DebuffId.Chill);
                    break;
                case 2:
                    run.audio.Play(Sound.Telegraph, 1f, 0.9f);
                    AddCircle(boss.position, furious ? 7f : 6f, 1.15f, 16f, DebuffId.Chill);
                    break;
                default:
                    run.audio.Play(Sound.Roar, 0.7f, 1.6f);
                    Summon(EnemyKind.SnowWisp, furious ? 10 : 6, boss.position, 3f);
                    break;
            }
            return Vector3.zero;
        }

        // Змій: три голови дихають вогнем, вогняний дощ, розгін, поклик чортів.
        Vector3 Zmii(Enemy boss, Vector3 toward, float distance, bool furious, float dt)
        {
            if (boss.state == 1 || boss.state == 2) return enemies.Lunge(boss, toward, distance, dt, 99f, 0.8f, 0.55f, 16f, 2.2f);
            boss.stateTime -= dt;
            if (boss.state == 3)
            {
                boss.facing = boss.dir;
                if (boss.stateTime <= 0f) boss.state = 0;
                return Vector3.zero;
            }
            boss.timer -= dt * (furious ? 1.35f : 1f);
            if (boss.timer > 0f) return toward * boss.speed;

            boss.timer = 2.3f;
            switch (boss.counter++ % 4)
            {
                case 0:
                case 2:
                    const float windup = 1.05f;
                    boss.state = 3;
                    boss.stateTime = windup + 0.4f;
                    boss.dir = toward;
                    run.audio.Play(Sound.Telegraph, 1f, 0.6f);
                    AddCone(boss.position, toward, windup, 11.5f, 20f, 1.9f, DebuffId.Burn);
                    foreach (float angle in furious ? new[] { -52f, 52f, 180f } : new[] { -52f, 52f }) AddCone(boss.position, Quaternion.Euler(0f, angle, 0f) * toward, windup, 11.5f, 20f, 1.9f, DebuffId.Burn);
                    break;
                case 1:
                    run.audio.Play(Sound.Roar, 1f, 0.9f);
                    for (int i = 0; i < (furious ? 9 : 6); i++)
                        AddCircle(i == 0 ? run.hero.Position : Near(run.hero.Position, 1.5f, 6.5f), 1.7f, 0.8f + i * 0.17f, 15f, DebuffId.Burn);
                    if (furious) Summon(EnemyKind.Imp, 2, boss.position, 3f);
                    break;
                default:
                    boss.timer = 0f; // одразу розгін
                    return enemies.Lunge(boss, toward, distance, dt, 99f, 0.8f, 0.55f, 16f, 2.2f);
            }
            return Vector3.zero;
        }

        // Погляд конусом, удари з-під землі, виклик упирів. На половині здоров'я все частішає.
        Vector3 Viy(Enemy boss, Vector3 toward, bool furious, float dt)
        {
            boss.stateTime -= dt;
            float openTo = boss.state == 1 ? 1f : 0f;
            boss.lids = Mathf.MoveTowards(boss.lids, openTo, dt * (openTo > 0f ? 0.9f : 2f));
            boss.rig.Turn("LidL", -75f * boss.lids);
            boss.rig.Turn("LidR", -75f * boss.lids);

            if (boss.state == 1)
            {
                boss.facing = boss.dir;
                if (boss.stateTime <= 0f) boss.state = 0;
                return Vector3.zero;
            }

            boss.timer -= dt * (furious ? 1.45f : 1f);
            if (boss.timer > 0f) return toward * boss.speed;

            boss.timer = 3.4f;
            switch (boss.counter++ % 4)
            {
                case 0:
                case 2:
                    Gaze(boss, toward, furious);
                    break;
                case 1:
                    run.audio.Play(Sound.Telegraph);
                    for (int i = 0; i < (furious ? 7 : 4); i++)
                        AddCircle(i == 0 ? run.hero.Position : Near(run.hero.Position, 2f, 6f), 2.3f, 0.9f + i * 0.16f, 26f);
                    break;
                default:
                    run.audio.Play(Sound.Roar, 1f, 0.7f);
                    run.camera.Shake(0.5f);
                    int helpers = furious ? 9 : 6;
                    // Помічники — з того світу, де прийшла остання мить.
                    for (int i = 0; i < helpers; i++)
                        enemies.Spawn(run.Biome.id == BiomeId.Forest ? EnemyKind.Upyr : run.Biome.brute, run.hero.Position + Quaternion.Euler(0f, i * 360f / helpers, 0f) * Vector3.forward * 8f);
                    break;
            }
            return Vector3.zero;
        }

        void Gaze(Enemy boss, Vector3 toward, bool furious)
        {
            const float windup = 1.35f;
            boss.state = 1;
            boss.stateTime = windup + 0.5f;
            boss.dir = toward;
            run.audio.Play(Sound.Telegraph, 1f, 0.7f);
            AddCone(boss.position, toward, windup, GazeRange, 38f, 3f, DebuffId.Curse);
            if (!furious) return;
            AddCone(boss.position, Quaternion.Euler(0f, 120f, 0f) * toward, windup, GazeRange, 38f, 3f, DebuffId.Curse);
            AddCone(boss.position, Quaternion.Euler(0f, -120f, 0f) * toward, windup, GazeRange, 38f, 3f, DebuffId.Curse);
        }

        // ---------- Спільне ----------

        void Summon(EnemyKind kind, int count, Vector3 center, float radius)
        {
            for (int i = 0; i < count; i++) enemies.Spawn(kind, run.OnCircle(center, radius));
        }

        void OrbRing(Enemy boss, int count, float speed, float damage, ProjectileKind kind, DebuffId? debuff, float offset)
        {
            for (int i = 0; i < count; i++)
                run.projectiles.Hostile(kind, boss.position + Vector3.up * 0.8f, Quaternion.Euler(0f, offset + i * 360f / count, 0f) * Vector3.forward, speed, damage, debuff);
            run.audio.Play(Sound.Bolt, 0.8f, 0.6f);
        }

        static Vector3 Circle(Enemy boss, Vector3 toward, float distance, float near, float far)
        {
            if (distance > far) return toward * boss.speed;
            var side = new Vector3(-toward.z, 0f, toward.x);
            return (side - toward * (distance < near ? 0.8f : 0f)) * (boss.speed * 0.8f);
        }

        Vector3 Near(Vector3 center, float min, float max) => World.ClampToGlade(run.OnCircle(center, run.Range(min, max)), 0f);

        void AddCone(Vector3 center, Vector3 forward, float delay, float range, float damage, float height, DebuffId? debuff)
        {
            float yaw = Quaternion.LookRotation(forward).eulerAngles.y;
            run.fx.Telegraph(run.art.sector, center, yaw, range, delay, new Color(1f, 0.2f, 0.08f, 0.45f));
            strikes.Add(new Strike { center = center, forward = forward, delay = delay, radius = range, damage = damage, height = height, debuff = debuff, cone = true });
        }

        /// <summary>Удар по колу з попередженням. Може зачепити й нечисть.</summary>
        public void AddCircle(Vector3 center, float radius, float delay, float damage, DebuffId? debuff = null, bool hurtsEnemies = false)
        {
            var color = debuff.HasValue ? Color.Lerp(new Color(1f, 0.25f, 0.08f), Debuffs.Of(debuff.Value).color, 0.45f) : new Color(1f, 0.25f, 0.08f);
            color.a = 0.45f;
            run.fx.Telegraph(run.art.disc, center, 0f, radius, delay, color);
            strikes.Add(new Strike { center = center, delay = delay, radius = radius, damage = damage, debuff = debuff, hurtsEnemies = hurtsEnemies });
        }

        public void Clear() => strikes.Clear();

        public static bool InCone(Vector3 center, Vector3 forward, Vector3 point, float radius)
        {
            var to = point - center;
            to.y = 0f;
            return to.magnitude < radius && Vector3.Angle(forward, to) < GazeHalfAngle;
        }

        /// <summary>Чи впаде тут удар найближчим часом (для бота).</summary>
        internal bool WillStrike(Vector3 point)
        {
            foreach (var strike in strikes)
            {
                if (strike.cone ? InCone(strike.center, strike.forward, point, strike.radius + 0.6f) : Vector3.Distance(point, strike.center) < strike.radius + 0.7f) return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            if (run.Outcome != Outcome.None) strikes.Clear();
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                if (i >= strikes.Count) continue; // удар міг завершити ніч і очистити список
                var strike = strikes[i];
                strike.delay -= dt;
                strikes[i] = strike;
                if (strike.delay > 0f) continue;
                strikes.RemoveAt(i);
                Land(strike);
            }
        }

        void Land(Strike strike)
        {
            var hero = run.hero.Position;
            float power = Defs.DarknessDamage(run.rules.darkness) * Mathf.Max(1f, Defs.EnemyDamageScale(run.NightTime) / Defs.EnemyDamageScale(Defs.NightLength));
            bool hit;
            if (strike.cone)
            {
                run.camera.Shake(0.55f);
                run.audio.Play(Sound.Beam);
                run.fx.Cone(strike.center, Quaternion.LookRotation(strike.forward).eulerAngles.y, strike.radius, 0.45f, new Color(2.2f, 0.62f, 0.12f, 0.75f));
                for (int i = -4; i <= 4; i++)
                {
                    var direction = Quaternion.Euler(0f, i * GazeHalfAngle / 4.2f, 0f) * strike.forward;
                    run.fx.Lightning(strike.center + Vector3.up * strike.height, strike.center + direction * strike.radius, GazeColor, 0.2f, 0.35f);
                }
                hit = InCone(strike.center, strike.forward, hero, strike.radius);
            }
            else
            {
                run.camera.Shake(strike.hurtsEnemies ? 0.12f : 0.25f);
                run.audio.Play(Sound.Boom, strike.hurtsEnemies ? 0.35f : 0.6f, 1.2f, 0.08f);
                var color = strike.debuff.HasValue ? Debuffs.Of(strike.debuff.Value).color * 1.8f : new Color(2.4f, 1f, 0.3f);
                color.a = 1f;
                run.fx.Ring(strike.center, 0.4f, strike.radius * 1.2f, 0.35f, color);
                run.fx.Burst(strike.center, color, strike.hurtsEnemies ? 9 : 18, 1.2f);
                hit = Vector3.Distance(hero, strike.center) < strike.radius + Hero.Radius * 0.5f;
                if (strike.hurtsEnemies) enemies.HurtAround(strike.center, strike.radius, strike.damage * 2f, 6f);
            }
            if (hit && run.hero.Hurt(strike.damage * power) && strike.debuff.HasValue)
                run.hero.debuffs.Apply(strike.debuff.Value, strike.debuff == DebuffId.Chill ? 2 : 1);
        }
    }
}
