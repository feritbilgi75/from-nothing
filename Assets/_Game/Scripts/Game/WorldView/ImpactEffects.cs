using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Single pooled particle system emitting chips/dust at impact points (no per-hit allocations).</summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        private ParticleSystem _ps;
        public Material ParticleMaterial;

        private void Awake()
        {
            var go = new GameObject("ImpactParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            main.gravityModifier = 1.6f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = _ps.emission;
            emission.enabled = false;
            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.15f;
            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var size = _ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (ParticleMaterial != null) renderer.sharedMaterial = ParticleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Emit(Vector3 position, Vector3 normal, FeatureKind kind)
        {
            Color a, b; int count;
            switch (kind)
            {
                case FeatureKind.Tree: a = new Color(0.60f, 0.43f, 0.29f); b = new Color(0.82f, 0.66f, 0.45f); count = 10; break;
                case FeatureKind.Rock: a = new Color(0.55f, 0.55f, 0.52f); b = new Color(0.75f, 0.74f, 0.7f); count = 12; break;
                default: a = new Color(0.45f, 0.62f, 0.33f); b = new Color(0.66f, 0.78f, 0.42f); count = 6; break;
            }
            var ep = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,
            };
            for (int i = 0; i < count; i++)
            {
                ep.startColor = Color.Lerp(a, b, Random.value);
                Vector3 dir = (normal + Random.insideUnitSphere * 0.8f + Vector3.up * 0.6f).normalized;
                ep.velocity = dir * Random.Range(1.5f, 4f);
                ep.rotation3D = Random.insideUnitSphere * 180f;
                _ps.Emit(ep, 1);
            }
        }
    }
}
