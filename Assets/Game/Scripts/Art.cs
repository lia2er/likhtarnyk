using UnityEngine;

namespace Likhtarnyk
{
    public enum Sound
    {
        Click, Bolt, Slash, Thunder, Splash, Bell, Axe, Hit, Kill, Spark, Coin, Heal, LevelUp, Hurt,
        Dash, Beacon, Roar, Telegraph, Beam, Win, Lose, Chest, Evolve, Boom, Debuff, Freeze, Portal, Door, Talk, Spit
    }

    /// <summary>Чим вкрито один зі світів.</summary>
    [System.Serializable]
    public sealed class BiomeArt
    {
        public Mesh[] trees, rocks, stumps, bushes, grass, flowers, hazards;
        public Mesh landmark;
        public Material ground, hazard;
        public Sprite icon;
    }

    /// <summary>Посилання на всі згенеровані моделі, матеріали, іконки та звуки.</summary>
    public class Art : ScriptableObject
    {
        [Header("Матеріали")]
        public Material palette;
        public Material flash;
        public Material glowAdd;
        public Material glowAlpha;
        public Material spark;

        [Header("Персонажі (порядок як у HeroId та EnemyKind)")]
        public GameObject[] heroes;
        public GameObject[] enemies;

        [Header("Предмети")]
        public GameObject beacon;
        public GameObject campfire;
        public GameObject firefly;
        public GameObject firebird;
        public GameObject axe;
        public GameObject goldenAxe;
        public GameObject horseshoe;
        public GameObject spit;
        public GameObject orb;
        public GameObject shard;
        public GameObject fireball;
        public GameObject[] sparks;
        public GameObject coin;
        public GameObject food;
        public GameObject star;
        public GameObject chest;

        [Header("Світи (порядок як у BiomeId)")]
        public BiomeArt[] biomes;
        public GameObject gate;

        [Header("Шинок")]
        public GameObject tavern;
        public GameObject barkeep;
        public GameObject kobzar;
        public GameObject marker;
        public GameObject[] villagers;

        [Header("Плоскі фігури радіуса 1")]
        public Mesh disc;
        public Mesh ring;
        public Mesh sector;
        public Mesh crescent;
        public Mesh gem;
        [Tooltip("Смуга завдовжки 2 вперед від центру")]
        public Mesh arrow;

        [Header("Інтерфейс")]
        public Font titleFont;
        public Font bodyFont;
        [Tooltip("Для мов, літер яких немає в основному шрифті")]
        public Font titleFontExtended;
        public Font bodyFontExtended;
        public TextAsset strings;
        public Sprite panel;
        public Sprite circle;
        public Sprite glow;
        public Sprite pointer;
        public Sprite heart;
        public Sprite coinIcon;
        public Sprite skull;
        public Sprite lantern;
        public Sprite gateIcon;
        public Sprite emberIcon;
        public Sprite[] weaponIcons;
        public Sprite[] passiveIcons;
        public Sprite[] metaIcons;
        public Sprite[] debuffIcons;
        public Sprite[] mealIcons;
        [Tooltip("Портрети за порядком EnemyKind та HeroId")]
        public Sprite[] enemyPortraits;
        public Sprite[] heroPortraits;

        public Font TitleFont => L.Current.extended ? titleFontExtended : titleFont;
        public Font BodyFont => L.Current.extended ? bodyFontExtended : bodyFont;

        [Header("Звук (порядок як у Sound)")]
        public AudioClip[] sounds;
        public AudioClip musicMenu;
        [Tooltip("По темі на світ, усі однакової довжини")]
        public AudioClip[] musicWorlds;
        public AudioClip musicTavern;
        public AudioClip musicDrums;
        public AudioClip musicBoss;
        public AudioClip musicDawn;
    }
}
