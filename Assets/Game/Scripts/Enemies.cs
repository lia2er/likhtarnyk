using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    public sealed class Enemy
    {
        public EnemyKind kind;
        public EnemyDef def;
        public Rig rig;
        public Vector3 position, knock, facing, dir;
        public float hp, maxHp, radius, speed, damage, scale;
        public float flash, slowTime, stunTime, age, phase, timer, stateTime, shoeReadyAt;
        public int state, nextInCell, counter;
        /// <summary>Повіки Вія: 0 — опущені, 1 — підняті.</summary>
        public float lids;
        public float hazardTick;
        /// <summary>Ліхтар, який ця істота летить гасити.</summary>
        public Beacons.Beacon prey;
        public bool elite, dead;
        public bool IsBoss => def.boss;
        /// <summary>Ворог щойно виник і ще не б'є.</summary>
        public bool IsRising => age < 0.45f;
    }

    /// <summary>Поява, рух, поведінка та смерть усіх ворогів.</summary>
    public sealed class Enemies
    {
        const float CellSize = 2f;
        const int Cells = 48;
        const float LeashDistance = 27f;
        const int MaxFlashing = 14;
        public const float SpawnDistance = 18.5f;

        readonly Run run;
        readonly List<Enemy> alive = new List<Enemy>();
        readonly Stack<Rig>[] pools = new Stack<Rig>[Defs.Enemies.Length];
        readonly int[] cellHeads = new int[Cells * Cells];
        readonly List<Enemy> buffer = new List<Enemy>();
        readonly BossBrains brains;
        int flashing;

        public IReadOnlyList<Enemy> Alive => alive;
        public readonly List<Enemy> Bosses = new List<Enemy>();
        public Enemy Boss => Bosses.Count > 0 ? Bosses[0] : null;

        public Enemies(Run run)
        {
            this.run = run;
            for (int i = 0; i < pools.Length; i++) pools[i] = new Stack<Rig>();
            brains = new BossBrains(run, this);
            RebuildGrid();
        }

        // ---------- Поява ----------

        public Enemy Spawn(EnemyKind kind, Vector3 position, bool elite = false)
        {
            var def = Defs.Of(kind);
            var pool = pools[(int)kind];
            var rig = pool.Count > 0 ? pool.Pop() : new Rig(run.art.enemies[(int)kind], run.root);
            rig.go.SetActive(true);
            rig.SetMaterial(null);

            float growth = Defs.EnemyHealthScale(run.NightTime);
            if (def.boss) growth = Mathf.Max(1f, growth / Defs.EnemyHealthScale(def.bossTime));
            // Кожна жарина, здобута цієї ночі, послаблює Вія.
            if (kind == EnemyKind.Viy && run.rules.goal == Goal.Dawn) growth *= 1f - 0.12f * Mathf.Min(4, run.Embers.Count);
            growth *= 1f + 0.08f * run.Crossings; // кожна брама трохи підіймає ставки
            float health = def.hp * growth * (elite ? 9f : 1f) * Defs.DarknessHealth(run.rules.darkness) * run.rules.enemyHealth;
            float scale = elite ? 1.7f : def.boss ? 1f : run.Range(0.9f, 1.12f);
            var enemy = new Enemy
            {
                kind = kind, def = def, rig = rig, elite = elite,
                position = World.ClampToGlade(position, def.radius),
                hp = health, maxHp = health, scale = scale, radius = def.radius * scale,
                speed = def.speed * (elite ? 0.92f : def.boss ? 1f : run.Range(0.9f, 1.1f)) * run.rules.enemySpeed * run.director.SpeedScale,
                damage = def.damage * Defs.EnemyDamageScale(run.NightTime) * Defs.DarknessDamage(run.rules.darkness) * (elite ? 1.5f : 1f),
                flash = -1f, phase = run.Range(0f, 6f), timer = run.Range(1f, 2.5f), facing = Vector3.back
            };
            rig.root.localScale = Vector3.one * 0.01f;
            rig.root.position = enemy.position;
            if (kind == EnemyKind.Moth || (!elite && (kind == EnemyKind.Bat || kind == EnemyKind.SnowWisp) && run.Chance(0.2f))) enemy.prey = run.beacons?.PickPrey();
            alive.Add(enemy);
            if (def.boss) Bosses.Add(enemy);
            return enemy;
        }

        /// <summary>Точка за межами екрана довкола героя, але всередині галявини.</summary>
        public Vector3 SpawnPoint()
        {
            var best = Vector3.zero;
            float bestDistance = -1f;
            for (int i = 0; i < 8; i++)
            {
                var point = World.ClampToGlade(run.OnCircle(run.hero.Position, SpawnDistance), 1f);
                float distance = Vector3.Distance(point, run.hero.Position);
                if (distance > SpawnDistance - 2f) return point;
                if (distance > bestDistance) { bestDistance = distance; best = point; }
            }
            return best;
        }

        internal bool WillStrike(Vector3 point) => brains.WillStrike(point);

        // ---------- Пошук ----------

        public Enemy Nearest(Vector3 position, float maxDistance, List<Enemy> except = null)
        {
            Enemy best = null;
            float bestSqr = maxDistance * maxDistance;
            foreach (var enemy in alive)
            {
                if (enemy.dead) continue;
                float sqr = (enemy.position - position).sqrMagnitude;
                if (sqr >= bestSqr || (except != null && except.Contains(enemy))) continue;
                bestSqr = sqr;
                best = enemy;
            }
            return best;
        }

        /// <summary>Усі живі вороги, яких торкається коло. Список спільний, не зберігати.</summary>
        public List<Enemy> Query(Vector3 center, float radius)
        {
            buffer.Clear();
            Collect(center, radius, buffer);
            return buffer;
        }

        void Collect(Vector3 center, float radius, List<Enemy> into)
        {
            const float biggest = 2f;
            int x0 = Cell(center.x - radius - biggest), x1 = Cell(center.x + radius + biggest);
            int z0 = Cell(center.z - radius - biggest), z1 = Cell(center.z + radius + biggest);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    for (int i = cellHeads[z * Cells + x]; i >= 0; i = alive[i].nextInCell)
                    {
                        var enemy = alive[i];
                        float reach = radius + enemy.radius;
                        if (!enemy.dead && (enemy.position - center).sqrMagnitude < reach * reach) into.Add(enemy);
                    }
        }

        static int Cell(float v) => Mathf.Clamp(Mathf.FloorToInt(v / CellSize) + Cells / 2, 0, Cells - 1);

        void RebuildGrid()
        {
            for (int i = 0; i < cellHeads.Length; i++) cellHeads[i] = -1;
            for (int i = 0; i < alive.Count; i++)
            {
                int cell = Cell(alive[i].position.z) * Cells + Cell(alive[i].position.x);
                alive[i].nextInCell = cellHeads[cell];
                cellHeads[cell] = i;
            }
        }

        // ---------- Шкода ----------

        public void Hurt(Enemy enemy, float damage, WeaponId source, Vector3 push, float knockback)
        {
            if (enemy.dead) return;
            damage *= run.Stats.damage * run.hero.debuffs.DamageFactor * run.Range(0.9f, 1.1f);
            run.damageBy[(int)source] += Mathf.Min(damage, enemy.hp);
            ApplyDamage(enemy, damage, push, knockback);
            if (enemy.dead && source == WeaponId.Bonfire && run.loadout.IsEvolved(WeaponId.Bonfire)) run.hero.Heal(0.6f);
        }

        /// <summary>Шкода не від зброї (воскресіння, маяки).</summary>
        public void HurtAround(Vector3 center, float radius, float damage, float knockback)
        {
            foreach (var enemy in new List<Enemy>(Query(center, radius)))
                ApplyDamage(enemy, damage, enemy.position - center, knockback);
        }

        void ApplyDamage(Enemy enemy, float damage, Vector3 push, float knockback)
        {
            enemy.hp -= damage;
            // Б'ють безперервно: без перерв і межі на кількість натовп був би суцільно білий.
            if (flashing < MaxFlashing && enemy.flash < (enemy.IsBoss ? -0.4f : -0.3f))
            {
                enemy.flash = enemy.IsBoss ? 0.045f : 0.07f;
                flashing++;
            }
            push.y = 0f;
            float weight = enemy.IsBoss ? 0.04f : enemy.elite ? 0.3f : 0.45f / enemy.radius;
            enemy.knock = Vector3.ClampMagnitude(enemy.knock + push.normalized * (knockback * weight), 14f);
            run.fx.Damage(enemy.position + Vector3.up * enemy.scale, damage, damage > 70f);
            run.audio.Play(Sound.Hit, 0.35f, 1f, 0.07f);
            if (enemy.hp <= 0f) Die(enemy);
        }

        void Die(Enemy enemy)
        {
            enemy.dead = true;
            run.Kills++;
            run.slain[(int)enemy.kind]++;
            if (enemy.kind == EnemyKind.Ashling) brains.AddCircle(enemy.position, 1.9f * enemy.scale, 0.65f, enemy.damage * 1.3f, DebuffId.Burn, true);
            run.fx.Burst(enemy.position + Vector3.up * 0.6f, DeathColor(enemy.kind), enemy.IsBoss ? 120 : enemy.elite ? 40 : 9, enemy.scale);
            run.audio.Play(Sound.Kill, enemy.IsBoss ? 1f : 0.4f, enemy.IsBoss ? 0.5f : 1f, 0.06f);
            run.pickups.DropFrom(enemy);
            if (!enemy.IsBoss) return;

            Bosses.Remove(enemy);
            run.BossesKilled++;
            run.Rumble(0.8f);
            run.camera.Shake(1f);
            run.fx.Ring(enemy.position, 1f, 16f, 1.1f, new Color(2.2f, 1.6f, 0.8f, 1f));
            run.audio.Play(Sound.Boom);
            run.projectiles.ClearHostile();
            run.director.OnBossKilled(enemy.kind);
        }

        static Color DeathColor(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Swamp: return new Color(0.5f, 1.3f, 0.35f);
                case EnemyKind.Upyr: return new Color(1.2f, 0.25f, 0.3f);
                case EnemyKind.Mara: return new Color(0.7f, 1.2f, 1.9f);
                case EnemyKind.Viy: return new Color(1.9f, 0.9f, 0.3f);
                case EnemyKind.Moth: return new Color(1.3f, 1.2f, 0.8f);
                case EnemyKind.Leech:
                case EnemyKind.Drowned:
                case EnemyKind.Vodianyk: return new Color(0.35f, 0.9f, 0.55f);
                case EnemyKind.Frostling:
                case EnemyKind.SnowWisp:
                case EnemyKind.Khuha: return new Color(0.7f, 1.2f, 1.7f);
                case EnemyKind.Imp:
                case EnemyKind.Ashling:
                case EnemyKind.Zmii: return new Color(1.8f, 0.65f, 0.2f);
                default: return new Color(0.75f, 0.45f, 1.5f);
            }
        }

        /// <summary>Перехід в інший світ: усі лишаються по той бік.</summary>
        public void VanishAll()
        {
            foreach (var enemy in alive) enemy.dead = true;
            Bosses.Clear();
            brains.Clear();
            RemoveDead();
            RebuildGrid();
        }

        /// <summary>Які чари взагалі накладає ця нечисть: дотиком, снарядом чи закляттям.</summary>
        public static DebuffId? DebuffOf(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Swamp: return DebuffId.Poison;
                case EnemyKind.Frostling: return DebuffId.Chill;
                case EnemyKind.Ashling: return DebuffId.Burn;
                case EnemyKind.Witch:
                case EnemyKind.Viy: return DebuffId.Curse;
                default: return TouchDebuff(kind);
            }
        }

        /// <summary>Які чари накладає дотик.</summary>
        static DebuffId? TouchDebuff(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Leech: return DebuffId.Poison;
                case EnemyKind.Drowned:
                case EnemyKind.Vodianyk: return DebuffId.Mire;
                case EnemyKind.SnowWisp:
                case EnemyKind.Khuha: return DebuffId.Chill;
                case EnemyKind.Imp:
                case EnemyKind.Zmii: return DebuffId.Burn;
                case EnemyKind.Mara: return DebuffId.Curse;
                default: return null;
            }
        }

        void Touch(Enemy enemy)
        {
            if (!run.hero.Hurt(enemy.damage)) return;
            var debuff = TouchDebuff(enemy.kind);
            if (debuff.HasValue) run.hero.debuffs.Apply(debuff.Value, debuff == DebuffId.Chill ? 2 : 1);
        }

        /// <summary>Небезпечна земля діє й на нечисть, окрім тієї, що тут живе.</summary>
        void TouchHazard(Enemy enemy, float dt)
        {
            if (enemy.def.flying || enemy.IsBoss) return;
            enemy.hazardTick -= dt;
            if (enemy.hazardTick > 0f) return;
            enemy.hazardTick = 0.5f;
            var hazard = run.world.HazardAt(enemy.position);
            if (hazard == HazardKind.Mire && enemy.kind != EnemyKind.Leech && enemy.kind != EnemyKind.Swamp) enemy.slowTime = Mathf.Max(enemy.slowTime, 0.6f);
            else if (hazard == HazardKind.Lava && enemy.kind != EnemyKind.Imp && enemy.kind != EnemyKind.Ashling) ApplyDamage(enemy, enemy.maxHp * 0.09f, Vector3.zero, 0f);
        }

        /// <summary>Світанок: уся нечисть згорає.</summary>
        public void BurnAll()
        {
            foreach (var enemy in alive)
            {
                if (enemy.dead) continue;
                enemy.dead = true;
                run.Kills++;
                run.fx.Burst(enemy.position + Vector3.up * 0.6f, new Color(2.2f, 1.4f, 0.5f), 10);
            }
            Bosses.Clear();
        }

        // ---------- Крок ----------

        public void Tick(float dt)
        {
            RemoveDead();
            RebuildGrid();
            brains.Tick(dt);
            flashing = 0;
            foreach (var enemy in alive)
                if (enemy.flash > 0f) flashing++;
            for (int i = 0; i < alive.Count; i++)
            {
                var enemy = alive[i];
                if (enemy.dead) continue;
                TickEnemy(enemy, dt);
            }
        }

        void TickEnemy(Enemy enemy, float dt)
        {
            enemy.age += dt;
            enemy.flash -= dt;
            enemy.slowTime -= dt;
            enemy.stunTime -= dt;

            var heroPosition = run.hero.Position;
            var toHero = heroPosition - enemy.position;
            float distance = toHero.magnitude;
            if (enemy.prey == null && distance > LeashDistance && run.Outcome == Outcome.None)
            {
                enemy.position = SpawnPoint();
                toHero = heroPosition - enemy.position;
                distance = toHero.magnitude;
            }
            var toward = distance > 0.01f ? toHero / distance : Vector3.zero;

            var move = Vector3.zero;
            if (enemy.stunTime <= 0f && !enemy.IsRising)
                move = enemy.IsBoss ? brains.Think(enemy, toward, distance, dt) : Think(enemy, toward, distance, dt);
            if (run.Outcome == Outcome.Dead) move *= 0.25f;
            if (enemy.slowTime > 0f) move *= enemy.IsBoss ? 0.85f : 0.6f;

            if (!enemy.IsBoss) move += Separation(enemy) * 2.6f;
            var next = enemy.position + (move + enemy.knock) * dt;
            enemy.knock = Vector3.MoveTowards(enemy.knock, Vector3.zero, 32f * dt);
            enemy.position = enemy.def.flying || enemy.IsBoss
                ? World.ClampToGlade(next, enemy.radius)
                : run.world.Resolve(next, enemy.radius * 0.8f);

            if (move.sqrMagnitude > 0.05f && enemy.state != 1) enemy.facing = Vector3.Slerp(enemy.facing, enemy.state == 2 ? enemy.dir : enemy.prey != null ? move.normalized : toward, 10f * dt);
            Animate(enemy, move.magnitude, dt);

            if (!enemy.IsRising && enemy.stunTime <= 0f && distance < enemy.radius + Hero.Radius) Touch(enemy);
            TouchHazard(enemy, dt);
        }

        Vector3 Think(Enemy enemy, Vector3 toward, float distance, float dt)
        {
            if (enemy.prey != null || enemy.kind == EnemyKind.Moth)
            {
                var flight = HuntLantern(enemy, distance, dt);
                if (flight.HasValue) return flight.Value;
            }
            switch (enemy.kind)
            {
                case EnemyKind.Bat:
                case EnemyKind.SnowWisp:
                case EnemyKind.Moth:
                    var side = new Vector3(-toward.z, 0f, toward.x);
                    return (toward + side * (Mathf.Sin(enemy.age * 3.2f + enemy.phase) * 0.75f)).normalized * enemy.speed;

                case EnemyKind.Swamp:
                    enemy.timer -= dt;
                    if (distance < 9f && enemy.timer <= 0f)
                    {
                        enemy.timer = 3.2f;
                        run.projectiles.Hostile(ProjectileKind.Spit, enemy.position + Vector3.up * 0.7f, toward, 6.2f, enemy.damage, DebuffId.Poison);
                    }
                    if (distance > 7f) return toward * enemy.speed;
                    return distance < 4.5f ? -toward * (enemy.speed * 0.7f) : Vector3.zero;

                case EnemyKind.Wolf:
                    return Lunge(enemy, toward, distance, dt, 6f, 0.55f, 0.42f, 12.5f, 2.6f);

                case EnemyKind.Imp:
                    return Lunge(enemy, toward, distance, dt, 4.6f, 0.42f, 0.3f, 13f, 1.9f);

                case EnemyKind.Frostling:
                    enemy.timer -= dt;
                    if (distance < 10f && enemy.timer <= 0f)
                    {
                        enemy.timer = 3.2f;
                        run.projectiles.Hostile(ProjectileKind.Shard, enemy.position + Vector3.up * 0.8f, toward, 8f, enemy.damage, DebuffId.Chill);
                    }
                    return KeepDistance(enemy, toward, distance, 5f, 7.5f);

                case EnemyKind.Witch:
                    enemy.timer -= dt;
                    if (distance < 11f && enemy.timer <= 0f)
                    {
                        enemy.timer = 4.2f;
                        brains.AddCircle(run.hero.Position, 1.9f, 1f, enemy.damage, DebuffId.Curse);
                        run.audio.Play(Sound.Telegraph, 0.35f, 1.7f, 0.3f);
                    }
                    var around = new Vector3(-toward.z, 0f, toward.x) * (Mathf.Sin(enemy.age * 0.7f + enemy.phase * 0.1f) * enemy.speed * 0.7f);
                    return KeepDistance(enemy, toward, distance, 5.5f, 8f) + around;

                default:
                    return toward * enemy.speed;
            }
        }

        /// <summary>Політ до ліхтаря й кружляння над ним. null — гасити нічого, час братися до героя.</summary>
        Vector3? HuntLantern(Enemy enemy, float heroDistance, float dt)
        {
            bool moth = enemy.kind == EnemyKind.Moth;
            // Нетлю ніщо не відверне від світла, інші летючі кидаються на героя, щойно він поруч.
            if (enemy.prey != null && (!enemy.prey.lit || run.beacons.Kindled || (!moth && heroDistance < 4.5f))) enemy.prey = null;
            if (enemy.prey == null && moth) enemy.prey = run.beacons.PickPrey();
            if (enemy.prey == null) return null;
            var to = enemy.prey.position - enemy.position;
            to.y = 0f;
            float distance = to.magnitude;
            var ahead = distance > 0.01f ? to / distance : Vector3.forward;
            var side = new Vector3(-ahead.z, 0f, ahead.x);
            if (distance > 1.5f) return (ahead + side * (Mathf.Sin(enemy.age * 4f + enemy.phase) * 0.45f)).normalized * enemy.speed;
            enemy.prey.Drain((moth ? 0.05f : 0.03f) * dt);
            return (side + ahead * (distance - 0.9f)) * (enemy.speed * 0.7f);
        }

        static Vector3 KeepDistance(Enemy enemy, Vector3 toward, float distance, float near, float far) =>
            distance > far ? toward * enemy.speed : distance < near ? -toward * (enemy.speed * 0.7f) : Vector3.zero;

        /// <summary>Стани кидка: 0 — підхід, 1 — присідання з попередженням, 2 — стрибок.</summary>
        public Vector3 Lunge(Enemy enemy, Vector3 toward, float distance, float dt, float range, float windup, float duration, float speed, float cooldown)
        {
            enemy.timer -= dt;
            enemy.stateTime -= dt;
            if (enemy.state == 0)
            {
                if (distance > range || enemy.timer > 0f) return toward * enemy.speed;
                enemy.state = 1;
                enemy.stateTime = windup;
                enemy.dir = toward;
                enemy.facing = toward;
                float yaw = Quaternion.LookRotation(toward).eulerAngles.y;
                run.fx.Telegraph(run.art.arrow, enemy.position, yaw, speed * duration / 2f, windup, new Color(1f, 0.15f, 0.1f, 0.5f));
            }
            if (enemy.state == 1)
            {
                if (enemy.stateTime > 0f) return Vector3.zero;
                enemy.state = 2;
                enemy.stateTime = duration;
            }
            if (enemy.stateTime > 0f) return enemy.dir * speed;
            enemy.state = 0;
            enemy.timer = cooldown;
            return Vector3.zero;
        }

        Vector3 Separation(Enemy enemy)
        {
            var push = Vector3.zero;
            int cx = Cell(enemy.position.x), cz = Cell(enemy.position.z), seen = 0;
            for (int z = Mathf.Max(0, cz - 1); z <= Mathf.Min(Cells - 1, cz + 1); z++)
                for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(Cells - 1, cx + 1); x++)
                    for (int i = cellHeads[z * Cells + x]; i >= 0; i = alive[i].nextInCell)
                    {
                        var other = alive[i];
                        if (other == enemy || other.dead || ++seen > 14) continue;
                        var away = enemy.position - other.position;
                        float min = (enemy.radius + other.radius) * 0.95f;
                        float sqr = away.sqrMagnitude;
                        if (sqr >= min * min || sqr < 0.0001f) continue;
                        float distance = Mathf.Sqrt(sqr);
                        push += away / distance * (1f - distance / min);
                    }
            return Vector3.ClampMagnitude(push, 1f);
        }

        void Animate(Enemy enemy, float pace, float dt)
        {
            float rise = Mathf.Clamp01(enemy.age / 0.45f);
            enemy.rig.root.localScale = Vector3.one * (enemy.scale * Mathf.Max(0.01f, rise));
            enemy.rig.root.SetPositionAndRotation(enemy.position, Quaternion.LookRotation(enemy.facing.sqrMagnitude > 0.01f ? enemy.facing : Vector3.back));
            enemy.rig.SetMaterial(enemy.flash > 0f && Options.Active.flashes ? run.art.flash : null);
            switch (enemy.kind)
            {
                case EnemyKind.Bat:
                    enemy.phase += dt * 17f;
                    enemy.rig.Flap(enemy.phase);
                    enemy.rig.Hover(enemy.phase * 0.3f, 0.12f, 12f);
                    break;
                case EnemyKind.Moth:
                    enemy.phase += dt * 21f;
                    enemy.rig.Flap(enemy.phase);
                    enemy.rig.Hover(enemy.phase * 0.22f, 0.2f, 8f);
                    break;
                case EnemyKind.Shadow:
                case EnemyKind.Ashling:
                    enemy.phase += dt * 6f;
                    enemy.rig.Hover(enemy.phase, 0.06f, 10f);
                    break;
                case EnemyKind.SnowWisp:
                    enemy.phase += dt * 5f;
                    enemy.rig.Hover(enemy.phase, 0.14f, 8f);
                    enemy.rig.Turn("Ring", 0f, enemy.phase * 90f);
                    break;
                case EnemyKind.Leech:
                    enemy.phase += dt * 13f;
                    enemy.rig.Hover(enemy.phase, 0.03f, 0f);
                    enemy.rig.Turn("Tail", 0f, Mathf.Sin(enemy.phase) * 34f);
                    enemy.rig.Turn("Head", 0f, -Mathf.Sin(enemy.phase) * 20f);
                    break;
                case EnemyKind.Witch:
                    enemy.phase += dt * 3f;
                    enemy.rig.Hover(enemy.phase, 0.16f, 7f);
                    break;
                case EnemyKind.Khuha:
                    enemy.phase += dt * 2.4f;
                    enemy.rig.Hover(enemy.phase, 0.25f, 5f);
                    enemy.rig.Turn("Ring", 0f, enemy.phase * 40f);
                    enemy.rig.Turn("ArmL", Mathf.Sin(enemy.phase) * 16f);
                    enemy.rig.Turn("ArmR", Mathf.Sin(enemy.phase + 1.4f) * 16f);
                    break;
                case EnemyKind.Zmii:
                    enemy.phase += dt * (2f + pace);
                    float stride = Mathf.Clamp01(pace / 2f);
                    // Тіло низьке: від звичайного погойдування лапи провалювалися б під землю.
                    enemy.rig.Walk(enemy.phase, stride * 0.3f);
                    // Лапи йдуть навхрест: уперед — у повітрі, назад — по землі, а тіло вигинається слідом.
                    for (int leg = 0; leg < 4; leg++)
                    {
                        float side = leg % 2 == 0 ? -1f : 1f, step = enemy.phase + (leg == 0 || leg == 3 ? 0f : Mathf.PI);
                        enemy.rig.Turn(leg == 0 ? "LegL" : leg == 1 ? "LegR" : leg == 2 ? "LegL2" : "LegR2", 0f, -side * Mathf.Sin(step) * 24f * stride, side * Mathf.Max(0f, Mathf.Cos(step)) * 16f * stride);
                    }
                    enemy.rig.Turn("Body", 0f, Mathf.Sin(enemy.phase) * 5f * stride);
                    enemy.rig.Turn("Tail", 0f, Mathf.Sin(enemy.phase * 0.7f) * 18f);
                    // Перед подихом голови завмирають точно вздовж конусів і закидаються, а з вогнем б'ють уперед.
                    // 1.45 с — увесь стан подиху в BossBrains.Zmii, вогонь виходить за 0.4 с до кінця.
                    float breath = enemy.state == 3 ? Mathf.Clamp01((1.45f - enemy.stateTime) / 0.3f) * Mathf.Clamp01(enemy.stateTime / 0.2f) : 0f;
                    float nod = Mathf.Lerp(4f, -16f, (enemy.stateTime - 0.35f) / 0.12f) * breath, sway = 1f - 0.9f * breath;
                    enemy.rig.Turn("HeadL", nod + Mathf.Sin(enemy.phase * 0.9f) * 7f * sway, Mathf.Sin(enemy.phase * 0.6f) * 9f * sway);
                    enemy.rig.Turn("Head", nod + Mathf.Sin(enemy.phase * 0.8f + 2f) * 7f * sway, Mathf.Sin(enemy.phase * 0.5f + 1f) * 9f * sway);
                    enemy.rig.Turn("HeadR", nod + Mathf.Sin(enemy.phase + 4f) * 7f * sway, Mathf.Sin(enemy.phase * 0.7f + 3f) * 9f * sway);
                    break;
                case EnemyKind.Mara:
                    enemy.phase += dt * 2.6f;
                    enemy.rig.Hover(enemy.phase, 0.22f, 6f);
                    enemy.rig.Turn("ArmL", Mathf.Sin(enemy.phase) * 14f);
                    enemy.rig.Turn("ArmR", Mathf.Sin(enemy.phase + 1f) * 14f);
                    break;
                default:
                    enemy.phase += dt * (2f + pace * 2.6f / enemy.scale);
                    enemy.rig.Walk(enemy.phase, Mathf.Clamp01(pace / 2f));
                    break;
            }
        }

        void RemoveDead()
        {
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                var enemy = alive[i];
                if (!enemy.dead) continue;
                enemy.rig.go.SetActive(false);
                pools[(int)enemy.kind].Push(enemy.rig);
                alive[i] = alive[alive.Count - 1];
                alive.RemoveAt(alive.Count - 1);
            }
        }
    }
}
