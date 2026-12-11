using System;
using UnityEngine;

namespace FromNothing.Game
{
    public enum SfxId
    {
        None, ChopWood, HitRock, HitSoft, Pickup, TreeFall, ToolBreak, Craft, UiClick, UiHover, UiOpen, UiClose, Footstep, Jump, Splash, Denied, Place, Remove, TechUnlocked, Eat, Drink, FishBite,
    }

    [CreateAssetMenu(menuName = "From Nothing/Sfx Library", fileName = "SfxLibrary")]
    public sealed class SfxLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public SfxId Id;
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Range(0, 1)] public float Volume = 0.8f;
            public Vector2 PitchRange = new Vector2(0.95f, 1.05f);
            [Tooltip("Higher = more important when voices are limited.")]
            public int Priority = 128;
        }

        public Entry[] Entries = Array.Empty<Entry>();

        public Entry Get(SfxId id)
        {
            foreach (var e in Entries) if (e.Id == id) return e;
            return null;
        }
    }
}
