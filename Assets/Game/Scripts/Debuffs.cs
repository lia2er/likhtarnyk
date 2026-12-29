using System;
using UnityEngine;

namespace Likhtarnyk
{
    public enum DebuffId { Poison, Mire, Chill, Burn, Curse }

    public sealed class DebuffDef
    {
        public DebuffId id;
        string nameKey, descriptionKey;
        public string name { get => L.T(nameKey); set => nameKey = value; }
        public string description { get => L.T(descriptionKey); set => descriptionKey = value; }
        public float duration;
        public int maxStacks;
        public Color color;
    }

    /// <summary>Чари на героєві. Світло ліхтарів і вогнища швидко їх знімає.</summary>
    public sealed class Debuffs
    {
        public const float FreezeTime = 0.75f;
        const float FreezeImmunity = 4f;
        const float LightHelp = 6f;

        public static readonly DebuffDef[] All =
        {
            new DebuffDef { id = DebuffId.Poison, name = "Отрута", description = "Відбирає здоров'я, лікування вдвічі слабше", duration = 4f, maxStacks = 4, color = new Color(0.45f, 1f, 0.35f) },
            new DebuffDef { id = DebuffId.Mire, name = "Твань", description = "Ноги грузнуть: швидкість на третину менша", duration = 2.4f, maxStacks = 1, color = new Color(0.62f, 0.72f, 0.4f) },
            new DebuffDef { id = DebuffId.Chill, name = "Холод", description = "Сповільнює тебе й зброю. П'ять доторків — і ти замерз", duration = 3.6f, maxStacks = 5, color = new Color(0.55f, 0.85f, 1f) },
            new DebuffDef { id = DebuffId.Burn, name = "Опік", description = "Пече, доки не збити полум'я ривком", duration = 3.2f, maxStacks = 1, color = new Color(1f, 0.55f, 0.2f) },
            new DebuffDef { id = DebuffId.Curse, name = "Прокляття", description = "Зброя б'є на третину слабше", duration = 6f, maxStacks = 1, color = new Color(0.8f, 0.45f, 1f) }
        };

        readonly Run run;
        readonly float[] left = new float[All.Length];
        readonly int[] stacks = new int[All.Length];
        float frozen, immunity, sparkle;

        public Debuffs(Run run) => this.run = run;

        public static DebuffDef Of(DebuffId id) => All[(int)id];

        public bool Has(DebuffId id) => left[(int)id] > 0f;
        public int Stacks(DebuffId id) => Has(id) ? stacks[(int)id] : 0;
        /// <summary>Скільки ще триватиме, 0..1.</summary>
        public float Fraction(DebuffId id) => Mathf.Clamp01(left[(int)id] / Of(id).duration);
        public bool IsFrozen => frozen > 0f;

        public float SpeedFactor => (Has(DebuffId.Mire) ? 0.66f : 1f) * (1f - 0.07f * Stacks(DebuffId.Chill));
        public float AttackRate => 1f - 0.06f * Stacks(DebuffId.Chill);
        public float DamageFactor => Has(DebuffId.Curse) ? 0.67f : 1f;
        public float HealFactor => Has(DebuffId.Poison) ? 0.5f : 1f;

        public void Apply(DebuffId id, int amount = 1)
        {
            if (run.Outcome != Outcome.None || (id == DebuffId.Chill && immunity > 0f)) return;
            var def = Of(id);
            bool fresh = !Has(id);
            stacks[(int)id] = Mathf.Min(def.maxStacks, (fresh ? 0 : stacks[(int)id]) + amount);
            left[(int)id] = def.duration * run.Stats.debuffTime;
            if (fresh)
            {
                int others = 0;
                for (int i = 0; i < left.Length; i++) if (i != (int)id && left[i] > 0f) others++;
                run.fx.Text(run.hero.Position + Vector3.up * (0.6f + 0.55f * others), def.name, def.color, 1.1f);
                run.audio.Play(Sound.Debuff, 0.55f, id == DebuffId.Chill ? 1.5f : id == DebuffId.Curse ? 0.7f : 1f, 0.2f);
            }
            if (id != DebuffId.Chill || stacks[(int)id] < def.maxStacks) return;

            frozen = FreezeTime * run.Stats.debuffTime;
            immunity = FreezeImmunity;
            left[(int)id] = 0f;
            run.fx.Ring(run.hero.Position, 0.3f, 2f, 0.4f, new Color(0.8f, 1.6f, 2.4f, 1f));
            run.fx.Burst(run.hero.Position + Vector3.up * 0.8f, def.color, 24);
            run.audio.Play(Sound.Freeze, 0.8f);
            run.Rumble(0.5f);
        }

        public void Remove(DebuffId id) => left[(int)id] = 0f;

        public void Clear()
        {
            Array.Clear(left, 0, left.Length);
            frozen = 0f;
        }

        public void Tick(float dt)
        {
            bool inLight = run.beacons.InLight(run.hero.Position);
            frozen = Mathf.Max(0f, frozen - dt);
            immunity = Mathf.Max(0f, immunity - dt);

            float damage = 0f;
            float maxHp = run.Stats.maxHp;
            if (Has(DebuffId.Poison)) damage += Stacks(DebuffId.Poison) * (0.5f + 0.007f * maxHp);
            if (Has(DebuffId.Burn)) damage += 0.8f + 0.017f * maxHp;
            if (damage > 0f) run.hero.Drain(damage * dt);

            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0f) left[i] = Mathf.Max(0f, left[i] - dt * (inLight ? LightHelp : 1f));

            sparkle -= dt;
            if (sparkle > 0f) return;
            sparkle = 0.11f;
            for (int i = 0; i < left.Length; i++)
                if (left[i] > 0f) run.fx.Embers(run.hero.Position + Vector3.up * 0.4f, All[i].color, 1, 0.45f);
        }
    }
}
