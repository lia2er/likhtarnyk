using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>Режисер ночі: хто, коли й скільки приходить, і чи досягнуто мети.</summary>
    public sealed class Director
    {
        const int EndlessCrowd = 270;

        // У розкладі названо істот Темного лісу; в інших світах їх заступають місцеві (див. Localize).
        static readonly NightEvent[] Standard =
        {
            new NightEvent(55, NightEventKind.Flock, EnemyKind.Bat, 14),
            new NightEvent(80, NightEventKind.Elite, EnemyKind.Shadow),
            new NightEvent(115, NightEventKind.Encircle, EnemyKind.Shadow, 22),
            new NightEvent(150, NightEventKind.Boss, EnemyKind.WolfKing),
            new NightEvent(200, NightEventKind.Elite, EnemyKind.Upyr),
            new NightEvent(225, NightEventKind.Flock, EnemyKind.Bat, 26),
            new NightEvent(262, NightEventKind.Encircle, EnemyKind.Upyr, 16),
            new NightEvent(300, NightEventKind.Boss, EnemyKind.Mara),
            new NightEvent(345, NightEventKind.Elite, EnemyKind.Wolf),
            new NightEvent(372, NightEventKind.Flock, EnemyKind.Bat, 40),
            new NightEvent(405, NightEventKind.Encircle, EnemyKind.Shadow, 40),
            new NightEvent(430, NightEventKind.Elite, EnemyKind.Upyr, 2),
            new NightEvent(Defs.NightLength, NightEventKind.Boss, EnemyKind.Viy)
        };

        readonly Run run;
        readonly NightEvent[] events;
        int nextEvent;
        float spawnTimer = 1.2f;
        float nextEndlessEvent = Defs.NightLength + 45f, nextEndlessBoss = Defs.NightLength + 120f;
        int endlessBosses;
        float nextMoths = 28f;
        bool mothsSeen;
        bool greeted;

        /// <summary>Бій із Вієм наприкінці звичайної ночі: годинник стоїть.</summary>
        public bool FinalBattle { get; private set; }
        public Mood Mood => run.Outcome == Outcome.Won ? (run.SunComes ? Mood.Dawn : Mood.Cockcrow) : run.enemies.Boss != null ? Mood.Boss : Mood.Night;

        /// <summary>Хвилини понад звичайну ніч (лише безкінечний режим).</summary>
        float Overtime => Mathf.Max(0f, run.NightTime - Defs.NightLength) / 60f;
        public float SpeedScale => 1f + Mathf.Min(0.4f, Overtime * 0.015f);
        public float XpScale => 1f + Overtime * 0.35f;

        public Director(Run run)
        {
            this.run = run;
            events = run.rules.events ?? Standard;
        }

        public void Tick(float dt)
        {
            if (!greeted)
            {
                greeted = true;
                Greet();
            }
            CheckGoal();
            if (run.Outcome != Outcome.None) return;

            while (nextEvent < events.Length && run.NightTime >= events[nextEvent].time) Trigger(Localize(events[nextEvent++]));
            if (run.rules.IsEndless) TickEndless();
            if (run.rules.HasStory) TickMoths();

            spawnTimer -= dt;
            if (spawnTimer > 0f) return;
            spawnTimer = 0.5f;
            int missing = TargetCount(run.NightTime) - run.enemies.Alive.Count;
            float batch = (1f + run.NightTime / 60f * 1.1f) * Mathf.Max(1f, run.rules.enemyCount);
            int count = Mathf.Min(missing, Mathf.FloorToInt(Mathf.Min(batch, 26f)));
            for (int i = 0; i < count; i++) run.enemies.Spawn(PickKind(run.NightTime), run.enemies.SpawnPoint());
        }

        void Greet()
        {
            if (run.rules.IsEndless) run.Announce("Безкінечна ніч", "Півні не заспівають. Скільки протримаєшся?");
            else if (run.rules.challenge != null) run.Announce(run.rules.challenge.name, run.rules.challenge.goalText);
            else run.Announce("Засвіти ліхтарі", "Повне сяйво підніме жарину з-під землі");
        }

        // ---------- Мета ----------

        void CheckGoal()
        {
            var rules = run.rules;
            if (IsGoalReached()) run.Finish(Outcome.Won);
            else if (rules.timeLimit > 0f && run.Time >= rules.timeLimit) run.FailByTime();
        }

        bool IsGoalReached()
        {
            switch (run.rules.goal)
            {
                case Goal.Survive: return run.Time >= run.rules.goalValue;
                case Goal.Bosses: return run.BossesKilled >= run.rules.goalValue;
                case Goal.Lanterns: return run.beacons.LitCount >= run.rules.goalValue;
                case Goal.Kills: return run.Kills >= run.rules.goalValue;
                case Goal.Coins: return run.Coins >= run.rules.goalValue;
                case Goal.Worlds: return run.WorldsSeen >= run.rules.goalValue;
                default: return false; // Dawn завершує смерть Вія, Endless не завершує ніщо
            }
        }

        /// <summary>Годинник угорі екрана: лишилося або минуло.</summary>
        public string ClockText
        {
            get
            {
                if (run.Outcome == Outcome.Won) return L.T(run.rules.goal != Goal.Dawn ? "Виконано!" : run.SunComes ? "Світанок" : "Треті півні");
                if (FinalBattle) return L.T("Остання мить");
                switch (run.rules.goal)
                {
                    case Goal.Dawn: return UiKit.Clock((Defs.NightLength - run.NightTime) / run.rules.pace);
                    case Goal.Survive: return UiKit.Clock(run.rules.goalValue - run.Time);
                    default: return UiKit.Clock(run.rules.timeLimit > 0f ? run.rules.timeLimit - run.Time : run.Time);
                }
            }
        }

        public string GoalText
        {
            get
            {
                if (run.Outcome == Outcome.Won) return "";
                if (FinalBattle) return L.T("здолай Вія");
                int need = Mathf.RoundToInt(run.rules.goalValue);
                switch (run.rules.goal)
                {
                    case Goal.Dawn: return L.T(run.SunComes ? "до світанку" : "до третіх півнів");
                    case Goal.Survive: return L.T("протримайся");
                    case Goal.Bosses: return L.F("боси: {0} з {1}", run.BossesKilled, need);
                    case Goal.Lanterns: return L.F("ліхтарі: {0} з {1}", run.beacons.LitCount, need);
                    case Goal.Kills: return L.F("нечисть: {0} з {1}", run.Kills, need);
                    case Goal.Worlds: return L.F("світи: {0} з {1}", run.WorldsSeen, need);
                    case Goal.Coins: return L.F("монети: {0} з {1}", run.Coins, need);
                    default: return L.T("безкінечна ніч");
                }
            }
        }

        // ---------- Поява ----------

        /// <summary>Скільки ворогів режисер намагається тримати на полі.</summary>
        int TargetCount(float time)
        {
            float t = Mathf.Clamp01(time / Defs.NightLength);
            float target = Mathf.Lerp(10f, 165f, Mathf.Pow(t, 1.1f)) + Overtime * 9f;
            if (FinalBattle) target *= 0.35f;
            else if (run.enemies.Boss != null) target *= run.rules.IsEndless && Overtime > 0f ? 0.8f : 0.55f;
            return Mathf.RoundToInt(Mathf.Min(EndlessCrowd, target * run.rules.enemyCount));
        }

        EnemyKind PickKind(float time)
        {
            if (run.rules.only != null) return run.rules.only[run.random.Next(run.rules.only.Length)];
            float total = 0f, t = Mathf.Clamp01(time / 420f);
            foreach (var rule in run.Biome.spawns)
                if (time >= rule.from) total += Mathf.Lerp(rule.early, rule.late, t);
            float roll = run.Range(0f, total);
            foreach (var rule in run.Biome.spawns)
            {
                if (time < rule.from) continue;
                roll -= Mathf.Lerp(rule.early, rule.late, t);
                if (roll <= 0f) return rule.kind;
            }
            return EnemyKind.Shadow;
        }

        /// <summary>Замінює істот стандартного розкладу на мешканців поточного світу.</summary>
        NightEvent Localize(NightEvent e)
        {
            if (run.rules.events != null || run.world.Biome == BiomeId.Forest) return e;
            var biome = run.Biome;
            if (e.enemy == EnemyKind.WolfKing) e.enemy = biome.firstBoss;
            else if (e.enemy == EnemyKind.Mara) e.enemy = biome.secondBoss;
            else if (e.kind == NightEventKind.Flock)
            {
                e.enemy = biome.swarm;
                if (biome.swarm == EnemyKind.Imp) e.count = e.count * 2 / 5; // чорти міцніші за нічниць
            }
            else if (e.kind == NightEventKind.Encircle)
            {
                e.enemy = biome.ring;
                if (Defs.Of(biome.ring).hp > 40f) e.count = e.count * 3 / 5;
            }
            else if (e.kind == NightEventKind.Elite) e.enemy = biome.brute;
            return e;
        }

        /// <summary>Після восьмої хвилини події та боси йдуть по колу, дедалі численніші.</summary>
        void TickEndless()
        {
            if (run.Time >= nextEndlessEvent)
            {
                nextEndlessEvent += 45f;
                int size = 30 + Mathf.RoundToInt(Overtime * 3f);
                int roll = run.random.Next(3);
                if (roll == 0) Trigger(Localize(new NightEvent(0, NightEventKind.Flock, EnemyKind.Bat, Mathf.Min(70, size + 10))));
                else if (roll == 1) Trigger(Localize(new NightEvent(0, NightEventKind.Encircle, run.Chance(0.5f) ? EnemyKind.Upyr : EnemyKind.Wolf, Mathf.Min(48, size))));
                else Trigger(Localize(new NightEvent(0, NightEventKind.Elite, EnemyKind.Shadow + run.random.Next(5), Mathf.Min(8, 2 + Mathf.FloorToInt(Overtime / 3f)))));
            }
            if (run.Time < nextEndlessBoss) return;
            nextEndlessBoss += 120f;
            // Спершу по одному, далі двоє й троє одразу.
            int bosses = Mathf.Min(3, 1 + endlessBosses / 3);
            var turn = new[] { run.Biome.firstBoss, run.Biome.secondBoss, EnemyKind.Viy };
            for (int i = 0; i < bosses; i++) SpawnBoss(turn[(endlessBosses + i) % turn.Length]);
            endlessBosses++;
        }

        /// <summary>Нетлі летять гасити ліхтарі. Де вже зібрано сяйво, їм нічого шукати.</summary>
        void TickMoths()
        {
            if (run.Time < nextMoths || FinalBattle) return;
            nextMoths = run.Time + Mathf.Lerp(24f, 14f, run.NightTime / Defs.NightLength);
            var prey = run.beacons.PickPrey();
            if (prey == null) return;
            int count = 2 + Mathf.Min(5, Mathf.FloorToInt(run.NightTime / 80f));
            var origin = World.ClampToGlade(run.OnCircle(prey.position, 13f), 1f);
            for (int i = 0; i < count; i++) run.enemies.Spawn(EnemyKind.Moth, origin + run.OnCircle(Vector3.zero, 1.5f)).prey = prey;
            if (mothsSeen) return;
            mothsSeen = true;
            run.Announce("Нетлі летять на світло!", "Не дай їм загасити ліхтарі");
        }

        void Trigger(NightEvent e)
        {
            switch (e.kind)
            {
                case NightEventKind.Elite:
                    for (int i = 0; i < e.count; i++) run.enemies.Spawn(e.enemy, run.enemies.SpawnPoint(), true);
                    run.Announce("Щось велике наближається", "У нього скриня");
                    break;
                case NightEventKind.Flock:
                    var origin = run.enemies.SpawnPoint();
                    for (int i = 0; i < e.count; i++) run.enemies.Spawn(e.enemy, origin + run.OnCircle(Vector3.zero, run.Range(0f, 4f)));
                    run.Announce(e.enemy == EnemyKind.Bat ? "Зграя нічниць!" : "Летить зграя!", "");
                    break;
                case NightEventKind.Encircle:
                    for (int i = 0; i < e.count; i++)
                    {
                        var offset = Quaternion.Euler(0f, i * 360f / e.count, 0f) * Vector3.forward * 12.5f;
                        run.enemies.Spawn(e.enemy, run.hero.Position + offset);
                    }
                    run.Announce("Тебе оточують!", run.rules.noDash ? "Шукай прогалину" : "Прорвися ривком");
                    break;
                default:
                    SpawnBoss(e.enemy);
                    break;
            }
        }

        void SpawnBoss(EnemyKind kind)
        {
            FinalBattle = kind == EnemyKind.Viy && run.rules.goal == Goal.Dawn;
            var toCenter = run.hero.Position.sqrMagnitude > 1f ? -run.hero.Position.normalized : Vector3.forward;
            var direction = Quaternion.Euler(0f, run.enemies.Bosses.Count * 70f, 0f) * toCenter;
            run.enemies.Spawn(kind, run.hero.Position + direction * 11f);
            run.audio.Play(Sound.Roar);
            run.camera.Shake(0.8f);
            run.Announce(Defs.Of(kind).name, BossHint(kind));
        }

        string BossHint(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.WolfKing: return "Не стій на лінії стрибка";
                case EnemyKind.Mara: return "Проскакуй між вогнями";
                case EnemyKind.Vodianyk: return "Коли стрибає — тікай з кола";
                case EnemyKind.Khuha: return "Не підпускай холод п'ять разів";
                case EnemyKind.Zmii: return "Три голови — три полум'я. Шукай щілину";
                default: return run.SunComes ? "«Кажуть, воно грає. Підніміть мені повіки...»" : "«Підніміть мені повіки...»";
            }
        }

        public void OnBossKilled(EnemyKind kind)
        {
            run.gate?.OnBossKilled();
            if (kind == EnemyKind.Viy && run.rules.goal == Goal.Dawn) run.Finish(Outcome.Won);
            else run.Announce(L.F("{0}: подолано", Defs.Of(kind).name), Farewell(kind));
        }

        /// <summary>Боси не гинуть, а відступають, тому й повертаються щоночі.</summary>
        static string Farewell(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.WolfKing: return "Глянув по-людськи й пішов у хащу";
                case EnemyKind.Mara: return "Сонце, яке вона показувала, погасло. Воно й не гріло";
                case EnemyKind.Vodianyk: return "Бурчить, пірнає й відпускає браму";
                case EnemyKind.Khuha: return "Завія стихла. Десь під кригою крапнуло";
                case EnemyKind.Zmii: return "Почув людський голос. У попелі шурхнула мала ящірка";
                default: return "Опустив повіки й пішов під землю";
            }
        }
    }
}
