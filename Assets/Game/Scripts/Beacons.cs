using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>Придорожні ліхтарі: постій поруч, щоб засвітити. Світло лікує й сповільнює нечисть.</summary>
    public sealed class Beacons
    {
        public const float ActivationRadius = 2.6f;
        public const float SafeRadius = 5.5f;
        const float ActivationTime = 2.2f;

        public sealed class Beacon
        {
            public Vector3 position;
            public float progress;
            public bool lit;
            public Light light;
            public GameObject flame;
            public Transform fill;
            public GameObject zone;
        }

        readonly Run run;
        readonly List<Beacon> all = new List<Beacon>();
        readonly Light campfire;
        readonly Transform root;
        float emberTimer, slowTimer;

        public IReadOnlyList<Beacon> All => all;
        public int LitCount { get; private set; }

        public Beacons(Run run)
        {
            this.run = run;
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
                if (beacon.lit && (beacon.position - position).sqrMagnitude < SafeRadius * SafeRadius) return true;
            return false;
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
                if (beacon.lit)
                {
                    beacon.light.intensity = 22f * (1f + 0.08f * Mathf.Sin(time * 8f + beacon.position.x));
                    if (ember && run.Chance(0.4f)) run.fx.Embers(beacon.position + Vector3.up * 2.1f, new Color(2.2f, 1.4f, 0.5f), 1, 0.2f);
                    if (slow)
                        foreach (var enemy in run.enemies.Query(beacon.position, SafeRadius)) enemy.slowTime = Mathf.Max(enemy.slowTime, 0.4f);
                    continue;
                }
                bool near = run.Outcome == Outcome.None && Vector3.Distance(run.hero.Position, beacon.position) < ActivationRadius;
                beacon.progress = Mathf.Clamp01(beacon.progress + (near ? dt / ActivationTime : -dt / 4f));
                beacon.fill.localScale = Vector3.one * (ActivationRadius * beacon.progress);
                if (beacon.progress >= 1f) Ignite(beacon);
            }
        }

        void Ignite(Beacon beacon)
        {
            beacon.lit = true;
            beacon.light.enabled = true;
            beacon.flame.SetActive(true);
            beacon.zone.SetActive(false);
            beacon.fill.localScale = Vector3.one * SafeRadius;
            LitCount++;
            run.TotalLit++;
            run.audio.Play(Sound.Beacon);
            run.fx.Ring(beacon.position, 0.5f, 8f, 0.8f, new Color(2.2f, 1.5f, 0.6f, 1f));
            run.fx.Burst(beacon.position + Vector3.up * 2f, new Color(2.2f, 1.4f, 0.5f), 40);
            run.hero.Heal(25f);
            run.enemies.HurtAround(beacon.position, 7f, 30f, 12f);
            for (int i = 0; i < 6; i++) run.pickups.Drop(PickupKind.Coin, beacon.position + run.OnCircle(Vector3.zero, 1.6f), 2);
            if (LitCount == all.Count)
            {
                run.pickups.Drop(PickupKind.Chest, beacon.position + Vector3.back * 1.8f, 0);
                run.Announce("Усі ліхтарі горять!", "Скриня чекає на тебе");
            }
            else run.Announce(L.F("Ліхтар засвічено: {0} з {1}", LitCount, all.Count), "Його світло сповільнює нечисть і знімає чари");
        }
    }
}
