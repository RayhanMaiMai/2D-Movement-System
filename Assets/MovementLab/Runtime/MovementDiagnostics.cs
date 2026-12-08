using UnityEngine;
using UnityEngine.InputSystem;

namespace Aschente.MovementLab
{
    [RequireComponent(typeof(MovementMotor), typeof(MovementInputCollector))]
    public sealed class MovementDiagnostics : MonoBehaviour
    {
        private MovementMotor _motor;
        private MovementInputCollector _input;
        private MovementAnimationPresenter _animationPresenter;
        private GUIStyle _panelStyle;
        private GUIStyle _labelStyle;

        private void Awake()
        {
            _motor = GetComponent<MovementMotor>();
            _input = GetComponent<MovementInputCollector>();
            _animationPresenter = GetComponent<MovementAnimationPresenter>();
        }

        private void Update()
        {
            if (MovementTuningPanel.IsTyping)
                return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.digit1Key.wasPressedThisFrame) _motor.SelectSpeedPreset(0);
            if (keyboard.digit2Key.wasPressedThisFrame) _motor.SelectSpeedPreset(1);
            if (keyboard.digit3Key.wasPressedThisFrame) _motor.SelectSpeedPreset(2);
            if (keyboard.digit4Key.wasPressedThisFrame) _motor.SelectSpeedPreset(3);
            if (keyboard.cKey.wasPressedThisFrame) _motor.ToggleResponseMode();
            if (keyboard.digit5Key.wasPressedThisFrame) _motor.SetDashEnabled(!_motor.DashEnabled);
            if (keyboard.digit6Key.wasPressedThisFrame) _motor.SetFlightEnabled(!_motor.FlightEnabled);
        }

        private void OnGUI()
        {
            if (MovementTuningPanel.IsOpen)
                return;

            EnsureStyles();
            GUILayout.BeginArea(new Rect(16f, 54f, 475f, 570f), _panelStyle);
            GUILayout.Label("ASCHENTE — MOVEMENT LAB 04", _labelStyle);
            GUILayout.Space(6f);
            GUILayout.Label("Move: A/D or Left/Right    Jump: Space", _labelStyle);
            GUILayout.Label("Dash: Left Shift    Flight: hold F + W/S", _labelStyle);
            GUILayout.Label("Presets: 1–4    Curve: C    Dash/Flight: 5/6", _labelStyle);
            GUILayout.Space(8f);

            Vector3 velocity = _motor.Velocity;
            GUILayout.Label($"Preset: {_motor.SpeedPresetIndex + 1}  ({_motor.SpeedMultiplier:0.00}x)", _labelStyle);
            GUILayout.Label($"Effective max speed: {_motor.EffectiveMaxSpeed:0.00} u/s", _labelStyle);
            GUILayout.Label($"Velocity:  X {velocity.x,7:0.00}   Y {velocity.y,7:0.00}", _labelStyle);
            GUILayout.Label($"Mode: {_motor.ControlMode}    Vertical: {_motor.VerticalState}", _labelStyle);
            GUILayout.Label($"Motor truth: Grounded {YesNo(_motor.IsGrounded)}  Dash {YesNo(_motor.DashActive)}  Flight {YesNo(_motor.FlightActive)}", _labelStyle);
            GUILayout.Label($"Effective facing: {_motor.EffectiveFacingDirection:0}", _labelStyle);
            GUILayout.Label($"Response: {_motor.ResponseMode}", _labelStyle);
            GUILayout.Label($"Coyote remaining: {_motor.CoyoteTimeRemaining(Time.timeAsDouble):0.000} s", _labelStyle);
            GUILayout.Label($"Buffer remaining: {_input.BufferedTimeRemaining(Time.timeAsDouble, _motor.profile.jumpBufferTime):0.000} s", _labelStyle);
            GUILayout.Label($"Dash: {OnOff(_motor.DashEnabled)}  Cooldown: {_motor.DashCooldownRemaining(Time.timeAsDouble):0.000} s", _labelStyle);
            GUILayout.Label($"Active Dash/Flight: {YesNo(_motor.DashActive)} / {YesNo(_motor.FlightActive)}", _labelStyle);
            GUILayout.Label($"Pre-dash Y: {_motor.PreDashVerticalVelocity:0.00}  Interruption: {(_motor.DashInterrupted ? _motor.DashInterruptionReason : "None")}", _labelStyle);
            GUILayout.Label($"Air dash allowed: {OnOff(_motor.AirDashAllowed)}  Used: {YesNo(_motor.AirDashUsed)}", _labelStyle);
            GUILayout.Label($"Flight: {OnOff(_motor.FlightEnabled)}  Remaining: {_motor.FlightTimeRemaining:0.000} s", _labelStyle);
            GUILayout.Label($"Visual desired/current: {(_animationPresenter != null ? _animationPresenter.DesiredVisualState : "No presenter")} / {(_animationPresenter != null ? _animationPresenter.CurrentAnimatorState : "No presenter")}", _labelStyle);
            GUILayout.Label($"Jump/Land events: {_motor.JumpEventSequence} / {_motor.LandingEventSequence}", _labelStyle);
            GUILayout.Space(8f);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++)
            {
                if (GUILayout.Button($"{new[] { 0.75f, 1f, 1.25f, 1.5f }[i]:0.00}x"))
                    _motor.SelectSpeedPreset(i);
            }
            GUILayout.EndHorizontal();
            if (GUILayout.Button($"Toggle response curve ({_motor.ResponseMode})"))
                _motor.ToggleResponseMode();

            GUILayout.BeginHorizontal();
            bool dash = GUILayout.Toggle(_motor.DashEnabled, "Dash enabled");
            bool flight = GUILayout.Toggle(_motor.FlightEnabled, "Flight enabled");
            GUILayout.EndHorizontal();
            bool airDash = GUILayout.Toggle(_motor.AirDashAllowed, "Air dash allowed");
            if (dash != _motor.DashEnabled) _motor.SetDashEnabled(dash);
            if (flight != _motor.FlightEnabled) _motor.SetFlightEnabled(flight);
            if (airDash != _motor.AirDashAllowed) _motor.SetAirDashAllowed(airDash);
            GUILayout.EndArea();
        }

        private static string OnOff(bool value) => value ? "ON" : "OFF";
        private static string YesNo(bool value) => value ? "YES" : "NO";

        private void EnsureStyles()
        {
            if (_panelStyle != null)
                return;

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 12, 12),
                normal = { textColor = Color.white }
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                normal = { textColor = Color.white }
            };
        }
    }
}
