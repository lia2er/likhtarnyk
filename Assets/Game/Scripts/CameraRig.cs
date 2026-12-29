using UnityEngine;

namespace Likhtarnyk
{
    public enum CameraMode { Menu, Game, Tavern }

    public sealed class CameraRig : MonoBehaviour
    {
        struct View { public Vector3 offset, look; }

        static readonly View[] Views =
        {
            new View { offset = new Vector3(0.2f, 2.5f, -6f), look = new Vector3(-1.45f, 0.72f, 0f) },
            new View { offset = new Vector3(0f, 17.5f, -11.4f), look = new Vector3(0f, 0f, 0.3f) },
            new View { offset = new Vector3(0f, 9.6f, -9.4f), look = new Vector3(0f, 0.4f, 1.1f) }
        };

        Vector3 focus;
        CameraMode mode;
        View from = Views[0], current = Views[0];
        float blend = 1f;
        float trauma;

        public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        /// <summary>Миттєво переносить камеру, наприклад після брами.</summary>
        public void Snap(Vector3 target) => focus = target;

        public void Snap(Vector3 target, CameraMode next)
        {
            focus = target;
            mode = next;
            current = from = Views[(int)next];
            blend = 1f;
            trauma = 0f;
        }

        public void Follow(Vector3 target, CameraMode next, float dt)
        {
            if (next != mode)
            {
                mode = next;
                from = current;
                blend = 0f;
            }
            focus = Vector3.Lerp(focus, target, 1f - Mathf.Exp(-7f * dt));
            blend = Mathf.MoveTowards(blend, 1f, dt * 0.85f);
            float t = Mathf.SmoothStep(0f, 1f, blend);
            var to = Views[(int)mode];
            current = new View { offset = Vector3.Lerp(from.offset, to.offset, t), look = Vector3.Lerp(from.look, to.look, t) };

            var position = focus + current.offset;
            var rotation = Quaternion.LookRotation(focus + current.look - position);

            trauma = Mathf.Max(0f, trauma - 1.9f * dt);
            float power = trauma * trauma * 0.75f * Options.Active.shake;
            float time = Time.unscaledTime * 26f;
            var shake = new Vector3(Mathf.PerlinNoise(time, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, time) - 0.5f, 0f) * (2f * power);
            transform.SetPositionAndRotation(position + rotation * shake, rotation);
        }
    }
}
