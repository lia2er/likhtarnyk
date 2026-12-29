using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>
    /// Придорожні ліхтарі: постій поруч, щоб засвітити. Світло лікує й сповільнює нечисть.
    /// Звичайної ночі вони догорають і їх гасять нетлі, а разом наповнюють сяйво світу.
    /// </summary>
    public sealed class Beacons
    {
        public const float ActivationRadius = 2.6f;
        public const float SafeRadius = 5.5f;
        const float ActivationTime = 2.2f;
        const float BurnTime = 85f;
        const float RefuelTime = 1.5f;
        /// <summary>Скільки ліхтаре-секунд треба на повне сяйво: шість вогнів упораються за 50 с.</summary>
        const float GlowWork = 300f;

        public sealed class Beacon
        {
            public Vector3 position;
            public float progress;
            /// <summary>Олія: 1 — щойно долито, 0 — згас.</summary>
            public float fuel;
            public bool lit, rewarded;
            /// <summary>Ще стільки секунд вважається, що ліхтар гасять.</summary>
            public float attacked;
            public Light light;
            public GameObject flame;
            public Transform fill;
            public GameObject zone;

            public float Radius => SafeRadius * (0.6f + 0.4f * fuel);
            public bool NeedsHelp => lit && (attacked > 0f || fuel < 0.3f);

            public void Drain(float amount)
            {
                fuel -= amount;
                attacked = 0.6f;
            }
        }

        readonly Run run;
        readonly List<Beacon> all = new List<Beacon>();
        readonly Light campfire;
        readonly Transform root;
        readonly bool burns;
        float emberTimer, slowTimer;
        bool chestGiven, warned;

        public IReadOnlyList<Beacon> All => all;
        public int LitCount { get; private set; }
        /// <summary>Сяйво світу, 0..1. Повне дає жарину, і ліхтарі тут більше не гаснуть.</summary>
        public float Glow { get; private set; }
        public bool Kindled { get; private set; }

        public Beacons(Run run)
        {
            this.run = run;
            burns = run.rules.HasStory;
            root = new GameObject("Beacons").transform;
            root.SetParent(run.root, false);
            var fire = Object.Instantiate(run.art.campfire, root);
            campfire = fire.GetComponentInChildren<Light>();
            foreach (var spot in run.world.BeaconSpots)
            {
                var go = Object.Instantiate(run.art.beacon, spot, Quaternion.LookRotation(-spot), root);
                var beacon = new Beacon
                {
                    position = spot,
                    light = go.GetComponentInChildren<Light>(true),
                    flame = go.transform.Find("Flame").gameObject,
                    fill = go.transform.Find("Fill"),
                    zone = go.transform.Find("Zone").gameObject
                };
                beacon.light.enabled = false;
                beacon.flame.SetActive(false);
                beacon.fill.localScale = Vector3.zero;
                all.Add(beacon);
            }
        }

        public void Destroy() => Object.Destroy(root.gameObject);

        /// <summary>Чи стоїть герой у світлі вогнища або засвіченого ліхтаря.</summary>
        public bool InLight(Vector3 position)
        {
            if (position.sqrMagnitude < 4.5f * 4.5f) return true;
            foreach (var beacon in all)
                if (beacon.lit && (beacon.position - position).sqrMagnitude < beacon.Radius * beacon.Radius) return true;
            return false;
        }

        /// <summary>Ліхтар, на який полетить нетля; null, якщо гасити нічого.</summary>
        public Beacon PickPrey()
        {
            if (!burns || Kindled || LitCount == 0) return null;
            int skip = run.random.Next(LitCount);
            foreach (var beacon in all)
                if (beacon.lit && skip-- == 0) return beacon;
            return null;
        }

        public void Tick(float dt)
        {
            float time = Time.time;
            campfire.intensity = 16f * (1f + 0.12f * Mathf.Sin(time * 9f) + 0.08f * Mathf.Sin(time * 21f));
            emberTimer -= dt;
            slowTimer -= dt;
            bool ember = emberTimer <= 0f;
            if (ember)
            {
                emberTimer = 0.09f;
                run.fx.Embers(Vector3.up * 0.4f, new Color(2.4f, 1.1f, 0.35f), 1, 0.35f);
            }
            bool slow = slowTimer <= 0f;
            if (slow) slowTimer = 0.25f;

            foreach (var beacon in all)
            {
                bool near = run.Outcome == Outcome.None && Vector3.Distance(run.hero.Position, beacon.position) < ActivationRadius;
                if (beacon.lit)
                {
                    Burn(beacon, near, dt);
                    if (!beacon.lit) continue;
                    // Мало олії — полум'я тремтить, і це видно здалеку.
                    float tremble = beacon.fuel < 0.3f || beacon.attacked > 0f ? 0.4f * Mathf.Sin(time * 27f) : 0.08f * Mathf.Sin(time * 8f + beacon.position.x);
                    beacon.light.intensity = 22f * (0.4f + 0.6f * beacon.fuel) * (1f + tremble);
                    beacon.fill.localScale = Vector3.one * beacon.Radius;
                    if (ember && run.Chance(0.4f)) run.fx.Embers(beacon.position + Vector3.up * 2.1f, new Color(2.2f, 1.4f, 0.5f), 1, 0.2f);
                    if (slow)
                        foreach (var enemy in run.enemies.Query(beacon.position, beacon.Radius)) enemy.slowTime = Mathf.Max(enemy.slowTime, 0.4f);
                    continue;
                }
                beacon.progress = Mathf.Clamp01(beacon.progress + (near ? dt / ActivationTime : -dt / 4f));
                beacon.fill.localScale = Vector3.one * (ActivationRadius * beacon.progress);
                if (beacon.progress >= 1f) Ignite(beacon);
            }

            if (!burns || Kindled || run.Outcome != Outcome.None || run.director.FinalBattle) return;
            Glow = Mathf.Clamp01(Glow + LitCount * dt / (GlowWork * (1f + 0.15f * run.Crossings)));
            if (Glow >= 1f) Kindle();
        }

        void Burn(Beacon beacon, bool near, float dt)
        {
            beacon.attacked -= dt;
            if (!burns || Kindled || run.Outcome != Outcome.None) return;
            beacon.fuel = near ? Mathf.Min(1f, beacon.fuel + dt / RefuelTime) : beacon.fuel - dt / BurnTime;
            if (beacon.fuel <= 0f) Extinguish(beacon);
        }

        void Extinguish(Beacon beacon)
        {
            beacon.lit = false;
            beacon.fuel = beacon.progress = beacon.attacked = 0f;
            beacon.light.enabled = false;
            beacon.flame.SetActive(false);
            beacon.zone.SetActive(true);
            LitCount--;
            run.fx.Burst(beacon.position + Vector3.up * 2f, new Color(0.35f, 0.35f, 0.5f), 18);
            run.audio.Play(Sound.Debuff, 0.6f, 0.6f, 0.3f);
            if (warned) return;
            warned = true;
            run.Announce("Ліхтар згас", "Без олії вони догорають. Підходь, щоб долити");
        }

        void Ignite(Beacon beacon)
        {
            beacon.lit = true;
            beacon.fuel = 1f;
            beacon.light.enabled = true;
            beacon.flame.SetActive(true);
            beacon.zone.SetActive(false);
            LitCount++;
            run.audio.Play(Sound.Beacon);
            run.fx.Ring(beacon.position, 0.5f, 8f, 0.8f, new Color(2.2f, 1.5f, 0.6f, 1f));
            run.fx.Burst(beacon.position + Vector3.up * 2f, new Color(2.2f, 1.4f, 0.5f), 40);
            run.enemies.HurtAround(beacon.position, 7f, 30f, 12f);
            // Монети лише за перший раз, інакше ліхтарі вигідно було б гасити.
            bool first = !beacon.rewarded;
            beacon.rewarded = true;
            run.hero.Heal(first ? 25f : 8f);
            if (first)
            {
                run.TotalLit++;
                for (int i = 0; i < 6; i++) run.pickups.Drop(PickupKind.Coin, beacon.position + run.OnCircle(Vector3.zero, 1.6f), 2);
            }
            if (LitCount == all.Count && !chestGiven)
            {
                chestGiven = true;
                run.pickups.Drop(PickupKind.Chest, beacon.position + Vector3.back * 1.8f, 0);
                run.Announce("Усі ліхтарі горять!", "Скриня чекає на тебе");
            }
            else if (first) run.Announce(L.F("Ліхтар засвічено: {0} з {1}", LitCount, all.Count),
                burns && run.TotalLit == 1 ? "Що більше вогнів горить, то швидше росте сяйво" : "Його світло сповільнює нечисть і знімає чари");
        }

        /// <summary>Сяйво повне: світ світлішає, герой отримує жарину.</summary>
        void Kindle()
        {
            Kindled = true;
            foreach (var beacon in all) if (beacon.lit) beacon.fuel = 1f;
            run.TakeEmber();
        }
    }
}
