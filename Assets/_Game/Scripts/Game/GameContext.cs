using System;
using FromNothing.Gameplay;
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
            Generator = new WorldGenerator(settings);
            WorldState = new WorldStateStore();
            FeatureLookup = new GeneratedFeatureLookup(Generator);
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
            FeatureLookup = null;
        }
    }
}
