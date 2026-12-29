using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk.Autoplay
{
    /// <summary>
    /// Гравець-бот. Дивиться на поле кілька разів на секунду, як людина, і обирає
    /// найбезпечніший напрямок у бік здобичі. Менша увага — довша реакція.
    /// </summary>
    public sealed class Bot
    {
        const int Directions = 16;

        readonly System.Random random;
        readonly float reaction;
        readonly bool clever;
        HeroCommand command;
        float thinkIn;

        /// <summary>Чи ходить бот крізь брами.</summary>
        public bool Travels { get; set; } = true;

        /// <param name="clever">true — збирає пари для пробудження; false — бере картки навмання.</param>
        public Bot(int seed, float reaction, bool clever)
        {
            random = new System.Random(seed);
            this.reaction = reaction;
            this.clever = clever;
        }

        public HeroCommand Think(Run run, float dt)
        {
            thinkIn -= dt;
            command.dash = false;
            if (thinkIn > 0f) return command;
            thinkIn = reaction * (0.7f + 0.6f * (float)random.NextDouble());

            var hero = run.hero.Position;
            bool hurt = run.hero.Hp < run.Stats.maxHp * 0.6f;
            var goal = Goal(run, hero, hurt);
            float bestScore = float.MinValue, stayScore = Score(run, hero, hero, goal);
            var best = Vector3.zero;
            for (int i = 0; i < Directions; i++)
            {
                float angle = i * Mathf.PI * 2f / Directions;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float score = Score(run, hero, run.world.Resolve(hero + direction * (run.Stats.speed * 0.28f), Hero.Radius), goal)
                    + 0.7f * Score(run, hero, run.world.Resolve(hero + direction * (run.Stats.speed * 0.7f), Hero.Radius), goal);
                if (score <= bestScore) continue;
                bestScore = score;
                best = direction;
            }
            command.move = new Vector2(best.x, best.z);
            command.dash = stayScore < -14f && run.hero.DashCharge >= 1f;
            return command;
        }

        Vector3 Goal(Run run, Vector3 hero, bool hurt)
        {
            if (Travels && run.gate != null && run.gate.IsUsable && (!run.rules.HasStory || run.beacons.Kindled || run.beacons.Glow < 0.25f) && (!hurt || run.rules.goal == Likhtarnyk.Goal.Worlds)) return run.gate.Position;
            if (run.strays.Position.HasValue && !hurt)
            {
                if (!run.strays.IsFollowing) { if (Vector3.Distance(run.strays.Position.Value, hero) < 24f) return run.strays.Position.Value; }
                else return NearestLight(run, hero);
            }
            Vector3? beacon = null;
            float distance = run.rules.goal == Likhtarnyk.Goal.Lanterns || run.rules.goal == Likhtarnyk.Goal.Worlds ? 200f : run.rules.HasStory && !run.beacons.Kindled ? 30f : 16f;
            foreach (var b in run.beacons.All)
            {
                float d = Vector3.Distance(b.position, hero);
                if ((b.lit && !(b.NeedsHelp && !run.beacons.Kindled)) || d > distance) continue;
                distance = d;
                beacon = b.position;
            }
            if (beacon.HasValue && (run.enemies.Boss == null || run.rules.goal == Likhtarnyk.Goal.Lanterns)) return beacon.Value;
            return run.pickups.BestTarget(hero, hurt) ?? Vector3.zero;
        }

        static Vector3 NearestLight(Run run, Vector3 hero)
        {
            var best = Vector3.zero;
            foreach (var b in run.beacons.All)
                if (b.lit && Vector3.Distance(b.position, hero) < Vector3.Distance(best, hero)) best = b.position;
            return best;
        }

        static float Score(Run run, Vector3 hero, Vector3 point, Vector3 goal)
        {
            float score = (Vector3.Distance(hero, goal) - Vector3.Distance(point, goal)) * 1.3f;
            foreach (var enemy in run.enemies.Alive)
            {
                if (enemy.dead) continue;
                float gap = Vector3.Distance(enemy.position, point) - enemy.radius - Hero.Radius;
                float comfort = enemy.IsBoss ? 3.2f : 1.9f;
                if (gap < comfort) score -= (comfort - Mathf.Max(gap, -0.3f)) * (gap < 0.45f ? 8f : 2.4f);
            }
            if (run.enemies.WillStrike(point)) score -= 40f;
            if (run.projectiles.WillHit(point, 0.45f)) score -= 14f;
            var hazard = run.world.HazardAt(point);
            if (hazard == HazardKind.Lava) score -= 13f;
            else if (hazard == HazardKind.Mire) score -= 5f;
            float edge = point.magnitude - (World.Radius - 5f);
            if (edge > 0f) score -= edge * 2.5f;
            return score;
        }

        public int Pick(Run run, IReadOnlyList<Offer> offers)
        {
            if (!clever) return random.Next(offers.Count);
            int best = 0;
            float bestValue = float.MinValue;
            for (int i = 0; i < offers.Count; i++)
            {
                float value = Value(run, offers[i]) + (float)random.NextDouble();
                if (value <= bestValue) continue;
                bestValue = value;
                best = i;
            }
            return best;
        }

        static float Value(Run run, Offer offer)
        {
            switch (offer.type)
            {
                case OfferType.Evolve: return 100f;
                case OfferType.Weapon: return offer.level > 1 ? 6f + offer.level * 0.6f : run.loadout.WeaponOrder.Count < 3 ? 8f : 5f;
                case OfferType.Passive:
                    foreach (var id in run.loadout.WeaponOrder)
                        if ((int)Defs.Of(id).evolvesWith == offer.id && offer.level == 1) return 7.5f;
                    return 4f;
                default: return 1f;
            }
        }
    }
}
