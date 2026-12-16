using System;
using FromNothing.Gameplay;
using FromNothing.Simulation;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Scene composition root. Owns the per-session world services and exposes them to presenters.
    /// Exactly one exists in the game scene; it is not a DontDestroyOnLoad singleton.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameContext : MonoBehaviour
    {
        public static GameContext Current { get; private set; }

        public GameDatabase Database;
        public WorldStreamer Streamer;
        public AudioService Audio;
        public ImpactEffects Effects;
        public EnvironmentController Environment;

        public IWorldGenerator Generator { get; private set; }
        /// <summary>World modifications. Authoritative on the host; replicated mirror on clients.</summary>
        public WorldStateStore WorldState { get; private set; }
        public GeneratedFeatureLookup FeatureLookup { get; private set; }
        public bool WorldReady => Generator != null;

        /// <summary>Industrial simulation: authoritative on the host, a non-ticking mirror on clients.</summary>
        public Factory Factory { get; private set; }
        public ProgressionService Progression { get; private set; }
        public GameEnvironment Env { get; private set; }

        /// <summary>Seconds of world time (host clock, replicated).</summary>
        public double WorldTime { get; set; }
        public const float DayLengthSeconds = 1200f;
        /// <summary>0..1 where 0.25 = sunrise, 0.5 = noon, 0.75 = sunset.</summary>
        public const double TimeOfDayOffset = 0.32;
        /// <summary>1-based day number that changes at midnight (the world clock starts at 07:41 on day 1).</summary>
        public int DayNumber => (int)System.Math.Floor(WorldTime / DayLengthSeconds + TimeOfDayOffset) + 1;
        public float TimeOfDay => (float)((WorldTime / DayLengthSeconds + TimeOfDayOffset) % 1.0);
        public float Daylight => Mathf.Clamp01(Mathf.Sin((TimeOfDay - 0.25f) * Mathf.PI * 2f) * 1.6f + 0.15f);
        public float WindStrength => Mathf.Clamp01(0.45f + 0.35f * Mathf.Sin((float)WorldTime * 0.0031f) + 0.2f * Mathf.Sin((float)WorldTime * 0.017f));
        public bool GoalAchieved { get; set; }
        public string Difficulty { get; set; } = "Normal";
        public Vector3 SpawnPoint { get; set; }

        public event Action WorldInitialized;
        public event Action WorldShutdown;

        private void Awake()
        {
            if (Current != null && Current != this) { Debug.LogError("Multiple GameContext instances in scene."); return; }
            Current = this;
            // Local players (Ignore Raycast layer) and default-layer bodies pass through small plants / loose items.
            int foliage = LayerMask.NameToLayer("Foliage");
            if (foliage >= 0)
            {
                Physics.IgnoreLayerCollision(2, foliage, true);
                Physics.IgnoreLayerCollision(0, foliage, true);
            }
        }

        private void OnDestroy() { if (Current == this) Current = null; }

        public void InitializeWorld(WorldGenSettings settings)
        {
            if (WorldReady) ShutdownWorld();
            Generator = WorldGenerators.Create(settings);
            WorldState = new WorldStateStore();
            FeatureLookup = new GeneratedFeatureLookup(Generator);
            Env = new GameEnvironment(this);
            Factory = new Factory(Database.Items, Env);
            Progression = new ProgressionService(Database.Items, Factory);
            WorldTime = 0;
            GoalAchieved = false;
            if (Streamer != null) Streamer.Begin(this);
            WorldInitialized?.Invoke();
        }

        public void ShutdownWorld()
        {
            if (!WorldReady) return;
            WorldShutdown?.Invoke();
            if (Streamer != null) Streamer.End();
            Generator = null;
            WorldState = null;
            Factory = null;
            Progression = null;
            Env = null;
            FeatureLookup = null;
        }
    }
}
