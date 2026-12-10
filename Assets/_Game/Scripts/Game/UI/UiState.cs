using System;

namespace FromNothing.Game
{
    /// <summary>Tracks whether a menu currently owns the cursor and input.</summary>
    public static class UiState
    {
        private static int _blocking;
        public static bool BlockingMenuOpen => _blocking > 0;
        public static event Action Changed;

        public static void Push() { _blocking++; Changed?.Invoke(); }
        public static void Pop() { _blocking = Math.Max(0, _blocking - 1); Changed?.Invoke(); }
        public static void Reset() { _blocking = 0; Changed?.Invoke(); }
    }
}
