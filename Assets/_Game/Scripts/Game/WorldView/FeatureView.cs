using System;
using System.Collections;
using FromNothing.Gameplay;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Pooled visual + collision proxy for one generated, interactable feature. Holds no authoritative state:
    /// the authoritative node state lives in the host's <see cref="WorldStateStore"/>.
    /// </summary>
    public sealed class FeatureView : MonoBehaviour
    {
        public FeatureInstance Feature { get; private set; }
        public ResourceNodeDefinition Definition { get; private set; }
        public bool ShowingDepleted { get; private set; }
        public GameObject SourcePrefab { get; set; }
        public bool Busy => _anim != null;

        private Coroutine _anim;
        private Quaternion _baseRotation;
        private Vector3 _baseScale;

        public void Bind(in FeatureInstance f, ResourceNodeDefinition def, bool depletedVisual, float baseScale)
        {
            Feature = f;
            _yawInit = false;
            Definition = def;
            ShowingDepleted = depletedVisual;
            transform.SetPositionAndRotation(f.Position, Quaternion.Euler(0f, f.Yaw, 0f));
            _baseRotation = transform.rotation;
            _baseScale = Vector3.one * (f.Scale * baseScale);
            transform.localScale = _baseScale;
        }

        public void ResetVisual()
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = null;
            transform.rotation = _baseRotation;
            transform.localScale = _baseScale;
        }

        private float _walkPhase;
        private float _yaw;
        private bool _yawInit;

        /// <summary>
        /// Wild animals: follow <see cref="AnimalMotion"/> (the same deterministic path the host uses for reach checks),
        /// snapped to the terrain, turning smoothly, with a walking bob and an occasional grazing dip while standing.
        /// </summary>
        public void TickAnimal(double worldTime, IWorldGenerator gen, float dt)
        {
            if (_anim != null || ShowingDepleted || gen == null) return;
            var pose = AnimalMotion.Evaluate(Feature, worldTime, gen);
            float ground = gen.SurfaceHeight(pose.Position.x, pose.Position.z);
            if (!_yawInit) { _yaw = pose.Yaw; _yawInit = true; }
            _yaw = Mathf.MoveTowardsAngle(_yaw, pose.Yaw, 140f * dt);
            float bob = 0f, pitch = 0f;
            if (pose.Walking)
            {
                _walkPhase += dt * (6f + pose.Speed * 4f);
                bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.05f * Feature.Scale;
                pitch = Mathf.Sin(_walkPhase * 2f) * 2f;
            }
            else
            {
                // Graze: lower the front now and then.
                float g = Mathf.Sin((float)(worldTime * 0.6) + Feature.Id % 97);
                pitch = g > 0.55f ? (g - 0.55f) * 22f : 0f;
            }
            transform.position = new Vector3(pose.Position.x, ground + bob, pose.Position.z);
            _baseRotation = Quaternion.Euler(0f, _yaw, 0f);
            transform.rotation = _baseRotation * Quaternion.Euler(pitch, 0f, 0f);
        }

        /// <summary>Small wobble used as hit feedback.</summary>
        public void PlayHit(Vector3 fromDirection)
        {
            if (_anim != null || !gameObject.activeInHierarchy) return;
            _anim = StartCoroutine(Wobble(fromDirection));
        }

        private IEnumerator Wobble(Vector3 from)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, from.sqrMagnitude > 0.001f ? from.normalized : Vector3.forward);
            float amp = Feature.Kind == FeatureKind.Tree ? 2.5f : 4f;
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float a = Mathf.Sin(t * 40f) * amp * (1f - t / 0.35f);
                transform.rotation = Quaternion.AngleAxis(a, axis) * _baseRotation;
                yield return null;
            }
            transform.rotation = _baseRotation;
            _anim = null;
        }

        /// <summary>Tree falls away from the player, then sinks; calls back when finished.</summary>
        public void PlayFall(Vector3 awayDirection, Action onFinished)
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(Fall(awayDirection, onFinished));
        }

        private IEnumerator Fall(Vector3 away, Action onFinished)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = transform.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, away.normalized);
            float duration = 1.7f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                float angle = 88f * k * k * k; // accelerating fall
                transform.rotation = Quaternion.AngleAxis(angle, axis) * _baseRotation;
                yield return null;
            }
            transform.rotation = Quaternion.AngleAxis(88f, axis) * _baseRotation;
            yield return new WaitForSeconds(0.6f);
            Vector3 start = transform.position;
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                float k = t / 1.2f;
                transform.position = start + Vector3.down * (k * 1.5f);
                transform.localScale = _baseScale * (1f - k * 0.6f);
                yield return null;
            }
            _anim = null;
            onFinished?.Invoke();
        }

        /// <summary>Picked-up items shrink into the player's hands.</summary>
        public void PlayCollect(Vector3 towards, Action onFinished)
        {
            if (_anim != null) StopCoroutine(_anim);
            _anim = StartCoroutine(Collect(towards, onFinished));
        }

        private IEnumerator Collect(Vector3 towards, Action onFinished)
        {
            Vector3 start = transform.position;
            for (float t = 0; t < 0.22f; t += Time.deltaTime)
            {
                float k = t / 0.22f;
                transform.position = Vector3.Lerp(start, towards, k * k);
                transform.localScale = _baseScale * (1f - k);
                yield return null;
            }
            _anim = null;
            onFinished?.Invoke();
        }
    }
}
