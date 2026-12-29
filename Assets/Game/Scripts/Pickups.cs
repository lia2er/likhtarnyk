using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    public enum PickupKind { SparkSmall, SparkMedium, SparkLarge, Coin, Food, Star, Chest }

    /// <summary>Іскри досвіду, монети, вареники, зірки та скрині.</summary>
    public sealed class Pickups
    {
        const int MaxSparks = 260;

        sealed class Pickup
        {
            public PickupKind kind;
            public Transform transform;
            public Vector3 position, velocity;
            public int value;
            public float age, pull;
            public bool attracted;
        }

        readonly Run run;
        readonly List<Pickup> active = new List<Pickup>();
        readonly Dictionary<PickupKind, Stack<Pickup>> pools = new Dictionary<PickupKind, Stack<Pickup>>();
        int sparks;

        public Pickups(Run run) => this.run = run;

        public void DropFrom(Enemy enemy)
        {
            if (enemy.kind == EnemyKind.Viy && run.rules.goal == Goal.Dawn) return; // далі одразу світанок
            int xp = Mathf.RoundToInt(enemy.def.xp * (enemy.elite ? 8 : 1) * run.director.XpScale);
            if (enemy.IsBoss)
            {
                for (int i = 0; i < 12; i++) DropXp(enemy.position + run.OnCircle(Vector3.zero, run.Range(0.5f, 2.5f)), xp / 12);
                for (int i = 0; i < 12; i++) Drop(PickupKind.Coin, enemy.position + run.OnCircle(Vector3.zero, run.Range(0.5f, 3f)), 4);
                Drop(PickupKind.Chest, enemy.position, 0);
                Drop(PickupKind.Food, enemy.position + Vector3.right * 1.5f, 0);
                return;
            }
            DropXp(enemy.position, xp);
            if (enemy.elite) Drop(PickupKind.Chest, enemy.position, 0);
            else if (run.Chance(0.04f * run.rules.coinDrop)) Drop(PickupKind.Coin, enemy.position, 1);
            else if (run.Chance(0.0055f)) Drop(PickupKind.Food, enemy.position, 0);
            else if (run.Chance(0.0025f)) Drop(PickupKind.Star, enemy.position, 0);
        }

        void DropXp(Vector3 position, int xp)
        {
            if (sparks >= MaxSparks)
            {
                // Забагато іскор на землі: досвід переходить до вже наявної.
                foreach (var pickup in active)
                    if (pickup.kind <= PickupKind.SparkLarge && !pickup.attracted) { pickup.value += xp; return; }
            }
            Drop(xp >= 12 ? PickupKind.SparkLarge : xp >= 3 ? PickupKind.SparkMedium : PickupKind.SparkSmall, position, xp);
        }

        public void Drop(PickupKind kind, Vector3 position, int value)
        {
            if (!pools.TryGetValue(kind, out var pool)) pools[kind] = pool = new Stack<Pickup>();
            var pickup = pool.Count > 0 ? pool.Pop() : new Pickup { kind = kind, transform = Object.Instantiate(Prefab(kind), run.root).transform };
            pickup.position = run.world.Resolve(position, 0.3f);
            pickup.value = value;
            pickup.age = run.Range(0f, 0.2f);
            pickup.pull = 0f;
            pickup.attracted = false;
            pickup.transform.gameObject.SetActive(true);
            if (kind <= PickupKind.SparkLarge) sparks++;
            active.Add(pickup);
        }

        /// <summary>Найпривабливіша здобич для бота.</summary>
        internal Vector3? BestTarget(Vector3 from, bool hurt)
        {
            Vector3? best = null;
            float bestScore = float.MaxValue;
            foreach (var pickup in active)
            {
                if (pickup.attracted) continue;
                float bonus = pickup.kind == PickupKind.Chest ? 14f : pickup.kind == PickupKind.Food ? (hurt ? 14f : 0f) : pickup.kind == PickupKind.Star ? 8f : pickup.kind == PickupKind.SparkSmall ? 0f : 2f;
                float score = Vector3.Distance(pickup.position, from) - bonus;
                if (score >= bestScore) continue;
                bestScore = score;
                best = pickup.position;
            }
            return best;
        }

        /// <summary>Перехід в інший світ: усе цінне забираємо з собою.</summary>
        public void TakeEverything()
        {
            foreach (var pickup in active)
            {
                Release(pickup);
                if (pickup.kind <= PickupKind.SparkLarge) run.GainXp(pickup.value);
                else if (pickup.kind == PickupKind.Coin) run.GainCoins(pickup.value);
                else if (pickup.kind == PickupKind.Chest) run.GainChest();
            }
            active.Clear();
        }

        /// <summary>Притягує всі іскри та монети з усього лісу.</summary>
        public void CollectAll()
        {
            foreach (var pickup in active)
                if (pickup.kind <= PickupKind.Coin) pickup.attracted = true;
        }

        public void Tick(float dt)
        {
            var hero = run.hero.Position;
            bool alive = run.Outcome != Outcome.Dead;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var pickup = active[i];
                pickup.age += dt;
                var to = hero - pickup.position;
                float distance = to.magnitude;
                float reach = pickup.kind == PickupKind.Chest ? 1.1f : run.Stats.magnet;
                if (alive && distance < reach && pickup.kind != PickupKind.Chest) pickup.attracted = true;
                if (pickup.attracted && alive)
                {
                    pickup.pull = Mathf.Min(30f, pickup.pull + 45f * dt);
                    pickup.position += to.normalized * Mathf.Min(distance, pickup.pull * dt);
                }
                if (alive && distance < (pickup.kind == PickupKind.Chest ? 1.1f : 0.5f))
                {
                    active.RemoveAt(i);
                    Release(pickup);
                    Collect(pickup);
                    continue;
                }
                float pop = Mathf.Clamp01(pickup.age / 0.2f);
                pickup.transform.localScale = Vector3.one * pop;
                pickup.transform.SetPositionAndRotation(
                    pickup.position + Vector3.up * (pickup.kind == PickupKind.Chest ? 0f : 0.35f + 0.08f * Mathf.Sin(pickup.age * 4f)),
                    Quaternion.Euler(0f, pickup.kind == PickupKind.Chest ? 180f : pickup.age * 130f, 0f));
            }
        }

        void Collect(Pickup pickup)
        {
            switch (pickup.kind)
            {
                case PickupKind.Coin:
                    run.GainCoins(pickup.value);
                    run.audio.Play(Sound.Coin, 0.5f);
                    break;
                case PickupKind.Food:
                    run.hero.Heal(30f);
                    run.fx.Text(run.hero.Position, "+30", new Color(0.5f, 1f, 0.5f), 1.4f);
                    run.audio.Play(Sound.Heal);
                    break;
                case PickupKind.Star:
                    CollectAll();
                    run.fx.Ring(run.hero.Position, 0.5f, 14f, 0.7f, new Color(1.4f, 1.6f, 2.4f, 1f));
                    run.audio.Play(Sound.LevelUp, 0.7f, 1.3f);
                    break;
                case PickupKind.Chest:
                    run.GainChest();
                    run.GainCoins(10);
                    run.fx.Burst(pickup.position + Vector3.up * 0.5f, new Color(2.2f, 1.6f, 0.4f), 40, 1.2f);
                    run.audio.Play(Sound.Chest);
                    break;
                default:
                    run.GainXp(pickup.value);
                    run.audio.Play(Sound.Spark, 0.28f, 0.9f + 0.5f * run.Xp / run.XpNeeded, 0.04f);
                    break;
            }
        }

        void Release(Pickup pickup)
        {
            if (pickup.kind <= PickupKind.SparkLarge) sparks--;
            pickup.transform.gameObject.SetActive(false);
            pools[pickup.kind].Push(pickup);
        }

        GameObject Prefab(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Coin: return run.art.coin;
                case PickupKind.Food: return run.art.food;
                case PickupKind.Star: return run.art.star;
                case PickupKind.Chest: return run.art.chest;
                default: return run.art.sparks[(int)kind];
            }
        }
    }
}
