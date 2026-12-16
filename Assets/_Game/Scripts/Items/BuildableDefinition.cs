using System;
using UnityEngine;

namespace FromNothing.Items
{
    public enum BuildCategory { Structure, Station, Storage, Logistics, Mechanical, Fluid, Electrical, Logic, Farming, Animals, Fishing, Extraction, Special }

    /// <summary>How a placed entity takes part in the simulation graphs. One entity may combine several roles.</summary>
    public enum TransportRole { None, Conveyor, Splitter, Filter, Inserter }
    public enum MechanicalRole { None, Shaft, Gearbox, Generator, Consumer }
    public enum ElectricalRole { None, Pole, Generator, Consumer, Battery }
    public enum FluidRole { None, Pipe, Tank, Pump, Valve }
    public enum GeneratorSource { None, WaterFlow, Wind, Steam, Solar, Fuel, Mechanical }
    public enum ExtractorKind { None, OreDrill, Harvester, TreeHarvester, FishTrap, AnimalPen, WaterWell }

    [Serializable]
    public struct MachineSpec
    {
        [Tooltip("Recipe category processed (matches RecipeDefinition.MachineCategory). Empty = no processing.")]
        public string RecipeCategory;
        [Min(0)] public float Speed;
        [Min(0)] public int InputSlots;
        [Min(0)] public int OutputSlots;
        [Tooltip("Burns items with FuelSeconds to run (campfire, furnace, boiler).")]
        public bool BurnsFuel;
        [Tooltip("Heat tier provided (see RecipeDefinition.HeatTier).")]
        [Min(0)] public int HeatTier;
    }

    /// <summary>Light emitted while the entity burns (campfire, standing torch, later lamps).</summary>
    [Serializable]
    public struct LightSpec
    {
        [Tooltip("Useful illumination radius in metres. 0 = no light.")]
        [Min(0)] public float Range;
        [Min(0)] public float Intensity;
        public Color Color;
        [Tooltip("Fuel seconds burned per second while lit and not already burning for a recipe (light burns slower than cooking).")]
        [Min(0)] public float FuelRate;
        [Tooltip("Flame height in metres above the entity origin (cosmetic flame + light position).")]
        public float FlameHeight;
        public float FlameScale;
    }

    /// <summary>
    /// Immutable definition of anything the player can place: structures, stations, machines, conveyors, pipes,
    /// power and logic components. Gameplay behaviour comes from the role fields; the prefab is purely visual.
    /// </summary>
    [CreateAssetMenu(menuName = "From Nothing/Buildable Definition", fileName = "Build_")]
    public sealed class BuildableDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [TextArea(2, 6)] public string Description;
        public BuildCategory Category;
        public Sprite Icon;
        public GameObject Prefab;
        [Tooltip("Footprint in 1 m cells before rotation (x = width, y = height, z = depth).")]
        public Vector3Int Size = Vector3Int.one;
        public ItemAmount[] Cost = Array.Empty<ItemAmount>();
        public string RequiredTech;

        [Header("Placement")]
        public bool IsFoundation;
        [Tooltip("Must touch terrain or rest on a supporting piece.")]
        public bool NeedsSupport = true;
        [Tooltip("Must be placed next to (or over) water.")]
        public bool NeedsWater;
        [Tooltip("Must be placed over an ore deposit.")]
        public bool NeedsDeposit;

        [Header("Storage / processing")]
        [Min(0)] public int StorageSlots;
        public MachineSpec Machine;

        [Header("Light & sleep")]
        public LightSpec Light;
        public bool EmitsLight => Light.Range > 0f;
        [Tooltip("> 0: a bed. Fraction of stamina recovery / comfort; all beds share one sleep interaction.")]
        [Min(0)] public float SleepQuality;
        public bool IsBed => SleepQuality > 0f;

        [Header("Item transport")]
        public TransportRole Transport;
        [Tooltip("Items per second moved by conveyors / inserters.")]
        [Min(0)] public float TransportRate;

        [Header("Mechanical power")]
        public MechanicalRole Mechanical;
        [Tooltip("kW produced (generator) or needed (consumer).")]
        [Min(0)] public float MechanicalPower;
        [Tooltip("Nominal output RPM for generators; ratio for gearboxes (output/input).")]
        [Min(0)] public float Rpm;

        [Header("Electrical power")]
        public ElectricalRole Electrical;
        [Min(0)] public float ElectricalPower;
        [Tooltip("Battery capacity in kJ.")]
        [Min(0)] public float BatteryCapacity;
        [Tooltip("Pole connection range in cells.")]
        [Min(0)] public float PoleRange;

        [Header("Generation")]
        public GeneratorSource Source;

        [Header("Fluids")]
        public FluidRole Fluid;
        [Tooltip("Litres held by this piece of a fluid network.")]
        [Min(0)] public float FluidCapacity;
        [Tooltip("Litres per second produced by pumps.")]
        [Min(0)] public float PumpRate;
        public string PumpFluid = "water";

        [Header("Extraction / farming / animals")]
        public ExtractorKind Extractor;
        [Min(0)] public float ExtractInterval = 4f;
        [Min(0)] public float WorkRadius;
        public ItemDefinition Produces;
        public ItemDefinition Consumes;
        [Min(0)] public int Capacity;

        [Header("Logic")]
        public bool IsController;
        public bool IsMonitor;

        [Header("Special")]
        [Tooltip("Completing and powering this entity fulfils the narrative goal.")]
        public bool IsCommunicationStation;

        public bool HasInventory => StorageSlots > 0 || Machine.InputSlots > 0 || Machine.OutputSlots > 0;
    }
}
