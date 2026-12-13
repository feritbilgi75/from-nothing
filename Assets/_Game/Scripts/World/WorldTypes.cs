using System;
using FromNothing.Core;
using UnityEngine;

namespace FromNothing.World
{
    /// <summary>Values are only appended (never reordered). Wetland / Riverbank exist in generator v3+.</summary>
    public enum Biome : byte { Ocean, Beach, Grassland, Forest, Highland, Mountain, RockyShore, Lake, Wetland, Riverbank }

    /// <summary>Generated feature categories. Values are persisted (part of generated IDs): never reorder.</summary>
    public enum FeatureKind : byte
    {
        Tree = 0, Rock = 1, Bush = 2, BerryBush = 3, FiberPlant = 4, LooseStick = 5, LooseStone = 6, Grass = 7, Flower = 8,
        OreDeposit = 9, WildAnimal = 10,
    }

    public enum OreSpecies : byte { Copper = 0, Tin = 1, Iron = 2, Coal = 3, Clay = 4, Quartz = 5 }
    public enum AnimalSpecies : byte { Sheep = 0, Cow = 1, Pig = 2 }

    public enum TreeSpecies : byte { Common = 0, Birch = 1, Pine = 2, Palm = 3 }

    [Serializable]
    public struct WorldGenSettings
    {
        /// <summary>Bump when generation output changes. Saves store the version they were created with and keep it:
        /// v2 = legacy generator (<see cref="WorldGenerator"/>), v3 = natural geography (<see cref="NaturalWorldGenerator"/>,
        /// WORLD_GENERATION_V2.md). New worlds use <see cref="CurrentGeneratorVersion"/>.</summary>
        public const int CurrentGeneratorVersion = 3;
        public const int LegacyGeneratorVersion = 2;
        public static bool IsSupported(int version) => version == 2 || version == 3;

        public ulong Seed;
        public int WorldSize;
        public int ChunkSize;
        public int CellSize;
        public float ResourceAbundance;
        public int GeneratorVersion;

        public static WorldGenSettings Default(ulong seed) => new WorldGenSettings
        {
            Seed = seed, WorldSize = 4096, ChunkSize = 128, CellSize = 2, ResourceAbundance = 1f,
            GeneratorVersion = CurrentGeneratorVersion,
        };

        public int ChunkResolution => ChunkSize / CellSize;
        public int ChunksPerSide => WorldSize / ChunkSize;

        public void Validate()
        {
            if (WorldSize <= 0 || ChunkSize <= 0 || CellSize <= 0) throw new ArgumentException("World dimensions must be positive.");
            if (WorldSize % ChunkSize != 0) throw new ArgumentException("WorldSize must be a multiple of ChunkSize.");
            if (ChunkSize % CellSize != 0) throw new ArgumentException("ChunkSize must be a multiple of CellSize.");
            if (!IsSupported(GeneratorVersion))
                throw new NotSupportedException($"Generator version {GeneratorVersion} is not supported by this build (supported 2–{CurrentGeneratorVersion}).");
        }
    }

    public struct TerrainSample
    {
        public float Height;
        /// <summary>Approximate signed distance to the coastline in metres (positive = inland).</summary>
        public float Inland;
        public float Moisture;
        public float Temperature;
        public Biome Biome;
        /// <summary>Height of the water surface at this point (sea level when there is none). The point is under
        /// water when <see cref="Height"/> is below it. Rivers and lakes above sea level exist in generator v3.</summary>
        public float WaterSurface;
        /// <summary>The water here (if any) is fresh: lake or river.</summary>
        public bool FreshWater;
        /// <summary>0..1 woodland density (canopy cover) used for vegetation and ground materials.</summary>
        public float Forest;
        /// <summary>Rise over run of the large-scale terrain.</summary>
        public float Slope;
    }

    [Serializable]
    public struct FeatureInstance
    {
        public ulong Id;
        public FeatureKind Kind;
        public byte Species;
        public byte VariantSeed;
        public Vector3 Position;
        public float Yaw;
        public float Scale;
        public ChunkCoord Chunk;

        /// <summary>Decorative features are not persisted or networked.</summary>
        public bool IsDecor => Kind == FeatureKind.Grass || Kind == FeatureKind.Flower;
    }

    public sealed class ChunkData
    {
        public ChunkCoord Coord;
        public int Resolution;
        public float CellSize;
        public Vector3 Origin;
        /// <summary>(Resolution+1)^2 vertex heights, row-major by z then x.</summary>
        public float[] Heights;
        public Biome[] Biomes;
        public float[] Moisture;
        /// <summary>Per-vertex woodland density (0..1); may be null for legacy data.</summary>
        public float[] Forest;
        /// <summary>Per-vertex river / lake surface above sea level, NaN where there is none; null if the chunk has
        /// no inland water.</summary>
        public float[] Water;
        public FeatureInstance[] Features;

        public int VertexIndex(int x, int z) => z * (Resolution + 1) + x;
    }

    public interface IWorldGenerator
    {
        WorldGenSettings Settings { get; }
        TerrainSample Sample(float x, float z);
        /// <summary>Height of the rendered (triangulated) terrain surface at a world position.</summary>
        float SurfaceHeight(float x, float z);
        ChunkData GenerateChunk(ChunkCoord coord);
        FeatureInstance[] GenerateFeatures(ChunkCoord coord);
        FeatureInstance[] GenerateFeatures(ChunkCoord coord, FeatureKind only);
        bool IsChunkInWorld(ChunkCoord coord);
        bool IsPeninsula(float x, float z);
        /// <summary>Water surface height at a position (sea level where there is no river or lake).</summary>
        float WaterLevel(float x, float z);
    }

    public static class WorldGenerators
    {
        /// <summary>Creates the generator matching the settings' version (saves keep their version).</summary>
        public static IWorldGenerator Create(WorldGenSettings s)
            => s.GeneratorVersion == WorldGenSettings.LegacyGeneratorVersion ? (IWorldGenerator)new WorldGenerator(s) : new NaturalWorldGenerator(s);
    }
}
