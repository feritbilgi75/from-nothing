using UnityEngine;

namespace FromNothing.Game
{
    /// <summary>Cosmetic third-person avatar for other players: speed-driven animation, swing, name tag.</summary>
    public sealed class RemoteAvatar : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int SwingId = Animator.StringToHash("Swing");

        public Animator Animator;
        public TextMesh NameTag;

        private Vector3 _lastPos;
        private float _speed;

        private void OnEnable() => _lastPos = transform.position;

        public void SetName(string n) { if (NameTag != null) NameTag.text = n; }

        public void PlaySwing() { if (Animator != null && Animator.runtimeAnimatorController != null) Animator.SetTrigger(SwingId); }

        private void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 d = transform.position - _lastPos; d.y = 0f;
            _lastPos = transform.position;
            _speed = Mathf.Lerp(_speed, d.magnitude / dt, dt * 8f);
            if (Animator != null && Animator.runtimeAnimatorController != null) Animator.SetFloat(SpeedId, _speed);
            if (NameTag != null && Camera.main != null)
                NameTag.transform.rotation = Quaternion.LookRotation(NameTag.transform.position - Camera.main.transform.position);
        }
    }
}
