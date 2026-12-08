using UnityEngine;

namespace Aschente.MovementLab
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(MovementInputCollector))]
    public sealed class MovementMotor : MonoBehaviour
    {
        private static readonly float[] SpeedPresets = { 0.75f, 1f, 1.25f, 1.5f };

        [Tooltip("Single source of truth for all prototype motion tuning.")]
        public MovementProfile profile = new MovementProfile();

        [Header("Live experiment selection")]
        [SerializeField, Range(0, 3)] private int speedPresetIndex = 1;
        [SerializeField] private GroundResponseMode responseMode = GroundResponseMode.Linear;

        [Header("Prototype 02 capability toggles (default baseline)")]
        [SerializeField] private bool dashEnabled;
        [SerializeField] private bool flightEnabled;
        [SerializeField] private bool airDashAllowed = true;

        [Header("Ground query")]
        [SerializeField] private LayerMask groundLayers = ~0;

        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private MovementInputCollector _input;
        private bool _grounded;
        private bool _wasGrounded;
        private bool _jumpedSinceGround;
        private bool _earlyReleaseActive;
        private double _coyoteExpiresAt = double.NegativeInfinity;

        private float _transitionStartVelocity;
        private float _transitionTargetVelocity;
        private float _transitionElapsed;
        private float _lastCurveProgress;
        private bool _transitionActive;

        private float _facingDirection;
        private bool _dashActive;
        private bool _activeDashWasAirborne;
        private float _dashDirection;
        private float _latchedDashSpeed;
        private double _dashEndsAt = double.NegativeInfinity;
        private double _dashCooldownEndsAt = double.NegativeInfinity;
        private double _dashRecoveryEndsAt = double.NegativeInfinity;
        private bool _airDashUsed;
        private float _preDashVerticalVelocity;
        private bool _dashInterrupted;
        private string _dashInterruptionReason = "None";

        private bool _flightActive;
        private float _flightTimeRemaining;
        private bool _groundProbeInitialized;
        private uint _jumpEventSequence;
        private uint _landingEventSequence;
        private uint _respawnEventSequence;

        public float SpeedMultiplier => SpeedPresets[Mathf.Clamp(speedPresetIndex, 0, SpeedPresets.Length - 1)];
        public float EffectiveMaxSpeed => profile.baseMaxSpeed * SpeedMultiplier;
        public float EffectiveDashSpeed => profile.baseDashSpeed * SpeedMultiplier;
        public int SpeedPresetIndex => speedPresetIndex;
        public GroundResponseMode ResponseMode => responseMode;
        public bool DashEnabled => dashEnabled;
        public bool FlightEnabled => flightEnabled;
        public bool AirDashAllowed => airDashAllowed;
        public bool DashActive => _dashActive;
        public bool FlightActive => _flightActive;
        public bool AirDashUsed => _airDashUsed;
        public float EffectiveFacingDirection => _dashActive ? _dashDirection : _facingDirection;
        public float PreDashVerticalVelocity => _preDashVerticalVelocity;
        public bool DashInterrupted => _dashInterrupted;
        public string DashInterruptionReason => _dashInterruptionReason;
        public float FlightTimeRemaining => _flightTimeRemaining;
        public uint JumpEventSequence => _jumpEventSequence;
        public uint LandingEventSequence => _landingEventSequence;
        public uint RespawnEventSequence => _respawnEventSequence;
        public bool IsGrounded => _grounded;
        public Vector3 Velocity => _body != null ? _body.linearVelocity : Vector3.zero;
        public string VerticalState => _grounded ? "Grounded" : Velocity.y > 0.05f ? "Rising" : "Falling";
        public string ControlMode => _dashActive ? "Dash" : _flightActive ? "Flight" :
            _grounded ? "Ground" : Velocity.y > 0.05f ? "Rise" : "Fall";

        public bool IsDashAvailable(double now)
        {
            if (!dashEnabled || _dashActive || now < _dashCooldownEndsAt)
                return false;
            if (!_grounded && (!airDashAllowed || _airDashUsed))
                return false;
            return Mathf.Abs(_input.Horizontal) >= profile.dashDirectionThreshold ||
                   !Mathf.Approximately(_facingDirection, 0f);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _capsule = GetComponent<CapsuleCollider>();
            _input = GetComponent<MovementInputCollector>();

            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _body.constraints = RigidbodyConstraints.FreezePositionZ |
                                RigidbodyConstraints.FreezeRotationX |
                                RigidbodyConstraints.FreezeRotationY |
                                RigidbodyConstraints.FreezeRotationZ;
            _flightTimeRemaining = profile.flightTimeBudget;
        }

        private void FixedUpdate()
        {
            double now = Time.timeAsDouble;

            // Deterministic order: query contacts -> update grace/landing resets -> resolve one
            // buffered jump -> consume/reject one dash edge -> Dash > Flight > baseline response
            // -> exactly one velocity assignment. OFF/OFF follows the Prototype 01 branch unchanged.
            _wasGrounded = _grounded;
            _grounded = ProbeGround();
            bool landedThisStep = _groundProbeInitialized && _grounded && !_wasGrounded;
            _groundProbeInitialized = true;
            if (landedThisStep)
                _landingEventSequence++;

            if (_grounded)
            {
                _jumpedSinceGround = false;
                _coyoteExpiresAt = double.NegativeInfinity;
                _airDashUsed = false;
                _flightActive = false;
                _flightTimeRemaining = profile.flightTimeBudget;
            }
            else if (_wasGrounded && !_jumpedSinceGround)
            {
                _coyoteExpiresAt = now + profile.coyoteTime;
            }

            if (Mathf.Abs(_input.Horizontal) >= profile.dashDirectionThreshold)
                _facingDirection = Mathf.Sign(_input.Horizontal);

            Vector3 velocity = _body.linearVelocity;
            bool hasBufferedJump = _input.HasBufferedJump(now, profile.jumpBufferTime);
            bool hasCoyote = !_jumpedSinceGround && now <= _coyoteExpiresAt;
            bool canJump = _grounded || hasCoyote;

            if (hasBufferedJump && canJump && _input.ConsumeJump(out bool releasedBeforeLaunch))
            {
                velocity.y = profile.JumpSpeed;
                _grounded = false;
                _jumpedSinceGround = true;
                _earlyReleaseActive = releasedBeforeLaunch || !_input.JumpHeld;
                _coyoteExpiresAt = double.NegativeInfinity;
                _jumpEventSequence++;
            }

            if (_dashActive && now >= _dashEndsAt)
                EndDash();

            if (!dashEnabled)
            {
                _input.ClearDashRequest();
                if (_dashActive)
                    InterruptDash("Dash disabled");
            }
            else if (_input.ConsumeDashRequest())
            {
                TryStartDash(now, velocity.y);
            }

            if (_dashActive)
            {
                _flightActive = false;
                ApplyCommittedDash(ref velocity, Time.fixedDeltaTime);
            }
            else
            {
                _flightActive = flightEnabled && !_grounded && _input.FlightHeld && _flightTimeRemaining > 0f;
                if (_flightActive)
                {
                    ApplyFlight(ref velocity, Time.fixedDeltaTime);
                    _flightTimeRemaining = Mathf.Max(0f, _flightTimeRemaining - Time.fixedDeltaTime);
                }
                else
                {
                    // This is the original Prototype 01 motion path. Keep it unchanged when abilities are off.
                    velocity.x = _grounded
                        ? CalculateGroundVelocity(velocity.x, _input.Horizontal, Time.fixedDeltaTime)
                        : CalculateAirVelocity(velocity.x, _input.Horizontal, Time.fixedDeltaTime);

                    if (!_grounded)
                    {
                        ApplyNormalGravity(ref velocity, Time.fixedDeltaTime);
                    }
                    else if (velocity.y < 0f)
                    {
                        velocity.y = 0f;
                        _earlyReleaseActive = false;
                    }
                }
            }

            _body.linearVelocity = velocity;
        }

        private void ApplyNormalGravity(ref Vector3 velocity, float dt)
        {
            if (velocity.y > 0f && !_input.JumpHeld)
                _earlyReleaseActive = true;

            float gravityMultiplier = velocity.y < 0f
                ? profile.descendingGravityMultiplier
                : _earlyReleaseActive ? profile.earlyReleaseGravityMultiplier : 1f;

            velocity.y -= profile.RiseGravity * gravityMultiplier * dt;
        }

        private void ApplyFlight(ref Vector3 velocity, float dt)
        {
            float horizontalMax = EffectiveMaxSpeed * profile.flightHorizontalSpeedMultiplier;
            float horizontalResponse = Mathf.Max(0.001f, profile.groundResponseTime);
            float horizontalAcceleration = horizontalMax / horizontalResponse;
            float horizontalTarget = _input.Horizontal * horizontalMax;
            velocity.x = Mathf.MoveTowards(velocity.x, horizontalTarget, horizontalAcceleration * dt);

            float verticalTarget = _input.Vertical * profile.flightVerticalSpeed;
            float verticalAcceleration = profile.flightVerticalSpeed /
                                         Mathf.Max(0.001f, profile.flightVerticalResponseTime);
            velocity.y = Mathf.MoveTowards(velocity.y, verticalTarget, verticalAcceleration * dt);
        }

        private void ApplyCommittedDash(ref Vector3 velocity, float dt)
        {
            velocity.y = 0f;
            Vector3 direction = Vector3.right * _dashDirection;
            float travelDistance = _latchedDashSpeed * dt;

            if (_body.SweepTest(direction, out RaycastHit hit,
                    travelDistance + Physics.defaultContactOffset, QueryTriggerInteraction.Ignore) &&
                Vector3.Dot(hit.normal, direction) < -0.5f)
            {
                velocity.x = 0f;
                InterruptDash("Wall collision");
                return;
            }

            velocity.x = _dashDirection * _latchedDashSpeed;
        }

        private void TryStartDash(double now, float currentVerticalVelocity)
        {
            if (_dashActive || now < _dashCooldownEndsAt)
                return;

            bool airborne = !_grounded;
            if (airborne && (!airDashAllowed || _airDashUsed))
                return;

            float direction = Mathf.Abs(_input.Horizontal) >= profile.dashDirectionThreshold
                ? Mathf.Sign(_input.Horizontal)
                : _facingDirection;
            if (Mathf.Approximately(direction, 0f))
                return;

            _dashActive = true;
            _activeDashWasAirborne = airborne;
            _dashDirection = direction;
            _latchedDashSpeed = profile.baseDashSpeed *
                                (EffectiveMaxSpeed / Mathf.Max(0.001f, profile.baseMaxSpeed));
            _preDashVerticalVelocity = currentVerticalVelocity;
            _dashInterrupted = false;
            _dashInterruptionReason = "None";
            _dashEndsAt = now + profile.dashDuration;
            _dashCooldownEndsAt = now + profile.dashCooldown;
            _dashRecoveryEndsAt = _dashEndsAt + profile.dashRecoveryReference;
            _transitionActive = false;

            if (airborne)
                _airDashUsed = true;
        }

        private void EndDash()
        {
            _dashActive = false;
            _activeDashWasAirborne = false;
            _transitionActive = false;
        }

        private void InterruptDash(string reason)
        {
            _dashInterrupted = true;
            _dashInterruptionReason = reason;
            EndDash();
        }

        private float CalculateGroundVelocity(float current, float input, float dt)
        {
            float maxSpeed = EffectiveMaxSpeed;
            if (Mathf.Abs(input) < 0.01f)
            {
                _transitionActive = false;
                float brake = maxSpeed * maxSpeed / (2f * Mathf.Max(0.001f, profile.groundStopDistance));
                return Mathf.MoveTowards(current, 0f, brake * dt);
            }

            float target = Mathf.Sign(input) * maxSpeed;
            if (Mathf.Abs(current) > 0.01f && Mathf.Sign(current) != Mathf.Sign(target))
            {
                _transitionActive = false;
                float brake = maxSpeed * maxSpeed / (2f * Mathf.Max(0.001f, profile.groundStopDistance));
                return Mathf.MoveTowards(current, 0f, brake * dt);
            }

            bool targetChanged = !Mathf.Approximately(target, _transitionTargetVelocity);
            bool actualVelocityWasDisturbed = !_transitionActive && !Mathf.Approximately(current, target);
            if (targetChanged || actualVelocityWasDisturbed)
                StartTransition(current, target);

            if (!_transitionActive)
                return current;

            _transitionElapsed += dt;
            float normalized = Mathf.Clamp01(_transitionElapsed / Mathf.Max(0.001f, profile.groundResponseTime));
            AnimationCurve curve = responseMode == GroundResponseMode.Linear
                ? profile.linearResponse
                : responseMode == GroundResponseMode.Eased ? profile.easedResponse : profile.customResponse;
            float curveProgress = Mathf.Clamp01(curve == null ? normalized : curve.Evaluate(normalized));
            // Prevent malformed editable curves from moving backward during a transition.
            curveProgress = Mathf.Max(_lastCurveProgress, curveProgress);
            _lastCurveProgress = curveProgress;

            float result = Mathf.Lerp(_transitionStartVelocity, _transitionTargetVelocity, curveProgress);
            if (normalized >= 1f)
                _transitionActive = false;
            return result;
        }

        private void StartTransition(float current, float target)
        {
            _transitionStartVelocity = current;
            _transitionTargetVelocity = target;
            _transitionElapsed = 0f;
            _lastCurveProgress = 0f;
            _transitionActive = true;
        }

        private float CalculateAirVelocity(float current, float input, float dt)
        {
            float scale = EffectiveMaxSpeed / 6f;
            if (Mathf.Abs(input) < 0.01f)
                return Mathf.MoveTowards(current, 0f, profile.airNeutralDeceleration * scale * dt);

            float target = Mathf.Sign(input) * EffectiveMaxSpeed;
            bool reversing = Mathf.Abs(current) > 0.01f && Mathf.Sign(current) != Mathf.Sign(target);
            float acceleration = (reversing ? profile.airReverseAcceleration : profile.airForwardAcceleration) * scale;
            return Mathf.MoveTowards(current, target, acceleration * dt);
        }

        private bool ProbeGround()
        {
            Vector3 velocity = _body.linearVelocity;
            if (velocity.y > 0.05f)
                return false;

            Bounds bounds = _capsule.bounds;
            float radius = Mathf.Max(0.01f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.92f);
            float halfSegment = Mathf.Max(0f, bounds.extents.y - radius);
            Vector3 center = bounds.center;
            Vector3 top = center + Vector3.up * halfSegment;
            Vector3 bottom = center - Vector3.up * halfSegment;
            float minGroundDot = Mathf.Cos(profile.maxGroundAngle * Mathf.Deg2Rad);

            RaycastHit[] hits = Physics.CapsuleCastAll(top, bottom, radius, Vector3.down,
                profile.groundProbeDistance, groundLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider != null && hit.collider != _capsule && hit.normal.y >= minGroundDot)
                    return true;
            }
            return false;
        }

        private void OnCollisionStay(Collision collision)
        {
            if (_body.linearVelocity.y <= 0f)
                return;

            foreach (ContactPoint contact in collision.contacts)
            {
                if (contact.normal.y < -0.5f)
                {
                    Vector3 velocity = _body.linearVelocity;
                    velocity.y = 0f;
                    _body.linearVelocity = velocity;
                    break;
                }
            }
        }

        public void SelectSpeedPreset(int index)
        {
            speedPresetIndex = Mathf.Clamp(index, 0, SpeedPresets.Length - 1);
            // No velocity assignment: only future capability and derived accelerations change.
        }

        public void ToggleResponseMode()
        {
            responseMode = responseMode == GroundResponseMode.Linear
                ? GroundResponseMode.Eased
                : GroundResponseMode.Linear;
            _transitionActive = false; // next tick starts from actual velocity, so switching is continuous.
        }

        public void SelectResponseMode(GroundResponseMode mode)
        {
            responseMode = mode;
            _transitionActive = false;
        }

        public void NotifyGroundResponseTuningChanged()
        {
            // Restart from the actual Rigidbody velocity on the next fixed tick so a duration edit cannot jump velocity.
            _transitionActive = false;
        }

        public void SetDashEnabled(bool enabled)
        {
            dashEnabled = enabled;
            if (!enabled)
            {
                _input.ClearDashRequest();
                if (_dashActive)
                    InterruptDash("Dash disabled");
            }
        }

        public void SetFlightEnabled(bool enabled)
        {
            flightEnabled = enabled;
            if (!enabled)
                _flightActive = false;
        }

        public void SetAirDashAllowed(bool allowed)
        {
            airDashAllowed = allowed;
            if (!allowed && _dashActive && _activeDashWasAirborne)
                InterruptDash("Air Dash disabled");
        }

        public float DashCooldownRemaining(double now)
        {
            return Mathf.Max(0f, (float)(_dashCooldownEndsAt - now));
        }

        public float DashRecoveryRemaining(double now)
        {
            return Mathf.Max(0f, (float)(_dashRecoveryEndsAt - now));
        }

        public void ResetExperimentState()
        {
            _dashActive = false;
            _activeDashWasAirborne = false;
            _dashEndsAt = double.NegativeInfinity;
            _dashCooldownEndsAt = double.NegativeInfinity;
            _dashRecoveryEndsAt = double.NegativeInfinity;
            _dashDirection = 0f;
            _latchedDashSpeed = 0f;
            _airDashUsed = false;
            _preDashVerticalVelocity = 0f;
            _dashInterrupted = true;
            _dashInterruptionReason = "Respawn";
            _flightActive = false;
            _flightTimeRemaining = profile.flightTimeBudget;
            _facingDirection = 0f;
            _grounded = false;
            _wasGrounded = false;
            _jumpedSinceGround = false;
            _earlyReleaseActive = false;
            _coyoteExpiresAt = double.NegativeInfinity;
            _transitionActive = false;
            _groundProbeInitialized = false;
            _respawnEventSequence++;
            _input.ClearDashRequest();
        }

        public float CoyoteTimeRemaining(double now)
        {
            return _grounded ? profile.coyoteTime : Mathf.Max(0f, (float)(_coyoteExpiresAt - now));
        }
    }
}
