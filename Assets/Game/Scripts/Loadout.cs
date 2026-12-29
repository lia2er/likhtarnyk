using System;
using System.Collections.Generic;

namespace Likhtarnyk
{
    public enum OfferType { Weapon, Passive, Evolve, Gold, Heal }

    public struct Offer
    {
        public OfferType type;
        public int id;
        public int level;
    }

    /// <summary>Характеристики героя з урахуванням героя, шинку й пасивок.</summary>
    public sealed class HeroStats
    {
        public float maxHp, speed, damage, cooldown, area, magnet, regen, gold;
        /// <summary>Множник тривалості чарів.</summary>
        public float debuffTime;
        public int armor, rerolls, revives;

        public static HeroStats Compute(HeroDef hero, int[] meta, Loadout loadout, RunRules rules)
        {
            int M(MetaId id) => rules.ignoreHut ? 0 : meta[(int)id];
            int P(PassiveId id) => loadout.Passive(id);
            float Meal(MealId id, float bonus) => rules.meal == id ? bonus : 0f;
            return new HeroStats
            {
                maxHp = 100f * hero.hp * rules.heroHealth * (1f + 0.08f * M(MetaId.Health)) * (1f + 0.15f * P(PassiveId.Amulet)) * (1f + Meal(MealId.Borshch, 0.25f)),
                speed = 5.2f * hero.speed * (1f + 0.04f * M(MetaId.Speed)) * (1f + SpeedBonus(P(PassiveId.Boots))),
                damage = hero.damage * (1f + 0.06f * M(MetaId.Power)) * (1f + 0.10f * P(PassiveId.Flint)) * (1f + Meal(MealId.Honey, 0.15f)),
                cooldown = (float)Math.Pow(0.93, P(PassiveId.Hourglass)),
                area = hero.area * (1f + AreaBonus(P(PassiveId.Candle))),
                magnet = 1.9f * (1f + 0.20f * M(MetaId.Magnet)) * (1f + 0.30f * P(PassiveId.Necklace)),
                regen = rules.noHealing ? 0f : 0.4f * P(PassiveId.Viburnum) + Meal(MealId.Uzvar, 0.6f),
                gold = 1f + 0.12f * M(MetaId.Greed),
                armor = hero.armor + P(PassiveId.Embroidery),
                rerolls = 1 + M(MetaId.Reroll),
                revives = M(MetaId.Revive),
                debuffTime = (1f - 0.15f * M(MetaId.Wormwood)) * (1f + Meal(MealId.Honey, 0.25f))
            };
        }

        // Рівні понад п'ятий бувають лише в безкінечному режимі. Швидкість і площа там
        // ростуть повільніше, інакше героєм неможливо керувати.
        public static float SpeedBonus(int level) =>
            0.07f * Math.Min(level, 5) + 0.4f * (1f - (float)Math.Exp(-0.06 * Math.Max(0, level - 5)));
        public static float AreaBonus(int level) => 0.09f * Math.Min(level, 5) + 0.03f * Math.Max(0, level - 5);
    }

    /// <summary>Зброя та пасивки поточної ночі й вибір карток.</summary>
    public sealed class Loadout
    {
        readonly int[] weapons = new int[Defs.Weapons.Length];
        readonly bool[] evolved = new bool[Defs.Weapons.Length];
        readonly int[] passives = new int[Defs.Passives.Length];
        readonly int weaponSlots, passiveSlots, weaponCap, passiveCap;

        /// <summary>Порядок здобуття — для показу в інтерфейсі.</summary>
        public readonly List<WeaponId> WeaponOrder = new List<WeaponId>();
        public readonly List<PassiveId> PassiveOrder = new List<PassiveId>();

        public Loadout(RunRules rules)
        {
            weaponSlots = rules.weaponSlots;
            passiveSlots = rules.passiveSlots;
            weaponCap = rules.unlimitedLevels ? int.MaxValue : Defs.MaxWeaponLevel;
            passiveCap = rules.unlimitedLevels ? int.MaxValue : Defs.MaxPassiveLevel;
        }

        public Loadout() : this(RunRules.Night(0)) { }

        public int Weapon(WeaponId id) => weapons[(int)id];
        public int Passive(PassiveId id) => passives[(int)id];
        public bool IsEvolved(WeaponId id) => evolved[(int)id];
        public WeaponLevel Level(WeaponId id) => Defs.WeaponAt(id, Weapon(id), IsEvolved(id));
        public string NameOf(WeaponId id) => IsEvolved(id) ? Defs.Of(id).evolvedName : Defs.Of(id).name;

        public bool CanEvolve(WeaponId id) =>
            !IsEvolved(id) && Weapon(id) >= Defs.MaxWeaponLevel && Passive(Defs.Of(id).evolvesWith) > 0;

        public void AddWeapon(WeaponId id)
        {
            if (weapons[(int)id] == 0) WeaponOrder.Add(id);
            weapons[(int)id]++;
        }

        public void AddPassive(PassiveId id)
        {
            if (passives[(int)id] == 0) PassiveOrder.Add(id);
            passives[(int)id]++;
        }

        public void Evolve(WeaponId id) => evolved[(int)id] = true;

        public void Apply(Offer offer)
        {
            if (offer.type == OfferType.Weapon) AddWeapon((WeaponId)offer.id);
            else if (offer.type == OfferType.Evolve) Evolve((WeaponId)offer.id);
            else if (offer.type == OfferType.Passive) AddPassive((PassiveId)offer.id);
        }

        /// <summary>Обирає різні картки. Пробудження та вже взяті речі випадають частіше.</summary>
        public List<Offer> MakeOffers(Random random, int count)
        {
            var pool = new List<(Offer offer, float weight)>();
            foreach (var def in Defs.Weapons)
            {
                int level = Weapon(def.id);
                if (CanEvolve(def.id))
                    pool.Add((new Offer { type = OfferType.Evolve, id = (int)def.id, level = level }, 12f));
                else if (level > 0 && level < weaponCap)
                    pool.Add((new Offer { type = OfferType.Weapon, id = (int)def.id, level = level + 1 }, 2f));
                else if (level == 0 && WeaponOrder.Count < weaponSlots)
                    pool.Add((new Offer { type = OfferType.Weapon, id = (int)def.id, level = 1 }, 1f));
            }
            foreach (var def in Defs.Passives)
            {
                int level = Passive(def.id);
                if (level > 0 && level < passiveCap)
                    pool.Add((new Offer { type = OfferType.Passive, id = (int)def.id, level = level + 1 }, 1.5f));
                else if (level == 0 && PassiveOrder.Count < passiveSlots)
                    pool.Add((new Offer { type = OfferType.Passive, id = (int)def.id, level = 1 }, PairsWithOwned(def.id) ? 1.6f : 0.8f));
            }

            var result = new List<Offer>();
            while (result.Count < count && pool.Count > 0)
            {
                float total = 0f;
                foreach (var entry in pool) total += entry.weight;
                float roll = (float)random.NextDouble() * total;
                int index = 0;
                while (index < pool.Count - 1 && (roll -= pool[index].weight) > 0f) index++;
                result.Add(pool[index].offer);
                pool.RemoveAt(index);
            }
            if (result.Count < count) result.Add(new Offer { type = OfferType.Heal });
            if (result.Count < count) result.Add(new Offer { type = OfferType.Gold });
            return result;
        }

        /// <summary>Розумний вибір без участі гравця: пробудження, пари, найслабша зброя, решта.</summary>
        public int AutoPick(List<Offer> offers, Random random)
        {
            int best = 0;
            float bestValue = float.MinValue;
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                float value = (float)random.NextDouble() * 2f;
                if (offer.type == OfferType.Evolve) value += 100f;
                else if (offer.type == OfferType.Weapon) value += offer.level <= Defs.MaxWeaponLevel ? 6f : 4f;
                else if (offer.type == OfferType.Passive) value += offer.level == 1 && PairsWithOwned((PassiveId)offer.id) ? 7f : 4f;
                if (value <= bestValue) continue;
                bestValue = value;
                best = i;
            }
            return best;
        }

        bool PairsWithOwned(PassiveId id)
        {
            foreach (var weapon in WeaponOrder)
                if (Defs.Of(weapon).evolvesWith == id) return true;
            return false;
        }

        /// <summary>Короткий опис змін між рівнями зброї.</summary>
        public static string DescribeUpgrade(WeaponId id, int toLevel, bool evolved = false)
        {
            if (toLevel <= 1) return Defs.Of(id).description;
            var a = Defs.WeaponAt(id, toLevel - 1, evolved);
            var b = Defs.WeaponAt(id, toLevel, evolved);
            var parts = new List<string>();
            if (b.damage > a.damage) parts.Add(L.F("Шкода {0:0} » {1:0}", a.damage, b.damage));
            if (b.count > a.count) parts.Add(L.F("+{0} до кількості", b.count - a.count));
            if (b.area > a.area * 1.01f) parts.Add(L.F("+{0:0}% площі", (b.area / a.area - 1f) * 100f));
            if (b.cooldown < a.cooldown * 0.99f) parts.Add(L.F("На {0:0}% частіше", (a.cooldown / b.cooldown - 1f) * 100f));
            if (b.pierce > a.pierce && id == WeaponId.Fireflies) parts.Add(L.F("Пробиває ворогів: {0}", b.pierce));
            if (b.duration > a.duration * 1.01f) parts.Add(L.T("Діє довше"));
            return string.Join("\n", parts);
        }

        public static string DescribePassive(PassiveId id, int toLevel)
        {
            if (toLevel <= Defs.MaxPassiveLevel) return Defs.Of(id).description;
            if (id == PassiveId.Boots) return L.F("+{0:0.0}% швидкості", (HeroStats.SpeedBonus(toLevel) - HeroStats.SpeedBonus(toLevel - 1)) * 100f);
            if (id == PassiveId.Candle) return L.F("+{0:0}% площі ударів", (HeroStats.AreaBonus(toLevel) - HeroStats.AreaBonus(toLevel - 1)) * 100f);
            return Defs.Of(id).description;
        }
    }
}
