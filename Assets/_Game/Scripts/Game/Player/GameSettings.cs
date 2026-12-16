using System;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Player-facing comfort / accessibility settings persisted in PlayerPrefs.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        private const string Key = "fn.settings.v1";

        public float MouseSensitivity = 0.12f;
        public bool InvertY;
        public float FieldOfView = 75f;
        [Tooltip("0 disables head bob and camera motion entirely.")]
        public float CameraMotion = 0.6f;
        public float CameraShake = 1f;
        [Tooltip("Night visibility (accessibility): scales moonlight and the night sky fill only; daytime is unaffected. 0.5-2.")]
        public float NightBrightness = 1f;
        public float MasterVolume = 1f;
        public float EffectsVolume = 0.9f;
        public float UiVolume = 0.8f;
        public bool Subtitles = true;
        [Header("Graphics")]
        [Tooltip("0 Low, 1 Medium, 2 High, 3 Ultra (GraphicsQuality.Profiles).")]
        public int GraphicsPreset = 2;
        public bool AmbientOcclusion = true;
        [Tooltip("Multiplier for near-field grass density (0 disables the dense layer).")]
        public float GroundCoverDensity = 1f;
        [Tooltip("Multiplier on the preset's grass draw distance (0.5-1.5).")]
        public float GrassDistance = 1f;
        [Tooltip("Multiplier on the preset's tree LOD distance (QualitySettings.lodBias), 0.5-2.")]
        public float TreeDetailDistance = 1f;
        [Tooltip("0 Off, 1 FXAA, 2 SMAA, 3 TAA (GraphicsQuality.AaMode).")]
        public int AntiAliasing = 2;
        [Tooltip("URP render scale 0.5-1.")]
        public float RenderScale = 1f;
        [Tooltip("Experimental features: -1 preset default, 0 off, 1 on.")]
        public int VolumetricLight = -1;
        public int Ssgi = -1;
        public int WaterReflections = -1;
        public int VolumetricClouds = -1;
        public int Parallax = -1;
        [Tooltip("Show the persistent Next Discovery tracker on the HUD (the handbook always lists it).")]
        public bool ShowDiscoveryPanel = true;

        public static GameSettings Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new GameSettings();
            try { return JsonUtility.FromJson<GameSettings>(json) ?? new GameSettings(); }
            catch { return new GameSettings(); }
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static GameSettings Current { get; set; } = Load();
        public static event Action Changed;
        public static void NotifyChanged() { Current.Save(); Changed?.Invoke(); }
    }
}
