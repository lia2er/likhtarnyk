using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Likhtarnyk
{
    /// <summary>Усі тимчасові ефекти: фігури на землі, блискавки, частинки, цифри шкоди.</summary>
    public sealed class Fx
    {
        const int MaxNumbers = 34;
        const int MaxShapes = 40;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        sealed class Shape
        {
            public Transform transform;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Color color;
            public float age, life, fromScale, toScale, height;
            public bool telegraph;
        }

        sealed class Bolt { public LineRenderer line; public float age, life; }

        sealed class Number { public TextMesh text; public Vector3 position; public float age; public Color color; }

        readonly Art art;
        readonly Transform root;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly List<Shape> shapes = new List<Shape>();
        readonly Stack<Shape> freeShapes = new Stack<Shape>();
        readonly List<Bolt> bolts = new List<Bolt>();
        readonly Stack<Bolt> freeBolts = new Stack<Bolt>();
        readonly List<Number> numbers = new List<Number>();
        readonly Stack<Number> freeNumbers = new Stack<Number>();
        readonly ParticleSystem gems;
        readonly ParticleSystem embers;
        ParticleSystem ambient;

        public Quaternion CameraRotation = Quaternion.Euler(57f, 0f, 0f);

        public Fx(Art art, Transform parent)
        {
            this.art = art;
            root = new GameObject("Fx").transform;
            root.SetParent(parent, false);
            gems = CreateParticles("Gems", 900, 3f, 8f, 1.6f, 0.09f, 0.24f, 0.35f, 0.75f, art.gem);
            embers = CreateParticles("Embers", 600, 0.2f, 0.9f, -0.35f, 0.05f, 0.13f, 0.7f, 1.6f, art.gem);
        }

        public void Destroy() => Object.Destroy(root.gameObject);

        // ---------- Фігури ----------

        public void Ring(Vector3 position, float from, float to, float life, Color color) =>
            Add(art.ring, position, 0f, from, to, life, color, false);

        public void Disc(Vector3 position, float radius, float life, Color color) =>
            Add(art.disc, position, 0f, radius, radius, life, color, false);

        public void Cone(Vector3 position, float yaw, float radius, float life, Color color) =>
            Add(art.sector, position, yaw, radius, radius, life, color, false);

        public void Slash(Vector3 position, float yaw, float radius, float life, Color color) =>
            Add(art.crescent, position, yaw, radius * 0.75f, radius, life, color, false, 0.7f);

        /// <summary>Попередження про удар: наповнюється кольором до моменту удару.</summary>
        public void Telegraph(Mesh mesh, Vector3 position, float yaw, float radius, float life, Color color) =>
            Add(mesh, position, yaw, radius, radius, life, color, true);

        void Add(Mesh mesh, Vector3 position, float yaw, float from, float to, float life, Color color, bool telegraph, float height = 0.06f)
        {
            if (!telegraph && shapes.Count > MaxShapes) return; // попередження про удари показуємо завжди
            var shape = freeShapes.Count > 0 ? freeShapes.Pop() : NewShape();
            shape.filter.sharedMesh = mesh;
            shape.renderer.sharedMaterial = telegraph ? art.glowAlpha : art.glowAdd;
            shape.transform.SetPositionAndRotation(position + Vector3.up * height, Quaternion.Euler(0f, yaw, 0f));
            shape.color = color;
            shape.age = 0f;
            shape.life = life;
            shape.fromScale = from;
            shape.toScale = to;
            shape.telegraph = telegraph;
            shape.transform.gameObject.SetActive(true);
            shapes.Add(shape);
            UpdateShape(shape);
        }

        Shape NewShape()
        {
            var go = new GameObject("Shape");
            go.transform.SetParent(root, false);
            var shape = new Shape { transform = go.transform, filter = go.AddComponent<MeshFilter>(), renderer = go.AddComponent<MeshRenderer>() };
            shape.renderer.shadowCastingMode = ShadowCastingMode.Off;
            shape.renderer.receiveShadows = false;
            return shape;
        }

        void UpdateShape(Shape shape)
        {
            float t = shape.age / shape.life;
            float ease = 1f - (1f - t) * (1f - t);
            shape.transform.localScale = Vector3.one * Mathf.Lerp(shape.fromScale, shape.toScale, ease);
            var color = shape.color;
            color.a *= shape.telegraph ? 0.35f + 0.65f * t : 1f - t * t;
            block.SetColor(ColorId, color);
            shape.renderer.SetPropertyBlock(block);
        }

        // ---------- Блискавки ----------

        public void Lightning(Vector3 from, Vector3 to, Color color, float width = 0.28f, float life = 0.22f)
        {
            var bolt = freeBolts.Count > 0 ? freeBolts.Pop() : NewBolt();
            const int points = 9;
            bolt.line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float t = i / (points - 1f);
                var jitter = i == 0 || i == points - 1 ? Vector3.zero : Random.insideUnitSphere * 0.55f;
                bolt.line.SetPosition(i, Vector3.Lerp(from, to, t) + jitter);
            }
            bolt.line.startColor = bolt.line.endColor = Tint(color);
            bolt.line.widthMultiplier = width;
            bolt.age = 0f;
            bolt.life = life;
            bolt.line.gameObject.SetActive(true);
            bolts.Add(bolt);
        }

        Bolt NewBolt()
        {
            var line = new GameObject("Bolt").AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.sharedMaterial = art.spark;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.numCornerVertices = 1;
            return new Bolt { line = line };
        }

        // ---------- Частинки ----------

        /// <summary>Частинки й лінії зберігають колір у 8 бітах: лишаємо відтінок, а яскравість дає матеріал.</summary>
        static Color Tint(Color color)
        {
            float max = Mathf.Max(1f, color.maxColorComponent);
            return new Color(color.r / max, color.g / max, color.b / max, color.a);
        }

        public void Burst(Vector3 position, Color color, int count, float size = 1f)
        {
            color = Tint(color);
            var emit = new ParticleSystem.EmitParams { position = position, startColor = color, applyShapeToPosition = true };
            if (size != 1f) emit.startSize = Random.Range(0.12f, 0.26f) * size;
            gems.Emit(emit, count);
        }

        public void Embers(Vector3 position, Color color, int count, float spread = 0.4f)
        {
            color = Tint(color);
            for (int i = 0; i < count; i++)
            {
                var offset = Random.insideUnitSphere * spread;
                offset.y = Mathf.Abs(offset.y) * 0.5f;
                embers.Emit(new ParticleSystem.EmitParams { position = position + offset, startColor = color, applyShapeToPosition = true }, 1);
            }
        }

        /// <summary>Повітря світу; погода його стишує або здіймає вітром.</summary>
        public ParticleSystem Ambient => ambient;

        public void FollowAmbient(Vector3 position) => ambient.transform.position = position + Vector3.up * 1.5f;

        ParticleSystem CreateParticles(string name, int max, float minSpeed, float maxSpeed, float gravity,
            float minSize, float maxSize, float minLife, float maxLife, Mesh mesh)
        {
            var system = NewSystem(name, max);
            var main = system.main;
            main.loop = false;
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.gravityModifier = gravity;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = art.spark;
            return system;
        }

        /// <summary>Те, що літає в повітрі світу: світлячки, спори, сніг або іскри з попелом.</summary>
        public void SetBiome(BiomeId biome)
        {
            if (ambient) Object.Destroy(ambient.gameObject);
            bool snow = biome == BiomeId.Frost, ash = biome == BiomeId.Ashes, swamp = biome == BiomeId.Swamp;
            var system = NewSystem("Ambient", snow ? Weather.Scaled(420) : 200);
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.startSpeed = snow ? 0f : 0.15f;
            main.startSize = snow ? new ParticleSystem.MinMaxCurve(0.05f, 0.13f) : swamp ? new ParticleSystem.MinMaxCurve(0.05f, 0.14f) : new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.gravityModifier = snow ? 0.02f : ash ? -0.025f : swamp ? -0.006f : 0f;
            main.startColor = snow ? new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.85f, 1f, 0.55f), new Color(1f, 1f, 1f, 0.8f))
                : ash ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.12f, 0.9f), new Color(0.6f, 0.2f, 0.1f, 0.8f))
                : swamp ? new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.8f, 0.25f, 0.6f), new Color(0.25f, 0.6f, 0.4f, 0.6f))
                : new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f, 0.9f), new Color(0.4f, 1f, 0.45f, 0.9f));
            var emission = system.emission;
            emission.rateOverTime = snow ? Weather.Scaled(62) : ash ? 26f : swamp ? 18f : 12f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 2f, 26f);
            shape.position = Vector3.up * (snow ? 6f : 0f);
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = snow ? 0.9f : 0.6f;
            noise.frequency = 0.35f;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = art.gem;
            renderer.sharedMaterial = art.spark;
            system.Play();
            ambient = system;
        }

        public ParticleSystem NewSystem(string name, int max, Transform parent = null)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent ? parent : root, false);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f)));
            system.GetComponent<ParticleSystemRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(true);
            return system;
        }

        // ---------- Цифри шкоди ----------

        public void Damage(Vector3 position, float amount, bool big)
        {
            if (numbers.Count >= MaxNumbers || !Options.Active.numbers) return;
            Text(position, UiKit.Short(Mathf.Max(1f, amount)), big ? new Color(1f, 0.8f, 0.35f) : new Color(1f, 1f, 1f, 0.8f), big ? 1.2f : 1f);
        }

        public void Text(Vector3 position, string value, Color color, float scale)
        {
            var number = freeNumbers.Count > 0 ? freeNumbers.Pop() : NewNumber();
            number.position = position + new Vector3(Random.Range(-0.3f, 0.3f), 1.2f, 0f);
            number.age = 0f;
            number.color = color;
            number.text.text = value;
            if (number.text.font != art.TitleFont) SetFont(number.text);
            number.text.characterSize = 0.06f * scale;
            number.text.gameObject.SetActive(true);
            numbers.Add(number);
        }

        Number NewNumber()
        {
            var text = new GameObject("Number").AddComponent<TextMesh>();
            text.transform.SetParent(root, false);
            text.fontSize = 60;
            text.anchor = TextAnchor.MiddleCenter;
            var renderer = text.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            SetFont(text);
            return new Number { text = text };
        }

        void SetFont(TextMesh text)
        {
            text.font = art.TitleFont;
            text.GetComponent<MeshRenderer>().sharedMaterial = art.TitleFont.material;
        }

        public void Tick(float dt)
        {
            for (int i = shapes.Count - 1; i >= 0; i--)
            {
                var shape = shapes[i];
                shape.age += dt;
                if (shape.age < shape.life) { UpdateShape(shape); continue; }
                shape.transform.gameObject.SetActive(false);
                freeShapes.Push(shape);
                shapes.RemoveAt(i);
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var bolt = bolts[i];
                bolt.age += dt;
                if (bolt.age < bolt.life)
                {
                    var color = bolt.line.startColor;
                    color.a = 1f - bolt.age / bolt.life;
                    bolt.line.startColor = bolt.line.endColor = color;
                    continue;
                }
                bolt.line.gameObject.SetActive(false);
                freeBolts.Push(bolt);
                bolts.RemoveAt(i);
            }
            for (int i = numbers.Count - 1; i >= 0; i--)
            {
                var number = numbers[i];
                number.age += dt;
                const float life = 0.65f;
                if (number.age < life)
                {
                    float t = number.age / life;
                    number.text.transform.SetPositionAndRotation(number.position + Vector3.up * (1.1f * (1f - (1f - t) * (1f - t))), CameraRotation);
                    var color = number.color;
                    color.a *= 1f - t * t * t;
                    number.text.color = color;
                    continue;
                }
                number.text.gameObject.SetActive(false);
                freeNumbers.Push(number);
                numbers.RemoveAt(i);
            }
        }
    }
}
