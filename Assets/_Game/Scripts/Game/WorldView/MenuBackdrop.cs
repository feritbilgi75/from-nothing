using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// While no session is running, streams a real generated coastline behind the main menu and slowly orbits it.
    /// </summary>
    public sealed class MenuBackdrop : MonoBehaviour
    {
        public NetworkSession Session;
        public GameContext Context;
        public Camera MenuCamera;
        public OceanView Ocean;
        public ulong BackdropSeed = 20261211;
        public float OrbitRadius = 95f;
        public float OrbitHeight = 34f;
        public float OrbitSpeed = 2.2f;

        private Vector3 _focus;
        private float _angle;
        private bool _active;

        private void Start()
        {
            Session.SessionEnded += Show;
            Show();
        }

        private void OnDestroy() { if (Session != null) Session.SessionEnded -= Show; }

        private void Show()
        {
            if (Session.Mode != SessionMode.None) return;
            var settings = WorldGenSettings.Default(BackdropSeed);
            Context.InitializeWorld(settings);
            var spawn = new SpawnFinder(Context.Generator).Find();
            _focus = spawn.Valid ? spawn.Position : new Vector3(2048, 10, 2048);
            Context.SpawnPoint = _focus;
            MenuCamera.gameObject.SetActive(true);
            Context.Streamer.SetObserver(MenuCamera.transform);
            if (Ocean != null) Ocean.Follow = MenuCamera.transform;
            _active = true;
            _angle = 210f;
            Update();
        }

        private void Update()
        {
            if (Session.Mode != SessionMode.None) { _active = false; return; }
            if (!_active || Context.Generator == null) return;
            _angle += OrbitSpeed * Time.deltaTime;
            float a = _angle * Mathf.Deg2Rad;
            Vector3 pos = _focus + new Vector3(Mathf.Cos(a) * OrbitRadius, 0f, Mathf.Sin(a) * OrbitRadius);
            float ground = Mathf.Max(Context.Generator.SurfaceHeight(pos.x, pos.z), 0f);
            pos.y = Mathf.Max(ground + 8f, _focus.y + OrbitHeight);
            MenuCamera.transform.position = Vector3.Lerp(MenuCamera.transform.position, pos, Time.deltaTime < 0.5f ? 1f : 0f);
            MenuCamera.transform.rotation = Quaternion.LookRotation((_focus + Vector3.up * 3f) - pos);
        }
    }
}
