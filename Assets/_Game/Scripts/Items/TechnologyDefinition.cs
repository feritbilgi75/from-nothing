using System;
using UnityEngine;

namespace FromNothing.Items
{
    /// <summary>What the players must demonstrably achieve to unlock a technology. No XP.</summary>
    public enum MilestoneKind
    {
        None,
        /// <summary>Obtain (gather, craft or produce) at least N of an item in total.</summary>
        ObtainItem,
        /// <summary>Have at least N of a buildable placed at once.</summary>
        PlaceBuildable,
        /// <summary>Machines must produce N of an item (automation, not hand crafting).</summary>
        MachineProduce,
        /// <summary>Generate at least N kW at once on mechanical networks.</summary>
        MechanicalPower,
        /// <summary>Generate at least N kW at once on electrical networks.</summary>
        ElectricalPower,
        /// <summary>Move N items on conveyors.</summary>
        TransportItems,
        /// <summary>Operate a configured logic controller that has switched N times.</summary>
        LogicSwitches,
    }

    [Serializable]
    public struct Milestone
    {
        public MilestoneKind Kind;
        public string TargetId;
        [Min(0)] public float Amount;
        public string Description;
    }

    [CreateAssetMenu(menuName = "From Nothing/Technology", fileName = "Tech_")]
    public sealed class TechnologyDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [Range(1, 8)] public int Age = 1;
        [TextArea(3, 10)] public string Description;
        [TextArea(3, 10)] public string EngineeringNotes;
        public string[] Prerequisites = Array.Empty<string>();
        public Milestone[] Milestones = Array.Empty<Milestone>();
    }
}
