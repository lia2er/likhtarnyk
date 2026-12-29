using System.Collections.Generic;
using UnityEngine;

namespace Likhtarnyk
{
    /// <summary>
    /// Екземпляр моделі з процедурною анімацією. Частини шукаються за назвами:
    /// Body, Head, LegL, LegR, LegL2, LegR2, ArmL, ArmR, WingL, WingR, LidL, LidR, Tail.
    /// </summary>
    public sealed class Rig
    {
        public readonly GameObject go;
        public readonly Transform root;
        public readonly Transform visual;
        readonly Renderer[] renderers;
        readonly Material[] materials;
        readonly Dictionary<string, (Transform part, Quaternion rest)> parts = new Dictionary<string, (Transform, Quaternion)>();
        readonly Vector3 restPosition;
        Material current;

        public Rig(GameObject prefab, Transform parent)
        {
            go = Object.Instantiate(prefab, parent);
            root = go.transform;
            visual = root.Find("Visual");
            restPosition = visual.localPosition;
            renderers = go.GetComponentsInChildren<Renderer>(true);
            materials = new Material[renderers.Length];
            for (int i = 0; i < renderers.Length; i++) materials[i] = renderers[i].sharedMaterial;
            foreach (Transform child in visual) parts[child.name] = (child, child.localRotation);
        }

        public Transform Part(string name) => parts.TryGetValue(name, out var entry) ? entry.part : null;

        /// <summary>Повертає частину відносно початкового положення.</summary>
        public void Turn(string name, float x, float y = 0f, float z = 0f)
        {
            if (parts.TryGetValue(name, out var entry)) entry.part.localRotation = entry.rest * Quaternion.Euler(x, y, z);
        }

        /// <summary>Тимчасово замінює матеріал (спалах від удару). null повертає звичайний.</summary>
        public void SetMaterial(Material material)
        {
            if (current == material) return;
            current = material;
            for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = material ? material : materials[i];
        }

        public void SetVisible(bool visible)
        {
            foreach (var renderer in renderers) renderer.enabled = visible;
        }

        /// <summary>Хода: ноги, руки, підстрибування.</summary>
        public void Walk(float phase, float amount)
        {
            float swing = Mathf.Sin(phase) * 38f * amount;
            Turn("LegL", swing);
            Turn("LegR", -swing);
            Turn("LegL2", -swing);
            Turn("LegR2", swing);
            Turn("ArmL", -swing * 0.7f);
            visual.localPosition = restPosition + Vector3.up * (Mathf.Abs(Mathf.Cos(phase)) * 0.09f * amount);
            visual.localRotation = Quaternion.Euler(4f * amount, 0f, Mathf.Sin(phase) * 4f * amount);
        }

        /// <summary>Політ чи ковзання: плавне погойдування.</summary>
        public void Hover(float phase, float height, float tilt)
        {
            visual.localPosition = restPosition + Vector3.up * (Mathf.Sin(phase) * height);
            visual.localRotation = Quaternion.Euler(tilt, 0f, Mathf.Sin(phase * 0.7f) * tilt * 0.6f);
        }

        public void Flap(float phase)
        {
            float angle = Mathf.Sin(phase) * 48f;
            Turn("WingL", 0f, 0f, -angle);
            Turn("WingR", 0f, 0f, angle);
        }
    }
}
