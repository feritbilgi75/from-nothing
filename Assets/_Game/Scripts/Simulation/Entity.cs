using System;
using System.Collections.Generic;
using FromNothing.Items;
using UnityEngine;

namespace FromNothing.Simulation
{
    public enum MachineStatus : byte
    {
        Idle, Working, MissingInputs, OutputBlocked, NoPower, LowPower, NoFuel, NoWater, Disabled, Jammed, NoDeposit, Depleted, NoRecipe, NeedsHeat,
    }

    [Serializable]
    public struct BeltItem
    {
        public int ItemId;
        public int Durability;
        /// <summary>0 = entry edge, 1 = exit edge of the tile.</summary>
        public float Position;
    }

    public enum LogicMetric : byte { None, StorageFill, BatteryCharge, FluidFill, ItemCount, PowerSatisfaction, MachineWorking, TimeOfDay }
    public enum LogicCompare : byte { Greater, Less }
    public enum LogicCombine : byte { Single, And, Or, Xor }
    public enum LogicAction : byte { EnableWhenTrue, DisableWhenTrue }

    /// <summary>Safe, data-only controller rule: IF (A [op B]) THEN enable/disable targets. Never executes code.</summary>
    [Serializable]
    public sealed class ControllerRule
    {
        public ulong SourceA;
        public LogicMetric MetricA;
        public LogicCompare CompareA;
        public float ThresholdA;
        public int ItemA;
        public LogicCombine Combine;
        public ulong SourceB;
        public LogicMetric MetricB;
        public LogicCompare CompareB;
        public float ThresholdB;
        public int ItemB;
        public LogicAction Action;
        public List<ulong> Targets = new List<ulong>();
    }

    /// <summary>Runtime state of one placed object. Mutable; owned exclusively by the authoritative <see cref="Factory"/>.</summary>
    public sealed class Entity
    {
        public ulong Id;
        public BuildableDefinition Def;
        public Vector3Int Origin;
        public int Rotation;
        /// <summary>Exact world position of the visual pivot (y follows terrain for ground pieces).</summary>
        public Vector3 VisualPosition;
        public readonly List<Vector3Int> Cells = new List<Vector3Int>();

        // Storage & processing
        public InventoryContainer Input;
        public InventoryContainer Output;
        public int SelectedRecipe = -1;
        public int ActiveRecipe = -1;
        public float Progress;
        public MachineStatus Status;
        public bool Enabled = true;
        /// <summary>Light sources: burning (enabled and fuel left). Derived each tick on the host, replicated to clients.</summary>
        public bool Lit;
        public float FuelRemaining;
        public float FuelMax;
        public bool WantsPower;
        public float EnvironmentFactor = 1f;

        // Transport
        public readonly List<BeltItem> Belt = new List<BeltItem>();
        public int SplitCursor;
        public int FilterItem;
        public float TransportTimer;

        // Networks (rebuilt from topology; not persisted)
        public int MechNet = -1, ElecNet = -1, FluidNetIn = -1, FluidNetOut = -1;
        public float PowerFactor;
        public float Rpm;
        public float GeneratedKw;

        // Persisted per-entity physical state
        public float BatteryCharge;
        public float FluidIn;
        public float FluidOut;
        public string FluidInType;
        public string FluidOutType;

        // Extraction
        public ulong DepositId;
        public float Timer;

        // Logic
        public ControllerRule Rule;
        public bool LogicOutput;
        public int SwitchCount;

        public Vector3Int Forward => BuildGrid.Dir(Rotation);
        public Vector3Int FrontCell => FrontOf(Origin, Def, Rotation);

        /// <summary>Cell directly in front of the footprint's output face (centre column, base row).</summary>
        public static Vector3Int FrontOf(Vector3Int origin, BuildableDefinition def, int rot)
        {
            var size = BuildGrid.RotatedSize(def.Size, rot);
            var f = BuildGrid.Dir(rot);
            int cx = origin.x + (size.x - 1) / 2, cz = origin.z + (size.z - 1) / 2;
            if (f.x > 0) cx = origin.x + size.x; if (f.x < 0) cx = origin.x - 1;
            if (f.z > 0) cz = origin.z + size.z; if (f.z < 0) cz = origin.z - 1;
            return new Vector3Int(cx, origin.y, cz);
        }

        public Vector3Int BackCell
        {
            get
            {
                var size = BuildGrid.RotatedSize(Def.Size, Rotation);
                var b = BuildGrid.Back(Rotation);
                int cx = Origin.x + (size.x - 1) / 2, cz = Origin.z + (size.z - 1) / 2;
                if (b.x > 0) cx = Origin.x + size.x; if (b.x < 0) cx = Origin.x - 1;
                if (b.z > 0) cz = Origin.z + size.z; if (b.z < 0) cz = Origin.z - 1;
                return new Vector3Int(cx, Origin.y, cz);
            }
        }

        public bool IsMachine => !string.IsNullOrEmpty(Def.Machine.RecipeCategory);
    }

    /// <summary>World queries the factory needs, implemented by the game layer (terrain, water, deposits).</summary>
    public interface IPlacementEnvironment
    {
        float GroundHeight(float x, float z);
        bool IsWater(float x, float z);
        /// <summary>True if an undepleted tree/boulder stands inside the rectangle.</summary>
        bool IsBlockedByFeature(Rect area);
        /// <summary>Finds an ore deposit under the rectangle.</summary>
        bool TryFindDeposit(Rect area, out ulong depositId, out int oreItemId);
        /// <summary>Removes up to <paramref name="amount"/> units from a deposit; returns what was extracted.</summary>
        float ExtractFromDeposit(ulong depositId, float amount);
        /// <summary>0..1 sunlight (time of day).</summary>
        float Daylight { get; }
        /// <summary>0..1 wind strength.</summary>
        float Wind { get; }
    }
}
