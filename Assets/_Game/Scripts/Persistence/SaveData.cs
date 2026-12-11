using System;
using System.Collections.Generic;

namespace FromNothing.Persistence
{
    // Persistence DTOs. Every reference is a stable string id; ulongs are stored as strings (JSON-safe).
    // Bump WorldSave.CurrentSchema and add a step to SaveMigrations whenever the shape changes.

    [Serializable] public sealed class StackSave { public int Slot; public string Item; public int Count; public int Durability; }
    [Serializable] public sealed class BeltSave { public string Item; public int Durability; public float Position; }
    [Serializable] public sealed class ItemCountSave { public string Item; public double Count; }

    [Serializable]
    public sealed class NodeSave
    {
        public string Id; public float Health; public bool Depleted; public double DepletedAt; public int Kind; public int Species; public int Cx; public int Cz;
    }

    [Serializable]
    public sealed class RuleSave
    {
        public string SourceA; public int MetricA; public int CompareA; public float ThresholdA; public string ItemA;
        public int Combine;
        public string SourceB; public int MetricB; public int CompareB; public float ThresholdB; public string ItemB;
        public int Action;
        public List<string> Targets = new List<string>();
    }

    [Serializable]
    public sealed class EntitySave
    {
        public string Id; public string Def;
        public int X, Y, Z, Rot;
        public float Vx, Vy, Vz;
        public List<StackSave> Input = new List<StackSave>();
        public List<StackSave> Output = new List<StackSave>();
        public string SelectedRecipe; public string ActiveRecipe; public float Progress;
        public bool Enabled = true; public float Fuel; public float FuelMax;
        public List<BeltSave> Belt = new List<BeltSave>();
        public int SplitCursor; public string FilterItem; public float Timer; public float TransportTimer;
        public float Battery; public float FluidIn; public float FluidOut; public string FluidInType; public string FluidOutType;
        public string DepositId; public bool LogicOutput; public int SwitchCount;
        public bool HasRule; public RuleSave Rule;
    }

    [Serializable]
    public sealed class PlayerSave
    {
        public string PlayerId; public string Name;
        public float X, Y, Z, Yaw;
        public bool HasPosition;
        public List<StackSave> Inventory = new List<StackSave>();
        public float Health = 100f, Hunger = 100f, Thirst = 100f;
    }

    [Serializable]
    public sealed class StatsSave
    {
        public List<ItemCountSave> MachineProduced = new List<ItemCountSave>();
        public long ItemsTransported; public long LogicSwitches; public float PeakMechanical; public float PeakElectrical;
    }

    [Serializable]
    public sealed class WorldSettingsSave
    {
        public string Difficulty = "Normal";
        public float ResourceAbundance = 1f;
        public int WorldSize = 4096;
        public int MaxPlayers = 4;
    }

    [Serializable]
    public sealed class WorldSave
    {
        public const int CurrentSchema = 1;

        public int SchemaVersion = CurrentSchema;
        public string GameVersion;
        public string WorldId;
        public string Name;
        public string Seed;
        public int GeneratorVersion;
        public WorldSettingsSave Settings = new WorldSettingsSave();
        public double WorldTime;
        public float Weather;
        public string SavedAtUtc;
        public double PlaySeconds;
        public string NextEntityId = "1";
        public bool CommunicationEstablished;
        public List<string> UnlockedTech = new List<string>();
        public List<ItemCountSave> Obtained = new List<ItemCountSave>();
        public StatsSave Stats = new StatsSave();
        public List<NodeSave> Nodes = new List<NodeSave>();
        public List<EntitySave> Entities = new List<EntitySave>();
        public List<PlayerSave> Players = new List<PlayerSave>();
    }

    /// <summary>Lightweight preview for the world list (stored next to the save; never trusted for gameplay).</summary>
    [Serializable]
    public sealed class WorldMeta
    {
        public string WorldId; public string Name; public string Seed; public string SavedAtUtc;
        public double PlaySeconds; public int Age; public int Entities; public int SchemaVersion;
    }

    /// <summary>On-disk envelope: payload JSON + SHA-256 checksum for corruption detection.</summary>
    [Serializable]
    internal sealed class SaveEnvelope
    {
        public string Format = "FromNothing.World";
        public int SchemaVersion;
        public string Sha256;
        public string Payload;
    }
}
