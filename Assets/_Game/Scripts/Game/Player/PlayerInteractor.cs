using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.World;
using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>
    /// Context-sensitive interaction: finds the looked-at feature, builds the prompt, runs tool swings and sends
    /// gather intentions to the host. Immediate local feedback is cosmetic only; the host decides outcomes.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        public float Reach = 3.3f;
        public float SwingDuration = 0.62f;
        public float ImpactTime = 0.27f;
        public LayerMask Mask = ~(1 << 2);

        public FeatureView Target { get; private set; }
        public string Prompt { get; private set; }
        public string PromptKey { get; private set; }
        /// <summary>0..1 remaining health of the target if it has been damaged, else -1.</summary>
        public float TargetHealth01 { get; private set; } = -1f;
        public bool Swinging => _swingTimer > 0f;

        private float _swingTimer;
        private bool _impactDone;
        private GameContext _ctx;

        public void Tick(Camera cam, bool primaryHeld, bool interactPressed, ItemDefinition held, int slot, PlayerNetwork net, ViewModel viewModel, float dt)
        {
            _ctx ??= GameContext.Current;
            FindTarget(cam, held);

            if (_swingTimer > 0f)
            {
                _swingTimer -= dt;
                if (!_impactDone && SwingDuration - _swingTimer >= ImpactTime)
                {
                    _impactDone = true;
                    Impact(cam, held, slot, net);
                }
            }

            var def = Target != null ? Target.Definition : null;
            _pickupCooldown -= dt;
            if (def != null && def.Interaction == NodeInteraction.Pickup && interactPressed)
            {
                net.RequestGather(Target.Feature.Id, Target.Feature.Chunk, slot);
                _pickupCooldown = 0.25f;
            }
            else if (primaryHeld && _swingTimer <= 0f)
            {
                if (def != null && def.Interaction == NodeInteraction.Pickup)
                {
                    // Clicking a loose item picks it up as well (more forgiving for new players).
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

        private float _pickupCooldown;

        private void FindTarget(Camera cam, ItemDefinition held)
        {
            Target = null; Prompt = null; PromptKey = null; TargetHealth01 = -1f;
            if (cam == null) return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.SphereCast(ray, 0.12f, out var hit, Reach, Mask, QueryTriggerInteraction.Ignore)) return;
            var view = hit.collider.GetComponentInParent<FeatureView>();
            if (view == null || view.Definition == null || view.ShowingDepleted) return;
            Target = view;
            var def = view.Definition;
            if (def.Interaction == NodeInteraction.Pickup) { PromptKey = "E"; Prompt = $"{def.Verb} {def.DisplayName}"; }
            else if (!string.IsNullOrEmpty(def.RequiredToolTag) && def.HandDamage <= 0f && (held == null || !held.Tool.HasTag(def.RequiredToolTag)))
            {
                PromptKey = null;
                Prompt = $"{def.DisplayName} · needs {Article(def.RequiredToolTag)}";
            }
            else { PromptKey = "LMB"; Prompt = $"{def.Verb} {def.DisplayName}"; }

            if (_ctx != null && _ctx.WorldState != null && _ctx.WorldState.TryGet(view.Feature.Id, out var st) && !st.Depleted)
                TargetHealth01 = Mathf.Clamp01(st.Health / def.MaxHealth);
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
            if (view == null || view.Definition == null || view.ShowingDepleted)
            {
                _ctx?.Audio?.Play(SfxId.HitSoft, hit.point);
                return;
            }
            var def = view.Definition;
            bool effective = string.IsNullOrEmpty(def.RequiredToolTag) || def.HandDamage > 0f || (held != null && held.Tool.HasTag(def.RequiredToolTag));
            if (effective)
            {
                view.PlayHit(view.transform.position - cam.transform.position);
                _ctx?.Effects?.Emit(hit.point, hit.normal, view.Feature.Kind);
                _ctx?.Audio?.Play(view.Feature.Kind == FeatureKind.Tree ? SfxId.ChopWood : view.Feature.Kind == FeatureKind.Rock ? SfxId.HitRock : SfxId.HitSoft, hit.point);
                GameplayCamera.Shake(0.08f);
            }
            else _ctx?.Audio?.Play(SfxId.Denied, hit.point);
            net.RequestGather(view.Feature.Id, view.Feature.Chunk, slot);
        }
    }
}
