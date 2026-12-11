using System.Collections.Generic;
using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Visual + collider for one placed entity. Holds no gameplay state.</summary>
    public sealed class EntityView : MonoBehaviour
    {
        public Entity Entity;
        public Transform Rotor;
        public Transform Crop;
        public Renderer StatusLight;
        public Vector3 RotorAxis = Vector3.forward;
        public readonly List<GameObject> BeltVisuals = new List<GameObject>();
        public readonly List<int> BeltVisualIds = new List<int>();
        private float _bob;
        private Vector3 _basePos;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _mpb;

        public void Init(Entity e)
        {
            Entity = e;
            _basePos = transform.position;
            Rotor = transform.Find("Model/Rotor") ?? transform.Find("Rotor");
            Crop = transform.Find("Crop");
            var light = transform.Find("StatusLight");
            if (light != null) StatusLight = light.GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
        }

        public static Color StatusColor(MachineStatus s)
        {
            switch (s)
            {
                case MachineStatus.Working: return new Color(0.45f, 0.85f, 0.45f);
                case MachineStatus.LowPower: return new Color(0.98f, 0.8f, 0.3f);
                case MachineStatus.Idle: case MachineStatus.MissingInputs: case MachineStatus.NoRecipe: return new Color(0.95f, 0.92f, 0.85f);
                case MachineStatus.Disabled: return new Color(0.45f, 0.5f, 0.6f);
                default: return new Color(0.92f, 0.38f, 0.33f);
            }
        }

        public void Tick(float dt)
        {
            var e = Entity;
            if (Rotor != null && e.Rpm > 0.01f && e.Status != MachineStatus.Jammed && (e.PowerFactor > 0.01f || e.Def.Mechanical == MechanicalRole.Generator || e.Def.Mechanical == MechanicalRole.Shaft || e.Def.Mechanical == MechanicalRole.Gearbox || e.Def.Electrical == ElectricalRole.Generator))
                Rotor.Rotate(RotorAxis, e.Rpm * 6f * dt, Space.Self);
            else if (Rotor != null && (e.Def.Source == GeneratorSource.Wind || e.Def.Source == GeneratorSource.WaterFlow) && e.Enabled)
                Rotor.Rotate(RotorAxis, 40f * dt * (e.EnvironmentFactor + 0.2f), Space.Self);

            if (Crop != null)
            {
                bool growing = e.Status == MachineStatus.Working || e.Status == MachineStatus.LowPower;
                float k = growing ? 0.12f + 0.88f * Mathf.Clamp01(e.Progress) : (e.Output != null && e.Output.FilledSlots() > 0 ? 1f : 0.05f);
                Crop.localScale = Vector3.Lerp(Crop.localScale, new Vector3(1f, Mathf.Max(0.02f, k), 1f), dt * 3f);
            }

            if (StatusLight != null)
            {
                _mpb.SetColor(ColorId, StatusColor(e.Status));
                StatusLight.SetPropertyBlock(_mpb);
            }

            // Subtle "working" motion for processing machines without rotating parts.
            if (e.IsMachine && Rotor == null && Crop == null && e.Def.Category != BuildCategory.Farming && e.Def.Category != BuildCategory.Animals)
            {
                _bob = e.Status == MachineStatus.Working ? _bob + dt * 9f : 0f;
                float s = e.Status == MachineStatus.Working ? 1f + Mathf.Sin(_bob) * 0.012f : 1f;
                transform.localScale = new Vector3(1f, s, 1f);
            }
        }
    }

}
