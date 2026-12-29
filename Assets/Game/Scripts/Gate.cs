using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>
    /// Мандрівна брама: спить, доки не засвітити досить ліхтарів або не здолати боса,
    /// а тоді веде в інший світ.
    /// </summary>
    public sealed class Gate
    {
        const float EnterRadius = 1.5f;
        const float EnterTime = 0.9f;

        public static readonly Color[] Colors =
        {
            new Color(0.45f, 1.5f, 0.6f), new Color(0.9f, 1.5f, 0.25f), new Color(0.5f, 1.25f, 2.2f), new Color(2.3f, 0.75f, 0.2f)
        };

        readonly Run run;
        readonly GameObject go;
        readonly Transform swirl, inner;
        readonly Light light;
        readonly Color color;
        float progress, spin, open, ember;
        bool bossFell;

        public Vector3 Position { get; }
        public BiomeId Destination { get; }
        public bool IsOpen { get; private set; }
        /// <summary>Кожна наступна брама цієї ночі вимагає на ліхтар більше.</summary>
        public int Need { get; }
        bool IsReady => bossFell || run.beacons.LitCount >= Need;
        /// <summary>Усе готово, та живий бос не пускає.</summary>
        public bool IsHeld => run.enemies.Boss != null && (IsOpen || IsReady);
        /// <summary>Бос тримає браму зачиненою, а остання битва — назавжди.</summary>
        public bool IsUsable => IsOpen && run.enemies.Boss == null && !run.director.FinalBattle && run.Outcome == Outcome.None;

        public Gate(Run run, Vector3 position, BiomeId destination)
        {
            this.run = run;
            Position = position;
            Destination = destination;
            Need = Mathf.Min(run.beacons.All.Count, run.rules.gateLanterns + run.Crossings);
            color = Colors[(int)destination];
            go = Object.Instantiate(run.art.gate, position, Quaternion.LookRotation(new Vector3(-position.x * 0.35f, 0f, -Mathf.Abs(position.z) - 6f)), run.root);
            swirl = go.transform.Find("Swirl");
            inner = go.transform.Find("Swirl Inner");
            light = go.GetComponentInChildren<Light>(true);
            light.color = new Color(color.r, color.g, color.b) / color.maxColorComponent;
            Paint(swirl, 0.55f);
            Paint(inner, 0.8f);
            Refresh();
        }

        public void Destroy() => Object.Destroy(go);

        public void OnBossKilled() => bossFell = true;

        public void Tick(float dt)
        {
            if (!IsOpen && IsReady && run.enemies.Boss == null && !run.director.FinalBattle && run.Outcome == Outcome.None) Open();
            open = Mathf.MoveTowards(open, IsUsable ? 1f : IsOpen ? 0.25f : 0f, dt * 1.5f);
            spin += dt * (60f + 240f * progress);
            Refresh();
            if (!IsOpen) return;

            ember -= dt;
            if (ember <= 0f)
            {
                ember = 0.1f;
                run.fx.Embers(Position + Vector3.up * 1.2f, color, 1, 1f);
            }
            bool near = IsUsable && Vector3.Distance(run.hero.Position, Position) < EnterRadius;
            progress = Mathf.Clamp01(progress + (near ? dt / EnterTime : -dt * 2f));
            if (progress >= 1f) run.EnterWorld(Destination);
        }

        void Open()
        {
            IsOpen = true;
            run.audio.Play(Sound.Portal, 0.8f);
            run.fx.Ring(Position, 0.5f, 9f, 0.9f, color);
            run.fx.Burst(Position + Vector3.up * 1.4f, color, 50, 1.2f);
            run.Announce("Брама відчинилась", Biomes.Of(Destination).name);
        }

        void Refresh()
        {
            float size = open * (1f + 0.04f * Mathf.Sin(spin * 0.05f));
            swirl.localScale = Vector3.one * (1.25f * size);
            inner.localScale = Vector3.one * (0.85f * size);
            swirl.localRotation = Quaternion.Euler(0f, 0f, spin);
            inner.localRotation = Quaternion.Euler(0f, 0f, -spin * 1.7f);
            light.enabled = open > 0.01f;
            light.intensity = 26f * open;
        }

        void Paint(Transform part, float alpha)
        {
            var block = new MaterialPropertyBlock();
            var tint = color;
            tint.a = alpha;
            block.SetColor("_Color", tint);
            part.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }
    }
}
