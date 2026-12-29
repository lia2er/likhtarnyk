using UnityEngine;

namespace Likhtarnyk
{
    public sealed class Hero
    {
        public const float Radius = 0.42f;
        const float DashTime = 0.17f;
        const float DashSpeed = 19f;
        const float DashCooldown = 2.2f;
        const float HurtProtection = 0.5f;

        readonly Run run;
        readonly Rig rig;
        readonly Light lantern;
        readonly float lanternPower;
        Vector3 velocity;
        float walkPhase;
        float dashLeft, dashCooldown, protection, hurtFlash;
        int revivesUsed;
        float hazardTick;

        public readonly Debuffs debuffs;

        public Vector3 Position { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.back;
        public float Hp { get; private set; }
        public float DashCharge => 1f - Mathf.Clamp01(dashCooldown / DashCooldown);
        public bool IsDashing => dashLeft > 0f;
        public float HurtFlash => hurtFlash;

        public Hero(Run run)
        {
            this.run = run;
            debuffs = new Debuffs(run);
            Hp = run.Stats.maxHp;
            Position = new Vector3(0f, 0f, -2.2f);
            rig = new Rig(run.art.heroes[(int)run.heroDef.id], run.root);
            lantern = rig.go.GetComponentInChildren<Light>();
            lanternPower = lantern.intensity * run.rules.lantern;
            lantern.shadows = GraphicsOptions.LanternShadows(lantern.shadows);
            UpdateTransform();
        }

        public void TickIdle(float dt)
        {
            walkPhase += dt * 1.6f;
            rig.Hover(walkPhase, 0.025f, 0f);
            Facing = new Vector3(0.25f, 0f, -1f).normalized;
            Flicker();
            UpdateTransform();
        }

        public void Tick(HeroCommand command, float dt)
        {
            var wanted = Vector3.ClampMagnitude(new Vector3(command.move.x, 0f, command.move.y), 1f);
            if (wanted.sqrMagnitude > 0.02f && !IsDashing) Facing = wanted.normalized;

            dashCooldown = Mathf.Max(0f, dashCooldown - dt);
            protection = Mathf.Max(0f, protection - dt);
            hurtFlash = Mathf.Max(0f, hurtFlash - dt * 2.5f);

            debuffs.Tick(dt);
            var hazard = run.world.HazardAt(Position);
            if (debuffs.IsFrozen)
            {
                wanted = Vector3.zero;
                command.dash = false;
            }

            if (command.dash && dashCooldown <= 0f && !run.rules.noDash)
            {
                debuffs.Remove(DebuffId.Burn);
                dashLeft = DashTime;
                dashCooldown = DashCooldown;
                protection = Mathf.Max(protection, DashTime + 0.12f);
                run.audio.Play(Sound.Dash, 0.7f);
                run.fx.Burst(Position + Vector3.up * 0.4f, new Color(1.4f, 1.1f, 0.6f, 0.8f), 10, 0.8f);
            }

            if (IsDashing)
            {
                velocity = Facing * DashSpeed;
                dashLeft -= dt;
                run.fx.Embers(Position + Vector3.up * 0.6f, new Color(2f, 1.3f, 0.5f), 1);
            }
            else
            {
                // На льоду герой розганяється й гальмує поволі.
                float grip = hazard == HazardKind.Ice ? 9f : 60f;
                velocity = Vector3.MoveTowards(velocity, wanted * (run.Stats.speed * debuffs.SpeedFactor), grip * dt);
                TouchHazard(hazard, dt);
            }

            Position = run.world.Resolve(Position + velocity * dt, Radius);
            if (run.Outcome == Outcome.None) Hp = Mathf.Min(run.Stats.maxHp, Hp + run.Stats.regen * debuffs.HealFactor * dt);

            float pace = Mathf.Clamp01(velocity.magnitude / 5f);
            walkPhase += dt * (3f + 9f * pace);
            rig.Walk(walkPhase, pace);
            rig.SetVisible(protection <= 0f || IsDashing || Mathf.Repeat(protection, 0.16f) < 0.1f);
            Flicker();
            UpdateTransform();
        }

        void TouchHazard(HazardKind hazard, float dt)
        {
            hazardTick -= dt;
            if (hazard == HazardKind.None || hazard == HazardKind.Ice || hazardTick > 0f || run.Outcome != Outcome.None) return;
            hazardTick = 0.4f;
            if (hazard == HazardKind.Mire) debuffs.Apply(DebuffId.Mire);
            else if (Hurt(6f * Defs.EnemyDamageScale(run.NightTime))) debuffs.Apply(DebuffId.Burn);
        }

        /// <summary>Повільна втрата здоров'я від чарів. Сама не вбиває.</summary>
        public void Drain(float amount)
        {
            if (run.Outcome == Outcome.None) Hp = Mathf.Max(Mathf.Min(1f, Hp), Hp - amount);
        }

        /// <summary>Перехід в інший світ.</summary>
        public void Arrive(Vector3 position)
        {
            Position = position;
            velocity = Vector3.zero;
            dashLeft = 0f;
            debuffs.Clear();
            Protect(2f);
            UpdateTransform();
        }

        /// <summary>Повертає true, якщо удар справді дійшов.</summary>
        public bool Hurt(float damage)
        {
            if (protection > 0f || run.Outcome != Outcome.None) return false;
            // Броня не робить невразливим: щонайменше п'ята частина удару проходить.
            Hp -= Mathf.Max(1f, damage * 0.2f, damage - run.Stats.armor);
            protection = HurtProtection;
            hurtFlash = 1f;
            run.camera.Shake(0.45f);
            run.Rumble(0.6f);
            run.audio.Play(Sound.Hurt, 0.9f);
            run.fx.Burst(Position + Vector3.up * 0.8f, new Color(1.8f, 0.25f, 0.2f), 12);
            if (Hp > 0f) return true;

            if (revivesUsed < run.Stats.revives)
            {
                revivesUsed++;
                Hp = run.Stats.maxHp * 0.6f;
                protection = 2.5f;
                run.enemies.HurtAround(Position, 9f, 200f, 16f);
                run.fx.Ring(Position, 0.5f, 10f, 0.8f, new Color(0.6f, 1.6f, 2.4f, 1f));
                run.audio.Play(Sound.LevelUp);
                run.Announce("Жива вода", "Ще не час помирати");
                debuffs.Clear();
                return false;
            }

            Hp = 0f;
            rig.SetVisible(false);
            lantern.enabled = false;
            run.fx.Burst(Position + Vector3.up, new Color(2f, 1.3f, 0.5f), 70, 1.3f);
            run.camera.Shake(1f);
            run.Rumble(1f);
            run.Finish(Outcome.Dead);
            return false;
        }

        public void Heal(float amount)
        {
            if (Hp <= 0f || run.rules.noHealing) return;
            Hp = Mathf.Min(run.Stats.maxHp, Hp + amount * debuffs.HealFactor);
        }

        public void Protect(float seconds) => protection = Mathf.Max(protection, seconds);

        void Flicker()
        {
            float time = Time.time;
            lantern.intensity = lanternPower * (1f + 0.07f * Mathf.Sin(time * 11f) + 0.05f * Mathf.Sin(time * 23.7f));
        }

        void UpdateTransform()
        {
            var turn = Quaternion.LookRotation(Facing);
            rig.root.SetPositionAndRotation(Position, Quaternion.Slerp(rig.root.rotation, turn, 0.25f));
        }
    }
}
