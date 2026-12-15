using System;
using FromNothing.Items;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Gameplay
{
    public enum NodeInteraction { Pickup, Hit }

    [CreateAssetMenu(menuName = "From Nothing/Resource Node", fileName = "Node_")]
    public sealed class ResourceNodeDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public FeatureKind Kind;
        [Tooltip("Species / sub-type this rule applies to (-1 = any).")]
        public int Species = -1;
        [Tooltip("Consume one of the held item on success (e.g. feed used to tame an animal).")]
        public bool ConsumeHeldItem;
        public NodeInteraction Interaction = NodeInteraction.Hit;
        [Tooltip("Verb shown in the interaction prompt (Chop, Mine, Pick up, Harvest).")]
        public string Verb = "Gather";
        [Min(1)] public float MaxHealth = 100f;
        [Tooltip("Tool tag required for full damage (empty = hands are enough).")]
        public string RequiredToolTag;
        [Tooltip("Damage dealt without the required tool (0 = impossible without tool).")]
        [Min(0)] public float HandDamage;
        [Tooltip("Yield granted on every successful hit.")]
        public ItemAmount[] PerHitYield = Array.Empty<ItemAmount>();
        [Tooltip("Yield granted when the node is depleted.")]
        public ItemAmount[] DepletionYield = Array.Empty<ItemAmount>();
        [Tooltip("Seconds of world time until a depleted node regrows. 0 = never.")]
        [Min(0)] public float RespawnSeconds;
        [Tooltip("Keep the model visible after depletion (e.g. a berry bush without berries).")]
        public bool KeepVisibleWhenDepleted;
        [Min(0)] public int ToolWearPerHit = 1;
        [Tooltip("Optional second way to take the node (e.g. hunt a tameable animal): tool tag that deals tool damage and yields HuntYield on depletion.")]
        public string HuntToolTag;
        public ItemAmount[] HuntYield = Array.Empty<ItemAmount>();
        public bool CanHunt => !string.IsNullOrEmpty(HuntToolTag);

        [Header("Handbook (presentation only)")]
        [Tooltip("Rendered from the gameplay model by the content build.")]
        public Sprite Illustration;
        [Tooltip("How to recognise this node in the world (shape first, not colour).")]
        [TextArea] public string Recognise;
    }
}
