using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>
    /// Заблукалі люди. Час від часу хтось кличе з темряви: підійди, і він піде слідом.
    /// У світлі вогнища чи ліхтаря він урятований, а потім чекатиме в шинку.
    /// </summary>
    public sealed class Strays
    {
        const float Patience = 80f;
        const float NoticeRadius = 2.8f;
        const float LoseRadius = 9f;

        readonly Run run;
        Rig rig;
        float nextAt = 38f, left, walk, call;
        bool following;
        int kind;

        /// <summary>Де зараз людина, якій потрібна допомога.</summary>
        public Vector3? Position { get; private set; }
        public bool IsFollowing => Position.HasValue && following;

        public Strays(Run run)
        {
            this.run = run;
            kind = run.random.Next(run.art.villagers.Length);
        }

        public void Tick(float dt)
        {
            if (!run.rules.HasStory || run.Outcome != Outcome.None) return;
            if (!Position.HasValue)
            {
                if (run.Time >= nextAt && !run.director.FinalBattle && run.enemies.Boss == null) Appear();
                return;
            }

            var hero = run.hero.Position;
            var to = hero - Position.Value;
            float distance = to.magnitude;
            if (!following && distance < NoticeRadius)
            {
                following = true;
                run.audio.Play(Sound.Talk, 0.6f, 1.2f);
                run.fx.Text(Position.Value + Vector3.up * 0.8f, L.T("Я з тобою!"), UiKit.Cream, 1.1f);
            }
            else if (following && distance > LoseRadius) following = false;

            float pace = 0f;
            if (following && distance > 1.5f)
            {
                pace = Mathf.Min(1f, distance - 1.2f);
                Position = run.world.Resolve(Position.Value + to / distance * (5.4f * pace * dt), 0.35f);
            }
            walk += dt * (3f + 9f * pace);
            rig.Walk(walk, pace);
            // Кличе: махає рукою.
            if (!following)
            {
                rig.Turn("ArmR", -150f + 22f * Mathf.Sin(walk * 3.4f));
                call -= dt;
                if (call <= 0f)
                {
                    call = 1.5f;
                    run.fx.Ring(Position.Value, 0.4f, NoticeRadius, 1.1f, new Color(0.6f, 1.5f, 1.8f, 0.8f));
                }
            }
            rig.root.SetPositionAndRotation(Position.Value, Quaternion.LookRotation(distance > 0.1f ? to : Vector3.back));

            if (following && run.beacons.InLight(Position.Value)) { Save(); return; }
            if (following) return;
            left -= dt;
            if (left > 0f) return;
            run.fx.Burst(Position.Value + Vector3.up * 0.8f, new Color(0.35f, 0.35f, 0.5f), 16);
            run.Announce("Крик стих", "Когось цієї ночі не дочекаються");
            Remove();
        }

        void Appear()
        {
            for (int i = 0; i < 24; i++)
            {
                var point = run.OnCircle(run.hero.Position, run.Range(15f, 23f));
                if (point.magnitude > World.Radius - 4f || !run.world.IsFree(point, 0.6f) || run.beacons.InLight(point) || run.world.HazardAt(point) != HazardKind.None) continue;
                kind = (kind + 1) % run.art.villagers.Length;
                rig = new Rig(run.art.villagers[kind], run.root);
                // Шар героя: крізь дерева видно теплий силует.
                foreach (var part in rig.go.GetComponentsInChildren<Transform>()) part.gameObject.layer = LayerMask.NameToLayer("Hero");
                Position = point;
                following = false;
                left = Patience;
                run.audio.Play(Sound.Talk, 0.8f, 1.5f);
                run.Announce("Хтось кличе на допомогу", "Знайди його й проведи до світла");
                return;
            }
            nextAt = run.Time + 3f;
        }

        void Save()
        {
            run.Rescued++;
            var at = Position.Value;
            run.fx.Ring(at, 0.3f, 4f, 0.6f, new Color(2f, 1.7f, 0.9f, 1f));
            run.fx.Burst(at + Vector3.up, new Color(2f, 1.6f, 0.7f), 30);
            run.audio.Play(Sound.Heal);
            run.pickups.Drop(PickupKind.Food, at + Vector3.right * 0.6f, 0);
            for (int i = 0; i < 8; i++) run.pickups.Drop(PickupKind.Coin, at + run.OnCircle(Vector3.zero, 1.2f), 3);
            run.Announce("Врятовано!", "Він чекатиме на тебе в шинку");
            Remove();
        }

        /// <summary>Крізь браму людина йде разом із героєм, а якщо не встигла — лишається.</summary>
        public void OnCrossing()
        {
            if (!Position.HasValue) return;
            if (following) Position = new Vector3(-1f, 0f, -3f);
            else Remove();
        }

        void Remove()
        {
            Object.Destroy(rig.go);
            rig = null;
            Position = null;
            following = false;
            nextAt = run.Time + run.Range(55f, 80f);
        }
    }
}
