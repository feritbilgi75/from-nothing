using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Context-sensitive interaction: resource nodes (swing / pick up), placed entities (open / drink), water
    /// (drink / fish) and held food (eat). Local feedback is cosmetic; every outcome is decided by the host.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public float Reach = 3.3f;
        public float SwingDuration = 0.5f;
        public float ImpactTime = 0.21f;
        public LayerMask Mask = ~(1 << 2);

        public FeatureView Target { get; private set; }
        public EntityView EntityTarget { get; private set; }
        public string Prompt { get; private set; }
        public string PromptKey { get; private set; }
        public float TargetHealth01 { get; private set; } = -1f;
        public bool Swinging => _swingTimer > 0f;
        public string FishingState { get; private set; }
        /// <summary>Contextual hint for the held item (torch: how to light / put out).</summary>
        public string HeldHint { get; private set; }
        private float _stowTimer;

        private float _swingTimer;
        private bool _impactDone;
        private float _pickupCooldown, _eatCooldown;
        private GameContext _ctx;
        private bool _waterInReach, _fresh;
        private Vector3 _waterPoint;

        private enum Fishing { None, Casting, Waiting, Bite }
        private Fishing _fishing;
        private float _fishTimer;
        private Vector3 _castPoint;
        private FishingRig _rig;

        private void EnsureRig()
        {
            if (_rig != null) return;
            _rig = GetComponent<FishingRig>();
            if (_rig == null) _rig = gameObject.AddComponent<FishingRig>();
        }

        public void Tick(Camera cam, bool primaryPressed, bool primaryHeld, bool interactPressed, bool secondaryPressed, ItemDefinition held, int slot, PlayerNetwork net, ViewModel viewModel, PlayerVitals vitals, float dt)
        {
            _ctx ??= GameContext.Current;
            _pickupCooldown -= dt; _eatCooldown -= dt;
            HeldHint = null;
            // Asleep (or waiting for the others): only "get up" is possible.
            if (net != null && net.Sleeping)
            {
                Target = null; EntityTarget = null; Prompt = null; PromptKey = null;
                if (interactPressed) net.RequestGetUp();
                return;
            }
            FindTarget(cam, held);
            // Torch: right-click lights it at a burning fire or puts it out; stowing a burning torch puts it out.
            bool holdingTorch = held != null && held.Id == PlayerNetwork.TorchItemId;
            _stowTimer -= dt;
            if (net != null && net.TorchLit.Value && (!holdingTorch || net.TorchSlot.Value != slot) && _stowTimer <= 0f) { _stowTimer = 0.5f; net.RequestExtinguishTorch(); }
            if (holdingTorch && net != null)
            {
                bool lit = net.TorchLit.Value && net.TorchSlot.Value == slot;
                HeldHint = lit ? "Torch burning · right-click to put it out" : "Torch · right-click beside a burning campfire or standing torch to light it";
                if (secondaryPressed && _eatCooldown <= 0f)
                {
                    _eatCooldown = 0.4f;
                    if (lit) net.RequestExtinguishTorch(); else net.RequestIgniteTorch(slot);
                    return;
                }
            }

            // Fishing takes over the primary button while a rod is held.
            if (held != null && held.Tool.HasTag("fishing"))
            {
                TickFishing(cam, primaryPressed, held, slot, net, viewModel, dt);
                EnsureRig();
                if (viewModel != null && viewModel.HasTip) _rig.Tick(viewModel.TipWorld, dt);
                return;
            }
            if (_rig != null && _rig.Current != FishingRig.State.Hidden) _rig.Hide();
            _fishing = Fishing.None; FishingState = null; // no rod: clear the cast hint (it stayed on screen after switching items)

            // Eat held food.
            if (secondaryPressed && held != null && (held.Nutrition > 0f || held.Hydration > 0f) && _eatCooldown <= 0f)
            {
                _eatCooldown = 0.6f;
                net.RequestConsume(slot);
                _ctx.Audio?.PlayUi(SfxId.Eat);
                return;
            }

            if (interactPressed)
            {
                if (EntityTarget != null)
                {
                    if (EntityTarget.Entity.Def.IsBed)
                    {
                        if (SessionServer.Rules.CanSleepAt(_ctx.WorldTime)) net.RequestSleep(EntityTarget.Entity.Id);
                        else HudController.Instance?.ShowToast("You are not tired yet — you can sleep from 19:00 to 05:00.", ToastKind.Warning);
                    }
                    else if (IsDrinkSource(EntityTarget)) { net.RequestDrinkFrom(EntityTarget.Entity.Id); _ctx.Audio?.PlayUi(SfxId.Drink); }
                    else HudController.Instance?.OpenInspect(EntityTarget.Entity);
                    return;
                }
                if (Target == null && _waterInReach)
                {
                    if (_fresh) { vitals.Eat(0f, 20f); _ctx.Audio?.PlayUi(SfxId.Drink); }
                    else HudController.Instance?.ShowToast("Salt water — it would only make you thirstier.", ToastKind.Warning);
                    return;
                }
            }

            if (_swingTimer > 0f)
            {
                _swingTimer -= dt;
                if (!_impactDone && SwingDuration - _swingTimer >= ImpactTime) { _impactDone = true; Impact(cam, held, slot, net); }
            }

            var def = Target != null ? Target.Definition : null;
            if (def != null && def.Interaction == NodeInteraction.Pickup && interactPressed)
            {
                net.RequestGather(Target.Feature.Id, Target.Feature.Chunk, slot);
                _pickupCooldown = 0.25f;
            }
            else if (primaryHeld && _swingTimer <= 0f && EntityTarget == null)
            {
                if (def != null && def.Interaction == NodeInteraction.Pickup)
                {
                    if (_pickupCooldown <= 0f) { net.RequestGather(Target.Feature.Id, Target.Feature.Chunk, slot); _pickupCooldown = 0.25f; }
                }
                else
                {
                    _swingTimer = SwingDuration;
                    _impactDone = false;
                    viewModel?.PlaySwing(SwingDuration);
                    net.BroadcastSwing();
                }
            }
        }

        private static bool IsDrinkSource(EntityView ev)
            => ev.Entity.Def.Id == "water_trough" || (ev.Entity.Def.Fluid == FromNothing.Items.FluidRole.Tank && ev.Entity.FluidInType == "water");

        private void FindTarget(Camera cam, ItemDefinition held)
        {
            Target = null; EntityTarget = null; Prompt = null; PromptKey = null; TargetHealth01 = -1f; _waterInReach = false;
            if (cam == null) return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            float hitDist = float.MaxValue;
            if (Physics.SphereCast(ray, 0.12f, out var hit, Mathf.Max(Reach, 4.5f), Mask, QueryTriggerInteraction.Ignore))
            {
                hitDist = hit.distance;
                var ev = hit.distance <= 4.5f ? hit.collider.GetComponentInParent<EntityView>() : null;
                if (ev != null)
                {
                    EntityTarget = ev;
                    var d = ev.Entity.Def;
                    if (d.IsBed)
                    {
                        bool night = SessionServer.Rules.CanSleepAt(_ctx.WorldTime);
                        PromptKey = night ? GameInput.InteractKey : null;
                        Prompt = night ? "Sleep" : $"{d.DisplayName} · sleep from 19:00 to 05:00  ·  hold {GameInput.DeconstructKey} to pick up";
                        return;
                    }
                    bool opens = IsDrinkSource(ev) || d.HasInventory || d.IsController || d.IsMonitor || d.Transport == FromNothing.Items.TransportRole.Filter || d.Transport == FromNothing.Items.TransportRole.Inserter;
                    if (opens)
                    {
                        PromptKey = GameInput.InteractKey;
                        Prompt = (IsDrinkSource(ev) ? $"Drink from {d.DisplayName}" : $"Open {d.DisplayName}") + "  ·  hold X to pick up";
                    }
                    else { PromptKey = GameInput.DeconstructKey; Prompt = $"Hold to pick up {d.DisplayName}"; }
                    return;
                }
                var view = hit.distance <= Reach ? hit.collider.GetComponentInParent<FeatureView>() : null;
                if (view != null && view.Definition != null && !view.ShowingDepleted)
                {
                    Target = view;
                    var def = view.Definition;
                    if (def.Interaction == NodeInteraction.Pickup) { PromptKey = GameInput.InteractKey; Prompt = $"{def.Verb} {def.DisplayName}"; }
                    else if (def.CanHunt && held != null && held.Tool.HasTag(def.HuntToolTag)) { PromptKey = GameInput.PrimaryKey; Prompt = $"Hunt {def.DisplayName}"; }
                    else if (def.CanHunt && (held == null || !held.Tool.HasTag(def.RequiredToolTag)))
                    { PromptKey = null; Prompt = $"{def.DisplayName} · hold {Article(def.HuntToolTag)} to hunt, or food to tame"; }
                    else if (!string.IsNullOrEmpty(def.RequiredToolTag) && def.HandDamage <= 0f && (held == null || !held.Tool.HasTag(def.RequiredToolTag)))
                    { PromptKey = null; Prompt = $"{def.DisplayName} · needs {Article(def.RequiredToolTag)}"; }
                    else { PromptKey = GameInput.PrimaryKey; Prompt = $"{def.Verb} {def.DisplayName}"; }
                    if (_ctx?.WorldState != null && _ctx.WorldState.TryGet(view.Feature.Id, out var st) && !st.Depleted)
                        TargetHealth01 = Mathf.Clamp01(st.Health / def.MaxHealth);
                    return;
                }
                if (view != null && view.Definition != null && view.ShowingDepleted)
                {
                    // Depleted node: say so (no key) instead of showing nothing, so the player knows it will regrow.
                    PromptKey = null; Prompt = $"{view.Definition.DisplayName} · already gathered, regrowing";
                    return;
                }
            }
            // Water surface (no collider): intersect the local water plane (sea, river or lake).
            if (ray.direction.y < -0.05f && _ctx?.Generator != null)
            {
                float t = WaterHit(ray);
                if (t > 0f && t < 4.5f && t < hitDist)
                {
                    var p = ray.origin + ray.direction * t;
                    var s = _ctx.Generator.Sample(p.x, p.z);
                    if (s.Height < s.WaterSurface - 0.1f)
                    {
                        _waterInReach = true; _fresh = s.FreshWater || s.Biome == Biome.Lake; _waterPoint = p;
                        PromptKey = GameInput.InteractKey;
                        Prompt = _fresh ? "Drink fresh water" : "Sea water (salty)";
                    }
                }
            }
        }

        /// <summary>Ray distance to the water surface: the plane at the local water level (two refinement steps,
        /// so rivers and lakes above sea level work too).</summary>
        private float WaterHit(Ray ray)
        {
            var gen = _ctx.Generator;
            float level = gen.WaterLevel(ray.origin.x + ray.direction.x * 2f, ray.origin.z + ray.direction.z * 2f);
            float t = 0f;
            for (int i = 0; i < 2; i++)
            {
                t = (level - ray.origin.y) / ray.direction.y;
                var p = ray.origin + ray.direction * t;
                level = gen.WaterLevel(p.x, p.z);
            }
            return (level - ray.origin.y) / ray.direction.y;
        }

        private static string Article(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "a tool";
            return ("aeiou".IndexOf(char.ToLowerInvariant(tag[0])) >= 0 ? "an " : "a ") + tag;
        }

        private void Impact(Camera cam, ItemDefinition held, int slot, PlayerNetwork net)
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.SphereCast(ray, 0.12f, out var hit, Reach, Mask, QueryTriggerInteraction.Ignore)) return;
            var view = hit.collider.GetComponentInParent<FeatureView>();
            if (view == null || view.Definition == null || view.ShowingDepleted) { _ctx?.Audio?.Play(SfxId.HitSoft, hit.point); return; }
            var def = view.Definition;
            bool effective = string.IsNullOrEmpty(def.RequiredToolTag) || def.HandDamage > 0f || (held != null && held.Tool.HasTag(def.RequiredToolTag));
            if (effective)
            {
                view.PlayHit(view.transform.position - cam.transform.position);
                _ctx?.Effects?.Emit(hit.point, hit.normal, view.Feature.Kind);
                var k = view.Feature.Kind;
                _ctx?.Audio?.Play(k == FeatureKind.Tree ? SfxId.ChopWood : (k == FeatureKind.Rock || k == FeatureKind.OreDeposit) ? SfxId.HitRock : SfxId.HitSoft, hit.point);
                GameplayCamera.Shake(0.08f);
            }
            else _ctx?.Audio?.Play(SfxId.Denied, hit.point);
            net.RequestGather(view.Feature.Id, view.Feature.Chunk, slot);
        }

        // ------------------------------------------------------------------ fishing

        private void TickFishing(Camera cam, bool primaryPressed, ItemDefinition rod, int slot, PlayerNetwork net, ViewModel vm, float dt)
        {
            switch (_fishing)
            {
                case Fishing.None:
                    FishingState = "Aim at deep water and click to cast";
                    if (!primaryPressed) return;
                    var ray = new Ray(cam.transform.position, cam.transform.forward);
                    if (ray.direction.y >= -0.02f) { HudController.Instance?.ShowToast("Aim down at the water.", ToastKind.Warning); return; }
                    float t = WaterHit(ray);
                    var p = ray.origin + ray.direction * t;
                    var ws = _ctx.Generator.Sample(p.x, p.z);
                    if (t <= 0f || t > 16f || ws.Height > ws.WaterSurface - 0.4f) { HudController.Instance?.ShowToast("Cast into deeper water.", ToastKind.Warning); return; }
                    _castPoint = p;
                    _fishing = Fishing.Waiting;
                    _fishTimer = Random.Range(3f, 7f) + 0.7f; // includes the bobber's flight
                    vm?.PlaySwing(0.5f);
                    EnsureRig();
                    if (vm != null && vm.HasTip) _rig.Cast(vm.TipWorld, p);
                    _ctx.Audio?.Play(SfxId.Splash, p);
                    break;
                case Fishing.Waiting:
                    FishingState = "Waiting for a bite… (click to reel in)";
                    _fishTimer -= dt;
                    if (primaryPressed) { _fishing = Fishing.None; _rig?.ReelIn(); return; }
                    if (_fishTimer <= 0f)
                    {
                        _fishing = Fishing.Bite; _fishTimer = 1.3f;
                        _rig?.Bite();
                        _ctx.Audio?.Play(SfxId.FishBite, _castPoint);
                        _ctx.Effects?.Emit(_castPoint, Vector3.up, FeatureKind.FiberPlant);
                        GameplayCamera.Shake(0.05f);
                    }
                    break;
                case Fishing.Bite:
                    FishingState = "Bite! Click now!";
                    _fishTimer -= dt;
                    if (primaryPressed)
                    {
                        net.RequestFish(_castPoint, slot);
                        vm?.PlaySwing(0.5f);
                        _rig?.ReelIn();
                        _fishing = Fishing.None;
                    }
                    else if (_fishTimer <= 0f)
                    {
                        HudController.Instance?.ShowToast("It got away…", ToastKind.Warning);
                        _rig?.ReelIn();
                        _fishing = Fishing.None;
                    }
                    break;
            }
        }
    }
}
