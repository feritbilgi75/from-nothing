using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace FromNothing.Game
{
    /// <summary>
    /// Pooled one-shot audio with a voice limit and priority-based stealing, distance attenuation and volume buses.
    /// </summary>
    public sealed class AudioService : MonoBehaviour
    {
        [SerializeField] private int _maxVoices = 24;
        [SerializeField] private float _maxDistance = 45f;
        public SfxLibrary Library;

        public float MasterVolume { get; set; } = 1f;
        public float EffectsVolume { get; set; } = 1f;
        public float UiVolume { get; set; } = 1f;

        private readonly List<(AudioSource src, int priority)> _voices = new List<(AudioSource, int)>();
        private AudioSource _ui;

        private void Awake()
        {
            for (int i = 0; i < _maxVoices; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 2f;
                s.maxDistance = _maxDistance;
                s.dopplerLevel = 0f;
                _voices.Add((s, 0));
            }
            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.spatialBlend = 0f;
        }

        public void Play(SfxId id, Vector3 position)
        {
            var e = Library != null ? Library.Get(id) : null;
            if (e == null || e.Clips.Length == 0) return;
            var listener = Camera.main != null ? Camera.main.transform.position : position;
            if ((listener - position).sqrMagnitude > _maxDistance * _maxDistance) return;

            int slot = -1, lowest = int.MaxValue;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (!_voices[i].src.isPlaying) { slot = i; break; }
                if (_voices[i].priority < lowest) { lowest = _voices[i].priority; slot = i; }
            }
            if (slot < 0 || (_voices[slot].src.isPlaying && lowest > e.Priority)) return;

            var src = _voices[slot].src;
            src.transform.position = position;
            src.clip = e.Clips[Random.Range(0, e.Clips.Length)];
            src.volume = e.Volume * EffectsVolume * MasterVolume;
            src.pitch = Random.Range(e.PitchRange.x, e.PitchRange.y);
            src.Play();
            _voices[slot] = (src, e.Priority);
        }

        public void PlayUi(SfxId id)
        {
            var e = Library != null ? Library.Get(id) : null;
            if (e == null || e.Clips.Length == 0) return;
            _ui.pitch = Random.Range(e.PitchRange.x, e.PitchRange.y);
            _ui.PlayOneShot(e.Clips[Random.Range(0, e.Clips.Length)], e.Volume * UiVolume * MasterVolume);
        }
    }
}
