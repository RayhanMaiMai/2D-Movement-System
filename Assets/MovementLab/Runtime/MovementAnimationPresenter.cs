using UnityEngine;

namespace Aschente.MovementLab
{
    /// <summary>Chooses visual state from authoritative motor state; it never drives physics.</summary>
    [RequireComponent(typeof(MovementMotor))]
    public sealed class MovementAnimationPresenter : MonoBehaviour
    {
        private static readonly int SpeedNormalizedId = Animator.StringToHash("SpeedNormalized");
        private static readonly int GroundedId = Animator.StringToHash("Grounded");
        private static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");
        private static readonly int DashingId = Animator.StringToHash("Dashing");
        private static readonly int FlyingId = Animator.StringToHash("Flying");
        private static readonly int JumpStartedId = Animator.StringToHash("JumpStarted");
        private static readonly int LandedId = Animator.StringToHash("Landed");

        private enum VisualState
        {
            None,
            GroundLocomotion,
            JumpEnter,
            Fall,
            GroundFall,
            Fly,
            Dash
        }

        [Header("Bindings")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer visualSpriteRenderer;

        [Header("Presentation only")]
        [Tooltip("Enable when the unflipped source art is authored facing right.")]
        [SerializeField] private bool artFacesRightByDefault = true;
        [SerializeField, Range(0.03f, 0.08f)] private float crossFadeSeconds = 0.05f;
        [SerializeField, Range(0f, 0.5f)] private float landingVisualSeconds = 0.12f;
        [SerializeField, Range(0.01f, 0.3f)] private float fallVerticalDeadZone = 0.05f;

        private MovementMotor _motor;
        private uint _seenJumpSequence;
        private uint _seenLandingSequence;
        private uint _seenRespawnSequence;
        private VisualState _desiredState;
        private bool _jumpVisualActive;
        private float _landingVisualUntil;
        private float _respawnLocomotionUntil;
        private bool _authoredFlipX;

        public bool IsBound => animator != null && animator.runtimeAnimatorController != null;
        public string DesiredVisualState => StateName(_desiredState);
        public string CurrentAnimatorState
        {
            get
            {
                if (!IsBound || !animator.isActiveAndEnabled)
                    return animator == null ? "No Animator" : "No Controller";

                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.IsName("Base Layer.Dash")) return "Dash";
                if (state.IsName("Base Layer.Fly")) return "Fly";
                if (state.IsName("Base Layer.JumpEnter")) return "JumpEnter";
                if (state.IsName("Base Layer.Fall")) return "Fall";
                if (state.IsName("Base Layer.GroundFall")) return "GroundFall";
                if (state.IsName("Base Layer.Ground Locomotion")) return "Ground Locomotion";
                return "Unknown";
            }
        }

        private void Awake()
        {
            _motor = GetComponent<MovementMotor>();
            ResolveVisualBindings();
            SynchronizeEventCounters();
        }

        private void OnEnable()
        {
            if (_motor == null)
                _motor = GetComponent<MovementMotor>();
            _desiredState = VisualState.None;
            SynchronizeEventCounters();
        }

        private void Update()
        {
            UpdateFacing();
            if (!IsBound)
                return;

            animator.applyRootMotion = false;
            Vector3 velocity = _motor.Velocity;
            animator.SetFloat(SpeedNormalizedId,
                Mathf.Clamp01(Mathf.Abs(velocity.x) / Mathf.Max(0.001f, _motor.EffectiveMaxSpeed)));
            animator.SetBool(GroundedId, _motor.IsGrounded);
            animator.SetFloat(VerticalSpeedId, velocity.y);
            animator.SetBool(DashingId, _motor.DashActive);
            animator.SetBool(FlyingId, _motor.FlightActive);

            bool jumped = _seenJumpSequence != _motor.JumpEventSequence;
            bool landed = _seenLandingSequence != _motor.LandingEventSequence;
            bool respawned = _seenRespawnSequence != _motor.RespawnEventSequence;

            // The repaired controller is presenter-owned; triggers are cleared so stale values cannot compete.
            animator.ResetTrigger(JumpStartedId);
            animator.ResetTrigger(LandedId);

            if (respawned)
            {
                _jumpVisualActive = false;
                _landingVisualUntil = 0f;
                _respawnLocomotionUntil = Time.time + 0.1f;
                _desiredState = VisualState.None;
            }

            if (jumped)
            {
                _jumpVisualActive = true;
                _landingVisualUntil = 0f; // Buffered jump wins over a same-step landing event.
            }
            else if (landed)
            {
                _jumpVisualActive = false;
                _landingVisualUntil = Time.time + landingVisualSeconds;
            }

            if (_motor.DashActive || _motor.FlightActive)
            {
                // Higher-priority visuals make an older jump/landing one-shot stale.
                _jumpVisualActive = false;
                _landingVisualUntil = 0f;
            }
            else if (!_motor.IsGrounded && velocity.y < -fallVerticalDeadZone)
            {
                _jumpVisualActive = false;
            }

            VisualState next = SelectDesiredState(velocity.y);
            if (next != _desiredState)
            {
                _desiredState = next;
                CrossFadeToDesiredState();
            }

            SynchronizeEventCounters();
        }

        private VisualState SelectDesiredState(float verticalSpeed)
        {
            if (_motor.DashActive) return VisualState.Dash;
            if (_motor.FlightActive) return VisualState.Fly;
            if (Time.time < _respawnLocomotionUntil) return VisualState.GroundLocomotion;

            if (_motor.IsGrounded)
                return Time.time < _landingVisualUntil
                    ? VisualState.GroundFall
                    : VisualState.GroundLocomotion;

            return _jumpVisualActive && verticalSpeed >= -fallVerticalDeadZone
                ? VisualState.JumpEnter
                : VisualState.Fall;
        }

        private void CrossFadeToDesiredState()
        {
            string stateName = StateName(_desiredState);
            int fullPathHash = Animator.StringToHash("Base Layer." + stateName);
            if (animator.HasState(0, fullPathHash))
                animator.CrossFadeInFixedTime(fullPathHash, crossFadeSeconds, 0);
        }

        private void UpdateFacing()
        {
            if (visualSpriteRenderer == null)
                return;

            float facing = _motor.EffectiveFacingDirection;
            if (Mathf.Abs(facing) < 0.01f)
                return;

            bool oppositeAuthoredDirection = artFacesRightByDefault ? facing < 0f : facing > 0f;
            visualSpriteRenderer.flipX = _authoredFlipX ^ oppositeAuthoredDirection;
        }

        public void SetAnimator(Animator target)
        {
            animator = target;
            ResolveVisualBindings();
            _desiredState = VisualState.None;
        }

        private void ResolveVisualBindings()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator != null)
                animator.applyRootMotion = false;

            if (visualSpriteRenderer == null && animator != null)
                visualSpriteRenderer = animator.GetComponent<SpriteRenderer>();
            if (visualSpriteRenderer == null)
                visualSpriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualSpriteRenderer != null)
                _authoredFlipX = visualSpriteRenderer.flipX;
        }

        private void SynchronizeEventCounters()
        {
            if (_motor == null)
                return;
            _seenJumpSequence = _motor.JumpEventSequence;
            _seenLandingSequence = _motor.LandingEventSequence;
            _seenRespawnSequence = _motor.RespawnEventSequence;
        }

        private static string StateName(VisualState state)
        {
            switch (state)
            {
                case VisualState.GroundLocomotion: return "Ground Locomotion";
                case VisualState.JumpEnter: return "JumpEnter";
                case VisualState.Fall: return "Fall";
                case VisualState.GroundFall: return "GroundFall";
                case VisualState.Fly: return "Fly";
                case VisualState.Dash: return "Dash";
                default: return "None";
            }
        }
    }
}
