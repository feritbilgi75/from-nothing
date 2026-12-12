using FromNothing.Items;
using FromNothing.Simulation;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// First-person construction: grid-snapped ghost preview with live validation (same rules the host enforces),
    /// rotation, placement and hold-to-deconstruct. The host re-validates everything.
    /// </summary>
    public sealed class BuildController : MonoBehaviour
    {
        public const float Reach = 14f;
        public const float DeconstructSeconds = 0.7f;

        public BuildableDefinition Selected { get; private set; }
        public int Rotation { get; private set; }
        public bool Valid { get; private set; }
        public string Reason { get; private set; }
        public float DeconstructProgress { get; private set; }
        public EntityView DeconstructTarget { get; private set; }
        public bool Active => Selected != null;

        private GameObject _ghost;
        private Vector3Int _origin;
        private MaterialPropertyBlock _mpb;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private GameContext _ctx;

        public void Select(BuildableDefinition def)
        {
            Cancel();
            Selected = def;
            if (def == null || def.Prefab == null) return;
            _ctx ??= GameContext.Current;
            _ghost = Instantiate(def.Prefab);
            _ghost.name = "Ghost_" + def.Id;
            foreach (var c in _ghost.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var mb in _ghost.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            var ghostMat = _ctx.Database.GhostMaterial;
            foreach (var r in _ghost.GetComponentsInChildren<Renderer>())
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = 2;
            }
            _mpb = new MaterialPropertyBlock();
        }

        public void Cancel()
        {
            Selected = null;
            if (_ghost != null) Destroy(_ghost);
            _ghost = null;
        }

        public void Rotate() => Rotation = BuildGrid.Normalize(Rotation + 1);

        private static string Explain(PlaceResult r)
        {
            switch (r)
            {
                case PlaceResult.Occupied: return "Space is occupied";
                case PlaceResult.NoSupport: return "Needs support (ground, foundation or adjacent structure)";
                case PlaceResult.TooSteep: return "Ground too steep — place a foundation";
                case PlaceResult.Underwater: return "Cannot build underwater";
                case PlaceResult.NeedsWater: return "Must be placed next to water";
                case PlaceResult.NeedsDeposit: return "Must be placed on an ore deposit";
                case PlaceResult.BlockedByNature: return "A tree or boulder is in the way";
                case PlaceResult.OutOfWorld: return "Outside the world";
                default: return "Invalid placement";
            }
        }

        /// <summary>Updates the ghost; returns true when the player confirmed a valid placement this frame.</summary>
        public void Tick(Camera cam, PlayerNetwork net, bool placePressed, bool rotatePressed)
        {
            _ctx ??= GameContext.Current;
            var f = _ctx.Factory;
            if (Selected == null || f == null || _ghost == null) return;
            if (rotatePressed) Rotate();

            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, Reach, ~((1 << 2) | (1 << 8)), QueryTriggerInteraction.Ignore))
            {
                _ghost.SetActive(false);
                Valid = false; Reason = "Aim at the ground or a structure";
                return;
            }
            _ghost.SetActive(true);
            var size = BuildGrid.RotatedSize(Selected.Size, Rotation);
            var ev = hit.collider.GetComponentInParent<EntityView>();
            Vector3Int origin;
            if (ev != null)
            {
                var cell = BuildGrid.Cell(hit.point + hit.normal * 0.5f);
                origin = new Vector3Int(cell.x - (size.x - 1) / 2, cell.y, cell.z - (size.z - 1) / 2);
                if (hit.normal.y > 0.5f) origin.y = ev.Entity.Origin.y + Mathf.Max(1, BuildGrid.RotatedSize(ev.Entity.Def.Size, ev.Entity.Rotation).y);
            }
            else
            {
                origin = new Vector3Int(Mathf.FloorToInt(hit.point.x - (size.x - 1) * 0.5f), 0, Mathf.FloorToInt(hit.point.z - (size.z - 1) * 0.5f));
                origin.y = f.GroundCellY(origin, Selected, Rotation);
            }
            if (Selected.Category == BuildCategory.Structure && Selected.Size.x == 2 && (Selected.Size.z == 2 || Factory.IsWallPiece(Selected)))
            {
                origin = SnapStructure(hit, ev, origin, f);
                size = BuildGrid.RotatedSize(Selected.Size, Rotation);
            }
            _origin = origin;

            var result = f.Validate(Selected, origin, Rotation, out bool onGround);
            bool unlocked = _ctx.Progression == null || _ctx.Progression.IsUnlocked(Selected.RequiredTech);
            bool afford = CanAfford(net);
            Valid = result == PlaceResult.Ok && unlocked && afford;
            Reason = !unlocked ? "Technology not yet discovered" : result != PlaceResult.Ok ? Explain(result) : !afford ? "Missing materials" : null;

            float y = origin.y;
            if (onGround) { f.GroundUnder(origin, Selected, Rotation, out float avg, out _); y = Selected.IsFoundation ? origin.y : Mathf.Max(avg, origin.y); }
            _ghost.transform.SetPositionAndRotation(new Vector3(origin.x + size.x * 0.5f, y, origin.z + size.z * 0.5f), Quaternion.Euler(0f, Rotation * 90f, 0f));
            _mpb.SetColor(ColorId, Valid ? new Color(0.45f, 0.92f, 0.55f, 0.45f) : new Color(0.95f, 0.4f, 0.35f, 0.45f));
            foreach (var r in _ghost.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(_mpb);

            if (placePressed)
            {
                if (Valid) net.RequestPlace(_ctx.Database.Items.GetBuildableIndex(Selected), _origin, Rotation);
                else
                {
                    _ctx.Audio?.PlayUi(SfxId.Denied);
                    HudController.Instance?.ShowToast(Reason ?? "Can't build here", ToastKind.Warning);
                }
            }
        }

        /// <summary>
        /// House pieces snap to a 2 m building grid: foundations, floors, roofs and stairs fill a 2×2 tile; walls,
        /// doorways and windows go on the tile edge nearest the aim point (their panel sits on that edge, facing out),
        /// so they meet foundations flush and close corners. A foundation next to another takes its height.
        /// </summary>
        private Vector3Int SnapStructure(RaycastHit hit, EntityView ev, Vector3Int origin, Factory f)
        {
            Vector3 p = hit.point - hit.normal * 0.05f;
            int tx = 2 * Mathf.FloorToInt(p.x / 2f), tz = 2 * Mathf.FloorToInt(p.z / 2f);
            var o = new Vector3Int(tx, origin.y, tz);
            if (Factory.IsWallPiece(Selected))
            {
                float lx = p.x - tx, lz = p.z - tz;
                float n = 2f - lz, sd = lz, e = 2f - lx, w = lx;
                float m = Mathf.Min(Mathf.Min(n, sd), Mathf.Min(e, w));
                if (m == n) { Rotation = 0; o = new Vector3Int(tx, origin.y, tz + 1); }
                else if (m == sd) { Rotation = 2; o = new Vector3Int(tx, origin.y, tz); }
                else if (m == e) { Rotation = 1; o = new Vector3Int(tx + 1, origin.y, tz); }
                else { Rotation = 3; o = new Vector3Int(tx, origin.y, tz); }
            }
            if (Selected.Id != null && Selected.Id.StartsWith("roof"))
            {
                // Rise towards an adjacent roof tile so two rows meet at a ridge.
                if (IsRoof(f.At(new Vector3Int(tx, o.y, tz + 2)))) Rotation = 0;
                else if (IsRoof(f.At(new Vector3Int(tx, o.y, tz - 1)))) Rotation = 2;
                else if (IsRoof(f.At(new Vector3Int(tx + 2, o.y, tz)))) Rotation = 1;
                else if (IsRoof(f.At(new Vector3Int(tx - 1, o.y, tz)))) Rotation = 3;
            }
            if (ev != null && hit.normal.y > 0.5f) return o;   // on top of a structure: keep that height
            o.y = f.GroundCellY(o, Selected, Rotation);
            if (Selected.IsFoundation)
            {
                // Match an adjacent foundation so neighbouring tiles form one level floor.
                var probes = new[] { new Vector3Int(tx - 1, 0, tz), new Vector3Int(tx + 2, 0, tz), new Vector3Int(tx, 0, tz - 1), new Vector3Int(tx, 0, tz + 2) };
                foreach (var pr in probes)
                    for (int dy = -1; dy <= 2; dy++)
                    {
                        var other = f.At(new Vector3Int(pr.x, o.y - dy, pr.z));
                        if (other != null && other.Def.IsFoundation && other.Origin.y == o.y - dy) { o.y = other.Origin.y; return o; }
                    }
            }
            return o;
        }

        private static bool IsRoof(Entity e) => e != null && e.Def.Id != null && e.Def.Id.StartsWith("roof");

        public bool CanAfford(PlayerNetwork net)
        {
            if (Selected == null || net == null) return false;
            var db = _ctx.Database.Items;
            foreach (var c in Selected.Cost) if (net.Inventory.CountOf(db.GetId(c.Item)) < c.Count) return false;
            return true;
        }

        /// <summary>Hold-to-deconstruct the looked-at entity.</summary>
        public void TickDeconstruct(Camera cam, PlayerNetwork net, bool held, float dt)
        {
            DeconstructTarget = null;
            if (!held) { DeconstructProgress = 0f; return; }
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out var hit, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore)) { DeconstructProgress = 0f; return; }
            var ev = hit.collider.GetComponentInParent<EntityView>();
            if (ev == null) { DeconstructProgress = 0f; return; }
            DeconstructTarget = ev;
            DeconstructProgress += dt / DeconstructSeconds;
            if (DeconstructProgress >= 1f)
            {
                DeconstructProgress = 0f;
                net.RequestRemove(ev.Entity.Id);
            }
        }

        private void OnDestroy() => Cancel();
    }
}
