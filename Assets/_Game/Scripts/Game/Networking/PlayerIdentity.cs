using System;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Stable player identity independent of transient network client ids. Persisted per machine/user.
    /// Command line "-fnPlayerId &lt;id&gt;" overrides it (useful when running several local instances).
    /// </summary>
    public static class PlayerIdentity
    {
        private const string IdKey = "fn.player.id";
        private const string NameKey = "fn.player.name";

        public static string Id
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                    if (args[i] == "-fnPlayerId" && !string.IsNullOrWhiteSpace(args[i + 1])) return args[i + 1];
                var id = PlayerPrefs.GetString(IdKey, "");
                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString("N");
                    PlayerPrefs.SetString(IdKey, id);
                    PlayerPrefs.Save();
                }
                return id;
            }
        }

        public static string DisplayName
        {
            get => PlayerPrefs.GetString(NameKey, "Survivor");
            set { PlayerPrefs.SetString(NameKey, string.IsNullOrWhiteSpace(value) ? "Survivor" : value.Trim()); PlayerPrefs.Save(); }
        }
    }

    [Serializable]
    public sealed class ConnectionPayload
    {
        /// <summary>Bump whenever replicated messages change incompatibly.</summary>
        public const int CurrentProtocol = 1;

        public string PlayerId;
        public string DisplayName;
        public int Protocol;
    }
}
