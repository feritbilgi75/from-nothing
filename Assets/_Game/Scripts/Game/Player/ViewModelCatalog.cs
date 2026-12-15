using System;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Data-driven first-person presentation per item (visual only: never affects reach, damage or item state).
    /// Rotation is applied to the item prefab root; the prefab's authoring frame is +Y = handle (butt -> head),
    /// +Z = working edge (axe blade / pick point), so one profile describes how the hand holds the item.
    /// Built by ContentBuilder (Resources/FN/ViewModelCatalog).
    /// </summary>
    [CreateAssetMenu(menuName = "From Nothing/View Model Catalog", fileName = "ViewModelCatalog")]
    public sealed class ViewModelCatalog : ScriptableObject
    {
        public enum Pose { Tool, Rod, Held, Food }
        public enum Use { Chop, Mine, Cast, Eat, Place }

        [Serializable]
        public sealed class Profile
        {
            public string ItemId;
            public Pose Pose = Pose.Held;
            public Use Use = Use.Place;
            [Tooltip("Hand (grip point) position relative to the camera, metres.")]
            public Vector3 Position = new Vector3(0.26f, -0.3f, 0.45f);
            [Tooltip("y = spin about the handle axis; x / z = forward / sideways lean in camera space (degrees).")]
            public Vector3 Euler;
            [Tooltip("0 = real size; otherwise the longest dimension is scaled to this length (carried logs, oversized models).")]
            public float Length;
            [Tooltip("Grip point along the item's height (0 = bottom/butt, 1 = top/head), at the item's horizontal centre.")]
            [Range(0f, 1f)] public float Grip = 0.5f;
            public float EquipSeconds = 0.28f;
        }

        public Profile[] Profiles = Array.Empty<Profile>();
        public Profile Fallback = new Profile { Length = 0.28f };

        public Profile For(string itemId)
        {
            if (!string.IsNullOrEmpty(itemId))
                foreach (var p in Profiles) if (p.ItemId == itemId) return p;
            return Fallback;
        }
    }
}
