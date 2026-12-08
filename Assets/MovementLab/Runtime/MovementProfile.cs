using System;
using UnityEngine;

namespace Aschente.MovementLab
{
    public enum GroundResponseMode
    {
        Linear,
        Eased,
        Custom
    }

    [Serializable]
    public sealed class MovementProfile
    {
        [Header("Horizontal capability")]
        [Tooltip("Maximum horizontal speed at the 1.00x preset, in units/second.")]
        [Min(0.1f)] public float baseMaxSpeed = 6f;

        [Tooltip("Approximate time for a stable ground acceleration transition. Curve shape can change the measured response.")]
        [Range(0.02f, 1f)] public float groundResponseTime = 0.12f;

        [Tooltip("Reference full-speed stopping distance for constant-deceleration braking.")]
        [Range(0.02f, 2f)] public float groundStopDistance = 0.277f;

        [Tooltip("Default normalized ground response. Runtime evaluation is clamped and prevented from moving backward.")]
        public AnimationCurve linearResponse = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Tooltip("Alternative response comparison. It preserves duration, but changes the trajectory through it.")]
        public AnimationCurve easedResponse = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("Runtime-editable normalized candidate. Endpoints and monotonicity are enforced by the tuning playground.")]
        public AnimationCurve customResponse = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Air steering")]
        [Tooltip("Acceleration when steering in the current travel direction at base speed.")]
        [Min(0f)] public float airForwardAcceleration = 16f;

        [Tooltip("Acceleration when opposing current horizontal travel at base speed.")]
        [Min(0f)] public float airReverseAcceleration = 12f;

        [Tooltip("Mild horizontal deceleration with no air input at base speed.")]
        [Min(0f)] public float airNeutralDeceleration = 2f;

        [Header("Jump arc (independent of speed preset)")]
        [Tooltip("Full jump height in Unity units.")]
        [Range(0.1f, 10f)] public float jumpHeight = 1.8f;

        [Tooltip("Time from launch to apex while Jump remains held.")]
        [Range(0.05f, 2f)] public float timeToApex = 0.36f;

        [Tooltip("Gravity multiplier while descending.")]
        [Range(1f, 5f)] public float descendingGravityMultiplier = 1.3f;

        [Tooltip("Rise-gravity multiplier after Jump is released. This replaces, rather than stacks with, normal rise gravity.")]
        [Range(1f, 6f)] public float earlyReleaseGravityMultiplier = 2.2f;

        [Header("Forgiveness and contacts")]
        [Tooltip("Seconds of jump grace after walking off ground.")]
        [Range(0f, 0.3f)] public float coyoteTime = 0.1f;

        [Tooltip("Seconds a new jump press waits for a valid ground opportunity.")]
        [Range(0f, 0.3f)] public float jumpBufferTime = 0.12f;

        [Tooltip("Maximum slope angle considered valid ground.")]
        [Range(0f, 75f)] public float maxGroundAngle = 50f;

        [Tooltip("Short downward capsule cast distance used to recognize stable contact.")]
        [Range(0.01f, 0.25f)] public float groundProbeDistance = 0.08f;

        [Header("Prototype 02: Dash")]
        [Tooltip("Dash speed at the 1.00x speed preset. It scales with the effective movement-speed ratio.")]
        [Min(0.1f)] public float baseDashSpeed = 12f;

        [Tooltip("Seconds of committed horizontal speed override.")]
        [Range(0.02f, 1f)] public float dashDuration = 0.2f;

        [Tooltip("Reference post-dash timing shown for evaluation; it never locks movement.")]
        [Range(0f, 1f)] public float dashRecoveryReference = 0.1f;

        [Tooltip("Seconds between accepted dash activations, measured from activation.")]
        [Range(0f, 3f)] public float dashCooldown = 0.35f;

        [Tooltip("Minimum horizontal input magnitude used to choose a fresh dash direction.")]
        [Range(0f, 1f)] public float dashDirectionThreshold = 0.1f;

        [Header("Prototype 02: Flight")]
        [Tooltip("Total seconds of active flight available until actual grounded contact.")]
        [Range(0.05f, 10f)] public float flightTimeBudget = 1f;

        [Tooltip("Flight horizontal speed as a multiplier of effective ground max speed.")]
        [Range(0f, 3f)] public float flightHorizontalSpeedMultiplier = 1f;

        [Tooltip("Maximum upward or downward flight target speed.")]
        [Min(0.1f)] public float flightVerticalSpeed = 3f;

        [Tooltip("Approximate time for vertical flight velocity to move from neutral to maximum.")]
        [Range(0.02f, 2f)] public float flightVerticalResponseTime = 0.25f;

        public float RiseGravity => 2f * jumpHeight / (timeToApex * timeToApex);
        public float JumpSpeed => 2f * jumpHeight / timeToApex;
    }
}
