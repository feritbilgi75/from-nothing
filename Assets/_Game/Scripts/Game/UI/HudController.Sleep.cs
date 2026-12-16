using FromNothing.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace FromNothing.Game
{
    /// <summary>
    /// Sleep presentation: lying down fades to near-black with "waiting for players x / y · [E] get up"; the host's
    /// single wake event fades back in on the next morning, applies the night to this player's vitals and stands the
    /// player up beside the bed on free ground.
    /// </summary>
    public sealed partial class HudController
    {
        private VisualElement _sleepFade;
        private Label _sleepText;
        private float _fadeTarget, _fade;
        private bool _sleepHooked;

        public bool SleepOverlayVisible => _fade > 0.5f;
        public string SleepStatusText => _sleepText != null ? _sleepText.text : null;

        private void BuildSleep()
        {
            _sleepFade = Add(_root, new VisualElement(), "fn-sleep-fade");
            _sleepFade.pickingMode = PickingMode.Ignore;
            if (_pause != null) _sleepFade.PlaceBehind(_pause); // the pause menu stays usable on top of the dark
            _sleepText = Add(_sleepFade, new Label(""), "fn-sleep-text");
            _sleepFade.style.opacity = 0f;
            _sleepFade.style.display = DisplayStyle.None;
            if (!_sleepHooked)
            {
                _sleepHooked = true;
                PlayerNetwork.SleepReply += OnSleepReply;
                WorldSync.WokeUp += OnWokeUp;
                WorldSync.Cancelled += OnSleepCancelled;
            }
        }

        private void OnSleepReply(SleepResult r)
        {
            switch (r)
            {
                case SleepResult.Ok:
                    _fadeTarget = 0.93f;
                    var bed = _player != null ? FindBed(_player.Net.SleepBed) : null;
                    if (bed != null) { _player.Motor.Teleport(bed.VisualPosition + Vector3.up * 0.25f); _player.SetLook(_player.transform.eulerAngles.y, -60f); }
                    break;
                case SleepResult.NotSleeping: _fadeTarget = 0f; break;
                case SleepResult.NotNight: ShowToast("You are not tired yet — you can sleep from 19:00 to 05:00.", ToastKind.Warning); break;
                case SleepResult.TooFarFromBed: ShowToast("Get closer to the bed.", ToastKind.Warning); break;
                case SleepResult.BedTaken: ShowToast("Someone is already sleeping there.", ToastKind.Warning); break;
                case SleepResult.Hungry: ShowToast("Too hungry to sleep — eat something first.", ToastKind.Warning); break;
                case SleepResult.Thirsty: ShowToast("Too thirsty to sleep — drink first.", ToastKind.Warning); break;
                case SleepResult.NotABed: break;
            }
        }

        private Simulation.Entity FindBed(ulong id) => Context?.Factory != null && Context.Factory.TryGet(id, out var e) ? e : null;

        private void OnWokeUp(double seconds, int day, bool mine)
        {
            if (!mine || _player == null) { if (seconds > 0) ShowToast($"The others slept through the night — Day {day}, 06:00."); return; }
            var bed = FindBed(_player.Net.SleepBed);
            _player.Net.ClearSleeping();
            _player.Vitals.ApplySleep(seconds);
            _player.Net.ReportVitals(_player.Vitals.Health, _player.Vitals.Hunger, _player.Vitals.Thirst);
            if (bed != null) _player.Motor.Teleport(SafeSpotBeside(bed));
            _player.SetLook(_player.transform.eulerAngles.y, 0f);
            _fade = 1f; _fadeTarget = 0f; // wake from black
            ShowToast($"Day {day} · 06:00 — you wake rested. ({seconds / (GameContext.DayLengthSeconds / 24f):0.#} hours slept)");
        }

        private void OnSleepCancelled()
        {
            _player?.Net.ClearSleeping();
            _fadeTarget = 0f;
            ShowToast("Morning came before everyone was asleep.");
        }

        /// <summary>Free standing spot next to the bed (tries four sides), on the terrain, not inside geometry.</summary>
        private Vector3 SafeSpotBeside(Simulation.Entity bed)
        {
            var c = bed.VisualPosition;
            var gen = Context.Generator;
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, new Vector3(1, 0, 1).normalized })
            {
                var p = c + d * 1.3f;
                p.y = Mathf.Max(gen != null ? gen.SurfaceHeight(p.x, p.z) : c.y, c.y) + 0.05f;
                if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) return p + Vector3.up * 0.1f;
            }
            return c + Vector3.up * 0.6f;
        }

        private void TickSleep(float dt)
        {
            if (_sleepFade == null) return;
            var ws = WorldSync.Instance;
            bool sleeping = _player != null && _player.Net != null && _player.Net.Sleeping;
            if (sleeping)
            {
                _fadeTarget = 0.93f;
                int now = ws != null ? ws.SleepersNow.Value : 1, need = ws != null ? Mathf.Max(1, ws.SleepersNeeded.Value) : 1;
                _sleepText.text = need > 1 || now < need
                    ? $"Waiting for players to sleep — {now}/{need}\n[{GameInput.InteractKey}] get up"
                    : $"Sleeping…\n[{GameInput.InteractKey}] get up";
            }
            else if (_fadeTarget > 0f && _fade >= _fadeTarget - 0.01f) _fadeTarget = 0f;
            if (!sleeping) _sleepText.text = "";
            _fade = Mathf.MoveTowards(_fade, _fadeTarget, dt * (_fadeTarget > _fade ? 0.9f : 0.6f)); // ~1 s to black, ~1.6 s back
            _sleepFade.style.opacity = _fade;
            _sleepFade.style.display = _fade > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
