using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aschente.MovementLab
{
    /// <summary>Small Play Mode-only tuning playground. It edits the real motor profile and never saves source assets.</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class MovementTuningPanel : MonoBehaviour
    {
        private const int PresetVersion = 1;
        private const float PanelWidth = 540f;
        private const string PresetFolderName = "MovementLab/Presets";

        private readonly List<SavedPreset> _savedPresets = new List<SavedPreset>();
        private MovementMotor _motor;
        private MovementInputCollector _input;
        private MovementAnimationPresenter _presenter;
        private LabRespawn _respawn;
        private MovementSnapshot _baseline;
        private MovementSnapshot _workingA;
        private MovementSnapshot _workingB;
        private MovementSnapshot _appliedSnapshot;
        private Vector2 _scroll;
        private string _appliedLabel = "Original P03.1 Baseline";
        private string _presetName = "New Feel Preset";
        private string _warning = string.Empty;
        private string _deleteArmedPath;
        private int _selectedPreset = -1;
        private bool _compareNextIsB = true;
        private float _customX1;
        private float _customY1;
        private float _customX2;
        private float _customY2;
        private GUIStyle _panelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _warningStyle;

        private float _peakGroundSpeed;
        private bool _brakingMeasurementActive;
        private float _brakingStartX;
        private float _lastBrakingDistance = float.NaN;
        private float _previousHorizontal;
        private bool _jumpMeasurementActive;
        private bool _jumpMeasurementValid;
        private float _jumpStartY;
        private float _jumpMaxY;
        private float _jumpStartedAt;
        private float _jumpApexAt;
        private float _lastJumpHeight = float.NaN;
        private float _lastJumpApexTime = float.NaN;
        private uint _seenJumpSequence;
        private uint _jumpStartLandingSequence;
        private uint _seenRespawnSequence;

        public static bool IsOpen { get; private set; }
        public static bool IsTyping { get; private set; }
        public string PresetDirectory => Path.Combine(Application.persistentDataPath, PresetFolderName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToMovementLab()
        {
            MovementMotor motor = FindFirstObjectByType<MovementMotor>();
            if (motor != null && motor.GetComponent<MovementTuningPanel>() == null)
                motor.gameObject.AddComponent<MovementTuningPanel>();
        }

        private void Awake()
        {
            _motor = GetComponent<MovementMotor>();
            _input = GetComponent<MovementInputCollector>();
            _presenter = GetComponent<MovementAnimationPresenter>();
            _respawn = GetComponent<LabRespawn>();

            EnsureCustomCurve();
            ReadCustomPoints();
            _baseline = MovementSnapshot.Capture(_motor);
            _appliedSnapshot = _baseline.DeepCopy();
            _seenJumpSequence = _motor.JumpEventSequence;
            _jumpStartLandingSequence = _motor.LandingEventSequence;
            _seenRespawnSequence = _motor.RespawnEventSequence;
            LoadPresetIndex();
            IsOpen = true;
        }

        private void OnDestroy()
        {
            IsOpen = false;
            IsTyping = false;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame && !IsTyping)
            {
                IsOpen = !IsOpen;
                if (!IsOpen)
                    IsTyping = false;
            }

            UpdateMeasurements();
        }

        private void OnGUI()
        {
            EnsureStyles();
            string toggleLabel = IsOpen ? "Hide Movement Tuning  [Tab]" : "Show Movement Tuning  [Tab]";
            if (GUI.Button(new Rect(16f, 14f, 220f, 32f), toggleLabel))
            {
                IsOpen = !IsOpen;
                if (!IsOpen)
                    IsTyping = false;
            }

            if (!IsOpen)
                return;

            float width = Mathf.Min(PanelWidth, Screen.width - 24f);
            float height = Mathf.Max(200f, Screen.height - 64f);
            GUILayout.BeginArea(new Rect(12f, 52f, width, height), _panelStyle);
            GUILayout.Label("MOVEMENT TUNING — PROTOTYPE 04", _headerStyle);
            GUILayout.Label("Test whether precision, guided correction, and meaningful flow remain recognizable across configurations.", _smallStyle);
            GUILayout.Space(4f);
            DrawStatusStrip();

            _scroll = GUILayout.BeginScrollView(_scroll, false, true);
            DrawSpeedScenarios();
            DrawGroundControls();
            DrawJumpControls();
            DrawAirControls();
            DrawDashControls();
            DrawFlightControls();
            DrawCurveControls();
            DrawWorkingComparison();
            DrawSavedPresets();
            DrawDiagnostics();
            DrawMeasurements();
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_warning))
                GUILayout.Label(_warning, _warningStyle);
            GUILayout.EndArea();

            IsTyping = GUI.GetNameOfFocusedControl() == "MovementLabPresetName";
        }

        private void DrawStatusStrip()
        {
            bool dirty = !_appliedSnapshot.SemanticallyEquals(MovementSnapshot.Capture(_motor));
            GUILayout.Label($"Applied: {_appliedLabel}{(dirty ? "  • modified" : string.Empty)}", _smallStyle);
            GUILayout.Label($"Preset JSON: {PresetDirectory}", _smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restore protected P03.1 baseline"))
                ApplySnapshot(_baseline, "Original P03.1 Baseline");
            if (GUILayout.Button("Reset Trial"))
                _respawn?.ResetTrial();
            GUILayout.EndHorizontal();
        }

        private void DrawSpeedScenarios()
        {
            Section("Speed Scenarios (separate from feel presets)");
            GUILayout.BeginHorizontal();
            float[] multipliers = { 0.75f, 1f, 1.25f, 1.5f };
            for (int i = 0; i < multipliers.Length; i++)
            {
                string marker = _motor.SpeedPresetIndex == i ? "● " : string.Empty;
                if (GUILayout.Button($"{marker}{multipliers[i]:0.00}×"))
                    _motor.SelectSpeedPreset(i);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"Effective ground maximum: {_motor.EffectiveMaxSpeed:0.00} u/s", _smallStyle);
        }

        private void DrawGroundControls()
        {
            Section("Ground");
            FloatControl("Base horizontal speed", ref _motor.profile.baseMaxSpeed, 1f, 20f, 0.1f, "u/s");
            float previousResponseTime = _motor.profile.groundResponseTime;
            FloatControl("Response time", ref _motor.profile.groundResponseTime, 0.02f, 1f, 0.01f, "s");
            if (!Mathf.Approximately(previousResponseTime, _motor.profile.groundResponseTime))
                _motor.NotifyGroundResponseTuningChanged();
            FloatControl("Brake reference distance", ref _motor.profile.groundStopDistance, 0.02f, 2f, 0.01f, "u");
            GUILayout.Label("Brake distance is the full-speed constant-deceleration prediction; eased/custom acceleration curves do not redefine it.", _smallStyle);
        }

        private void DrawJumpControls()
        {
            Section("Jump & Forgiveness");
            FloatControl("Full jump height", ref _motor.profile.jumpHeight, 0.1f, 6f, 0.05f, "u");
            FloatControl("Time to apex", ref _motor.profile.timeToApex, 0.05f, 1.5f, 0.01f, "s");
            FloatControl("Early-release gravity", ref _motor.profile.earlyReleaseGravityMultiplier, 1f, 6f, 0.05f, "×");
            FloatControl("Falling gravity", ref _motor.profile.descendingGravityMultiplier, 1f, 5f, 0.05f, "×");
            FloatControl("Coyote time", ref _motor.profile.coyoteTime, 0f, 0.3f, 0.005f, "s");
            FloatControl("Jump buffer", ref _motor.profile.jumpBufferTime, 0f, 0.3f, 0.005f, "s");
            GUILayout.Label($"Derived launch: {_motor.profile.JumpSpeed:0.00} u/s   Rise gravity: {_motor.profile.RiseGravity:0.00} u/s²", _smallStyle);
        }

        private void DrawAirControls()
        {
            Section("Guided Air");
            FloatControl("Forward steering", ref _motor.profile.airForwardAcceleration, 0f, 50f, 0.5f, "u/s² @ 1×");
            FloatControl("Reverse steering", ref _motor.profile.airReverseAcceleration, 0f, 50f, 0.5f, "u/s² @ 1×");
            FloatControl("Neutral drift response", ref _motor.profile.airNeutralDeceleration, 0f, 20f, 0.25f, "u/s² @ 1×");
        }

        private void DrawDashControls()
        {
            Section("Dash");
            bool dash = GUILayout.Toggle(_motor.DashEnabled, "Dash enabled");
            if (dash != _motor.DashEnabled)
                _motor.SetDashEnabled(dash);
            bool airDash = GUILayout.Toggle(_motor.AirDashAllowed, "One air Dash allowed per airtime");
            if (airDash != _motor.AirDashAllowed)
                _motor.SetAirDashAllowed(airDash);
            FloatControl("Base Dash speed", ref _motor.profile.baseDashSpeed, 0.1f, 30f, 0.1f, "u/s");
            FloatControl("Active duration", ref _motor.profile.dashDuration, 0.02f, 1f, 0.01f, "s");
            FloatControl("Cooldown", ref _motor.profile.dashCooldown, 0f, 3f, 0.01f, "s");
            GUILayout.Label($"Effective next-Dash speed: {_motor.EffectiveDashSpeed:0.00} u/s   Active: {YesNo(_motor.DashActive)}   Available: {YesNo(_motor.IsDashAvailable(Time.timeAsDouble))}", _smallStyle);
            GUILayout.Label("Speed/duration changes do not alter an already active Dash's latched speed or end time.", _smallStyle);
        }

        private void DrawFlightControls()
        {
            Section("Flight");
            bool flight = GUILayout.Toggle(_motor.FlightEnabled, "Flight enabled");
            if (flight != _motor.FlightEnabled)
                _motor.SetFlightEnabled(flight);
            FloatControl("Flight budget", ref _motor.profile.flightTimeBudget, 0.05f, 10f, 0.05f, "s after next ground reset");
            FloatControl("Horizontal max multiplier", ref _motor.profile.flightHorizontalSpeedMultiplier, 0f, 3f, 0.05f, "× ground max");
            FloatControl("Vertical max speed", ref _motor.profile.flightVerticalSpeed, 0.1f, 10f, 0.1f, "u/s");
            FloatControl("Vertical response time", ref _motor.profile.flightVerticalResponseTime, 0.02f, 2f, 0.01f, "s");
            float horizontal = _motor.EffectiveMaxSpeed * _motor.profile.flightHorizontalSpeedMultiplier;
            GUILayout.Label($"Effective horizontal max: {horizontal:0.00} u/s   Active: {YesNo(_motor.FlightActive)}   Budget remaining: {_motor.FlightTimeRemaining:0.00} s", _smallStyle);
            GUILayout.Label("Changing total budget never refills current airborne budget; the new total applies at the next real ground reset.", _smallStyle);
        }

        private void DrawCurveControls()
        {
            Section("Ground Response Curves");
            GUILayout.BeginHorizontal();
            if (ModeButton("Linear", GroundResponseMode.Linear))
                _motor.SelectResponseMode(GroundResponseMode.Linear);
            if (ModeButton("Eased", GroundResponseMode.Eased))
                _motor.SelectResponseMode(GroundResponseMode.Eased);
            if (ModeButton("Custom", GroundResponseMode.Custom))
                _motor.SelectResponseMode(GroundResponseMode.Custom);
            GUILayout.EndHorizontal();
            GUILayout.Label("C still toggles only the original Linear ↔ Eased comparison. Select Custom here.", _smallStyle);

            float oldX1 = _customX1;
            float oldY1 = _customY1;
            float oldX2 = _customX2;
            float oldY2 = _customY2;
            FloatControl("Point 1 time", ref _customX1, 0.05f, 0.45f, 0.01f, string.Empty);
            FloatControl("Point 1 output", ref _customY1, 0f, _customY2, 0.01f, string.Empty);
            FloatControl("Point 2 time", ref _customX2, 0.55f, 0.95f, 0.01f, string.Empty);
            FloatControl("Point 2 output", ref _customY2, _customY1, 1f, 0.01f, string.Empty);
            if (!Mathf.Approximately(oldX1, _customX1) || !Mathf.Approximately(oldY1, _customY1) ||
                !Mathf.Approximately(oldX2, _customX2) || !Mathf.Approximately(oldY2, _customY2))
            {
                RebuildCustomCurve();
                _motor.SelectResponseMode(GroundResponseMode.Custom);
            }
            DrawCurvePreview(_motor.ResponseMode == GroundResponseMode.Linear
                ? _motor.profile.linearResponse
                : _motor.ResponseMode == GroundResponseMode.Eased ? _motor.profile.easedResponse : _motor.profile.customResponse);
        }

        private void DrawWorkingComparison()
        {
            Section("Working A / Working B");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Capture current → A"))
            {
                _workingA = MovementSnapshot.Capture(_motor).DeepCopy();
                _compareNextIsB = true;
                _warning = "Captured an independent Working A snapshot.";
            }
            GUI.enabled = _workingA != null;
            if (GUILayout.Button("Apply A")) ApplySnapshot(_workingA, "Working A");
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Capture current → B"))
            {
                _workingB = MovementSnapshot.Capture(_motor).DeepCopy();
                _compareNextIsB = false;
                _warning = "Captured an independent Working B snapshot.";
            }
            GUI.enabled = _workingB != null;
            if (GUILayout.Button("Apply B")) ApplySnapshot(_workingB, "Working B");
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUI.enabled = _workingA != null && _workingB != null;
            if (GUILayout.Button(_compareNextIsB ? "Compare A ↔ B: apply B" : "Compare A ↔ B: apply A"))
            {
                MovementSnapshot target = _compareNextIsB ? _workingB : _workingA;
                string label = _compareNextIsB ? "Working B" : "Working A";
                ApplySnapshot(target, label);
            }
            GUI.enabled = true;
            GUILayout.Label("A/B applies feel only. The current 1–4 speed scenario, position, velocity, cooldowns, resources, and air-Dash use are preserved.", _smallStyle);
        }

        private void DrawSavedPresets()
        {
            Section("Named Feel Presets (persistent JSON)");
            GUI.SetNextControlName("MovementLabPresetName");
            _presetName = GUILayout.TextField(_presetName, 48);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save New")) SaveNewPreset(_presetName, MovementSnapshot.Capture(_motor));
            GUI.enabled = IsSelectedPresetValid();
            if (GUILayout.Button("Update Selected")) UpdateSelectedPreset();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            for (int i = 0; i < _savedPresets.Count; i++)
            {
                bool selected = i == _selectedPreset;
                if (GUILayout.Button((selected ? "● " : "○ ") + _savedPresets[i].envelope.displayName))
                {
                    _selectedPreset = i;
                    _presetName = _savedPresets[i].envelope.displayName;
                    _deleteArmedPath = null;
                }
            }

            GUI.enabled = IsSelectedPresetValid();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Load"))
                ApplySnapshot(_savedPresets[_selectedPreset].envelope.snapshot, _savedPresets[_selectedPreset].envelope.displayName);
            if (GUILayout.Button("Duplicate")) DuplicateSelectedPreset();
            if (GUILayout.Button("Rename")) RenameSelectedPreset(_presetName);
            GUILayout.EndHorizontal();
            string deleteLabel = IsSelectedPresetValid() && _deleteArmedPath == _savedPresets[_selectedPreset].path
                ? "Confirm Delete Selected"
                : "Delete Selected";
            if (GUILayout.Button(deleteLabel)) DeleteSelectedPreset();
            GUI.enabled = true;
            if (GUILayout.Button("Rescan Preset Folder")) LoadPresetIndex();
        }

        private void DrawDiagnostics()
        {
            Section("Diagnostics");
            Vector3 velocity = _motor.Velocity;
            GUILayout.Label($"Velocity X/Y: {velocity.x:0.00} / {velocity.y:0.00} u/s   Grounded: {YesNo(_motor.IsGrounded)}   Vertical: {_motor.VerticalState}", _smallStyle);
            GUILayout.Label($"Mode: {_motor.ControlMode}   Speed scenario: {_motor.SpeedMultiplier:0.00}×   Facing: {_motor.EffectiveFacingDirection:0}", _smallStyle);
            GUILayout.Label($"Dash active/cooldown: {YesNo(_motor.DashActive)} / {_motor.DashCooldownRemaining(Time.timeAsDouble):0.000} s   Air Dash used: {YesNo(_motor.AirDashUsed)}", _smallStyle);
            GUILayout.Label($"Pre-Dash Y: {_motor.PreDashVerticalVelocity:0.00} u/s   Last interruption: {(_motor.DashInterrupted ? _motor.DashInterruptionReason : "None")}", _smallStyle);
            GUILayout.Label($"Flight active/remaining: {YesNo(_motor.FlightActive)} / {_motor.FlightTimeRemaining:0.000} s", _smallStyle);
            GUILayout.Label($"Coyote/Buffer remaining: {_motor.CoyoteTimeRemaining(Time.timeAsDouble):0.000} / {_input.BufferedTimeRemaining(Time.timeAsDouble, _motor.profile.jumpBufferTime):0.000} s", _smallStyle);
            GUILayout.Label($"Animator desired/current: {(_presenter != null ? _presenter.DesiredVisualState : "No presenter")} / {(_presenter != null ? _presenter.CurrentAnimatorState : "No presenter")}", _smallStyle);
        }

        private void DrawMeasurements()
        {
            Section("Design vs Observed");
            GUILayout.Label($"Ground max — configured/effective: {_motor.profile.baseMaxSpeed:0.00} / {_motor.EffectiveMaxSpeed:0.00} u/s   observation peak: {Measured(_peakGroundSpeed, "u/s")}", _smallStyle);
            GUILayout.Label($"Full-speed stop — prediction: {_motor.profile.groundStopDistance:0.000} u   last observation: {Measured(_lastBrakingDistance, "u")}", _smallStyle);
            GUILayout.Label($"Free jump — targets: {_motor.profile.jumpHeight:0.00} u / {_motor.profile.timeToApex:0.000} s   last completed observation: {MeasuredPair(_lastJumpHeight, "u", _lastJumpApexTime, "s")}", _smallStyle);
            GUILayout.Label("Predictions come from configured formulas; observations are simple valid-run samples and are not acceptance measurements.", _smallStyle);
            if (GUILayout.Button("Clear Measurements")) ClearMeasurements();
        }

        private bool ModeButton(string label, GroundResponseMode mode)
        {
            return GUILayout.Button((_motor.ResponseMode == mode ? "● " : string.Empty) + label);
        }

        private void FloatControl(string label, ref float value, float minimum, float maximum, float step, string unit)
        {
            minimum = Safe(minimum, 0f);
            maximum = Mathf.Max(minimum, Safe(maximum, minimum));
            value = Mathf.Clamp(Safe(value, minimum), minimum, maximum);
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _smallStyle, GUILayout.Width(174f));
            if (GUILayout.Button("−", GUILayout.Width(28f))) value -= step;
            value = GUILayout.HorizontalSlider(value, minimum, maximum, GUILayout.MinWidth(130f));
            if (GUILayout.Button("+", GUILayout.Width(28f))) value += step;
            value = Mathf.Clamp(Safe(value, minimum), minimum, maximum);
            GUILayout.Label($"{value:0.###} {unit}", _smallStyle, GUILayout.Width(88f));
            GUILayout.EndHorizontal();
        }

        private void DrawCurvePreview(AnimationCurve curve)
        {
            Rect rect = GUILayoutUtility.GetRect(100f, 110f, GUILayout.ExpandWidth(true));
            GUI.Box(rect, GUIContent.none);
            Rect inner = new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f);
            for (int i = 0; i <= 64; i++)
            {
                float t = i / 64f;
                float y = Mathf.Clamp01(curve == null ? t : curve.Evaluate(t));
                GUI.DrawTexture(new Rect(inner.x + t * inner.width - 1f, inner.yMax - y * inner.height - 1f, 3f, 3f), Texture2D.whiteTexture);
            }
        }

        private void UpdateMeasurements()
        {
            Vector3 velocity = _motor.Velocity;
            bool validGround = _motor.IsGrounded && !_motor.DashActive && !_motor.FlightActive;
            if (validGround)
                _peakGroundSpeed = Mathf.Max(_peakGroundSpeed, Mathf.Abs(velocity.x));

            bool inputNeutral = Mathf.Abs(_input.Horizontal) < 0.01f;
            if (!_brakingMeasurementActive && validGround && inputNeutral &&
                Mathf.Abs(_previousHorizontal) >= 0.01f && Mathf.Abs(velocity.x) >= _motor.EffectiveMaxSpeed * 0.95f)
            {
                _brakingMeasurementActive = true;
                _brakingStartX = transform.position.x;
            }
            if (_brakingMeasurementActive)
            {
                if (!validGround || !inputNeutral)
                    _brakingMeasurementActive = false;
                else if (Mathf.Abs(velocity.x) <= 0.05f)
                {
                    _lastBrakingDistance = Mathf.Abs(transform.position.x - _brakingStartX);
                    _brakingMeasurementActive = false;
                }
            }
            _previousHorizontal = _input.Horizontal;

            if (_motor.JumpEventSequence != _seenJumpSequence)
            {
                _seenJumpSequence = _motor.JumpEventSequence;
                _jumpMeasurementActive = true;
                _jumpMeasurementValid = true;
                _jumpStartY = transform.position.y;
                _jumpMaxY = _jumpStartY;
                _jumpStartedAt = Time.time;
                _jumpApexAt = float.NaN;
                _jumpStartLandingSequence = _motor.LandingEventSequence;
            }
            if (_jumpMeasurementActive)
            {
                _jumpMaxY = Mathf.Max(_jumpMaxY, transform.position.y);
                if (_motor.DashActive || _motor.FlightActive)
                    _jumpMeasurementValid = false;
                if (float.IsNaN(_jumpApexAt) && velocity.y <= 0f)
                    _jumpApexAt = Time.time;
                if (_motor.LandingEventSequence != _jumpStartLandingSequence)
                {
                    if (_jumpMeasurementValid && !float.IsNaN(_jumpApexAt))
                    {
                        _lastJumpHeight = Mathf.Max(0f, _jumpMaxY - _jumpStartY);
                        _lastJumpApexTime = Mathf.Max(0f, _jumpApexAt - _jumpStartedAt);
                    }
                    _jumpMeasurementActive = false;
                }
            }
            if (_motor.RespawnEventSequence != _seenRespawnSequence)
            {
                _seenRespawnSequence = _motor.RespawnEventSequence;
                _brakingMeasurementActive = false;
                _jumpMeasurementActive = false;
            }
        }

        private void ClearMeasurements()
        {
            _peakGroundSpeed = 0f;
            _lastBrakingDistance = float.NaN;
            _lastJumpHeight = float.NaN;
            _lastJumpApexTime = float.NaN;
            _brakingMeasurementActive = false;
            _jumpMeasurementActive = false;
        }

        private void ApplySnapshot(MovementSnapshot snapshot, string label)
        {
            if (snapshot == null)
                return;
            snapshot.DeepCopy().ApplyTo(_motor);
            EnsureCustomCurve();
            ReadCustomPoints();
            _appliedSnapshot = MovementSnapshot.Capture(_motor);
            _appliedLabel = label;
            if (label == "Working A") _compareNextIsB = true;
            if (label == "Working B") _compareNextIsB = false;
            _warning = $"Applied {label}. Position, velocity, cooldowns, resources, and air-Dash use were preserved.";
        }

        private void EnsureCustomCurve()
        {
            if (_motor.profile.customResponse == null || _motor.profile.customResponse.length < 2)
                _motor.profile.customResponse = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }

        private void ReadCustomPoints()
        {
            AnimationCurve curve = _motor.profile.customResponse;
            _customX1 = 0.33f;
            _customX2 = 0.67f;
            _customY1 = Mathf.Clamp01(curve.Evaluate(_customX1));
            _customY2 = Mathf.Clamp(_motor.profile.customResponse.Evaluate(_customX2), _customY1, 1f);
            Keyframe[] keys = curve.keys;
            if (keys.Length >= 4)
            {
                _customX1 = Mathf.Clamp(keys[1].time, 0.05f, 0.45f);
                _customX2 = Mathf.Clamp(keys[keys.Length - 2].time, 0.55f, 0.95f);
                _customY1 = Mathf.Clamp01(keys[1].value);
                _customY2 = Mathf.Clamp(keys[keys.Length - 2].value, _customY1, 1f);
            }
            RebuildCustomCurve();
        }

        private void RebuildCustomCurve()
        {
            _customX1 = Mathf.Clamp(Safe(_customX1, 0.33f), 0.05f, 0.45f);
            _customX2 = Mathf.Clamp(Safe(_customX2, 0.67f), 0.55f, 0.95f);
            _customY1 = Mathf.Clamp01(Safe(_customY1, 0.33f));
            _customY2 = Mathf.Clamp(Safe(_customY2, 0.67f), _customY1, 1f);
            _motor.profile.customResponse = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 0f),
                new Keyframe(_customX1, _customY1, 0f, 0f),
                new Keyframe(_customX2, _customY2, 0f, 0f),
                new Keyframe(1f, 1f, 0f, 0f));
        }

        private void LoadPresetIndex()
        {
            _savedPresets.Clear();
            _selectedPreset = -1;
            string firstProblem = null;
            try
            {
                Directory.CreateDirectory(PresetDirectory);
                string[] files = Directory.GetFiles(PresetDirectory, "*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                foreach (string path in files)
                {
                    try
                    {
                        PresetEnvelope envelope = JsonUtility.FromJson<PresetEnvelope>(File.ReadAllText(path));
                        if (envelope == null || envelope.version != PresetVersion || envelope.snapshot == null ||
                            string.IsNullOrWhiteSpace(envelope.displayName))
                            throw new InvalidDataException("unsupported or incomplete preset data");
                        _savedPresets.Add(new SavedPreset(path, envelope));
                    }
                    catch (Exception exception)
                    {
                        if (firstProblem == null)
                            firstProblem = $"Skipped {Path.GetFileName(path)}: {exception.Message}";
                    }
                }
                _warning = firstProblem ?? $"Loaded {_savedPresets.Count} named preset(s).";
            }
            catch (Exception exception)
            {
                _warning = $"Preset folder unavailable: {exception.Message}";
            }
        }

        private void SaveNewPreset(string requestedName, MovementSnapshot snapshot)
        {
            string displayName = SanitizeName(requestedName);
            if (string.IsNullOrEmpty(displayName))
            {
                _warning = "Enter a preset name containing letters, numbers, spaces, '-' or '_'.";
                return;
            }
            string path = Path.Combine(PresetDirectory, displayName + ".json");
            if (File.Exists(path))
            {
                _warning = "A preset with that filename already exists. Select it and use Update Selected.";
                return;
            }
            if (WritePreset(path, new PresetEnvelope(displayName, snapshot.DeepCopy())))
            {
                LoadPresetIndex();
                SelectByPath(path);
            }
        }

        private void UpdateSelectedPreset()
        {
            if (!IsSelectedPresetValid()) return;
            SavedPreset selected = _savedPresets[_selectedPreset];
            if (!WritePreset(selected.path, new PresetEnvelope(selected.envelope.displayName, MovementSnapshot.Capture(_motor))))
                return;
            string path = selected.path;
            LoadPresetIndex();
            SelectByPath(path);
        }

        private void DuplicateSelectedPreset()
        {
            if (!IsSelectedPresetValid()) return;
            string baseName = _savedPresets[_selectedPreset].envelope.displayName + " Copy";
            string candidate = baseName;
            int suffix = 2;
            while (File.Exists(Path.Combine(PresetDirectory, SanitizeName(candidate) + ".json")))
                candidate = baseName + " " + suffix++;
            SaveNewPreset(candidate, _savedPresets[_selectedPreset].envelope.snapshot);
        }

        private void RenameSelectedPreset(string requestedName)
        {
            if (!IsSelectedPresetValid()) return;
            string name = SanitizeName(requestedName);
            if (string.IsNullOrEmpty(name))
            {
                _warning = "The rename is empty after filename sanitization.";
                return;
            }
            SavedPreset selected = _savedPresets[_selectedPreset];
            string destination = Path.Combine(PresetDirectory, name + ".json");
            if (!string.Equals(selected.path, destination, StringComparison.OrdinalIgnoreCase) && File.Exists(destination))
            {
                _warning = "Rename stopped: that preset filename already exists.";
                return;
            }
            try
            {
                PresetEnvelope renamed = new PresetEnvelope(name, selected.envelope.snapshot.DeepCopy());
                if (!WritePreset(destination, renamed))
                    return;
                if (!string.Equals(selected.path, destination, StringComparison.OrdinalIgnoreCase))
                    File.Delete(selected.path);
                LoadPresetIndex();
                SelectByPath(destination);
            }
            catch (Exception exception)
            {
                _warning = $"Rename failed without changing the active motor: {exception.Message}";
            }
        }

        private void DeleteSelectedPreset()
        {
            if (!IsSelectedPresetValid()) return;
            string path = _savedPresets[_selectedPreset].path;
            if (_deleteArmedPath != path)
            {
                _deleteArmedPath = path;
                _warning = "Deletion armed. Click Confirm Delete Selected to remove only this JSON file.";
                return;
            }
            try
            {
                File.Delete(path);
                _deleteArmedPath = null;
                LoadPresetIndex();
            }
            catch (Exception exception)
            {
                _warning = $"Delete failed: {exception.Message}";
            }
        }

        private bool WritePreset(string path, PresetEnvelope envelope)
        {
            try
            {
                Directory.CreateDirectory(PresetDirectory);
                string temporary = path + ".tmp";
                string backup = path + ".bak";
                File.WriteAllText(temporary, JsonUtility.ToJson(envelope, true));
                if (File.Exists(path))
                {
                    File.Replace(temporary, path, backup, true);
                    if (File.Exists(backup)) File.Delete(backup);
                }
                else
                {
                    File.Move(temporary, path);
                }
                _warning = $"Saved {envelope.displayName}.";
                return true;
            }
            catch (Exception exception)
            {
                _warning = $"Preset save failed; source assets were not changed: {exception.Message}";
                return false;
            }
        }

        private void SelectByPath(string path)
        {
            for (int i = 0; i < _savedPresets.Count; i++)
            {
                if (string.Equals(_savedPresets[i].path, path, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedPreset = i;
                    _presetName = _savedPresets[i].envelope.displayName;
                    return;
                }
            }
        }

        private bool IsSelectedPresetValid()
        {
            return _selectedPreset >= 0 && _selectedPreset < _savedPresets.Count;
        }

        private static string SanitizeName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            char[] source = value.Trim().ToCharArray();
            char[] result = new char[Mathf.Min(48, source.Length)];
            int count = 0;
            for (int i = 0; i < source.Length && count < result.Length; i++)
            {
                char character = source[i];
                if (char.IsLetterOrDigit(character) || character == ' ' || character == '-' || character == '_')
                    result[count++] = character;
            }
            return new string(result, 0, count).Trim().TrimEnd('.');
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null) return;
            _panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10) };
            _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
            _warningStyle = new GUIStyle(_smallStyle) { normal = { textColor = new Color(1f, 0.8f, 0.25f) } };
        }

        private void Section(string title)
        {
            GUILayout.Space(9f);
            GUILayout.Label(title, _headerStyle);
        }

        private static float Safe(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        }

        private static string YesNo(bool value) => value ? "YES" : "NO";
        private static string Measured(float value, string unit) =>
            float.IsNaN(value) || value <= 0f ? "Not measured" : $"{value:0.###} {unit}";
        private static string MeasuredPair(float first, string firstUnit, float second, string secondUnit) =>
            float.IsNaN(first) || float.IsNaN(second) ? "Not measured" : $"{first:0.###} {firstUnit} / {second:0.###} {secondUnit}";

        [Serializable]
        private sealed class PresetEnvelope
        {
            public int version = PresetVersion;
            public string displayName;
            public MovementSnapshot snapshot;

            public PresetEnvelope(string name, MovementSnapshot value)
            {
                displayName = name;
                snapshot = value;
            }
        }

        private sealed class SavedPreset
        {
            public readonly string path;
            public readonly PresetEnvelope envelope;

            public SavedPreset(string filePath, PresetEnvelope value)
            {
                path = filePath;
                envelope = value;
            }
        }

        [Serializable]
        private sealed class MovementSnapshot
        {
            public float baseMaxSpeed;
            public float groundResponseTime;
            public float groundStopDistance;
            public CurveData linearResponse;
            public CurveData easedResponse;
            public CurveData customResponse;
            public float airForwardAcceleration;
            public float airReverseAcceleration;
            public float airNeutralDeceleration;
            public float jumpHeight;
            public float timeToApex;
            public float descendingGravityMultiplier;
            public float earlyReleaseGravityMultiplier;
            public float coyoteTime;
            public float jumpBufferTime;
            public float maxGroundAngle;
            public float groundProbeDistance;
            public float baseDashSpeed;
            public float dashDuration;
            public float dashRecoveryReference;
            public float dashCooldown;
            public float dashDirectionThreshold;
            public float flightTimeBudget;
            public float flightHorizontalSpeedMultiplier;
            public float flightVerticalSpeed;
            public float flightVerticalResponseTime;
            public bool dashEnabled;
            public bool flightEnabled;
            public bool airDashAllowed;
            public int responseMode;

            public static MovementSnapshot Capture(MovementMotor motor)
            {
                MovementProfile profile = motor.profile;
                return new MovementSnapshot
                {
                    baseMaxSpeed = profile.baseMaxSpeed,
                    groundResponseTime = profile.groundResponseTime,
                    groundStopDistance = profile.groundStopDistance,
                    linearResponse = CurveData.Capture(profile.linearResponse),
                    easedResponse = CurveData.Capture(profile.easedResponse),
                    customResponse = CurveData.Capture(profile.customResponse),
                    airForwardAcceleration = profile.airForwardAcceleration,
                    airReverseAcceleration = profile.airReverseAcceleration,
                    airNeutralDeceleration = profile.airNeutralDeceleration,
                    jumpHeight = profile.jumpHeight,
                    timeToApex = profile.timeToApex,
                    descendingGravityMultiplier = profile.descendingGravityMultiplier,
                    earlyReleaseGravityMultiplier = profile.earlyReleaseGravityMultiplier,
                    coyoteTime = profile.coyoteTime,
                    jumpBufferTime = profile.jumpBufferTime,
                    maxGroundAngle = profile.maxGroundAngle,
                    groundProbeDistance = profile.groundProbeDistance,
                    baseDashSpeed = profile.baseDashSpeed,
                    dashDuration = profile.dashDuration,
                    dashRecoveryReference = profile.dashRecoveryReference,
                    dashCooldown = profile.dashCooldown,
                    dashDirectionThreshold = profile.dashDirectionThreshold,
                    flightTimeBudget = profile.flightTimeBudget,
                    flightHorizontalSpeedMultiplier = profile.flightHorizontalSpeedMultiplier,
                    flightVerticalSpeed = profile.flightVerticalSpeed,
                    flightVerticalResponseTime = profile.flightVerticalResponseTime,
                    dashEnabled = motor.DashEnabled,
                    flightEnabled = motor.FlightEnabled,
                    airDashAllowed = motor.AirDashAllowed,
                    responseMode = (int)motor.ResponseMode
                };
            }

            public void ApplyTo(MovementMotor motor)
            {
                MovementProfile profile = motor.profile;
                profile.baseMaxSpeed = Clamp(baseMaxSpeed, 1f, 20f, 6f);
                profile.groundResponseTime = Clamp(groundResponseTime, 0.02f, 1f, 0.12f);
                profile.groundStopDistance = Clamp(groundStopDistance, 0.02f, 2f, 0.277f);
                profile.customResponse = customResponse == null ? AnimationCurve.Linear(0f, 0f, 1f, 1f) : customResponse.ToMonotonicCurve();
                profile.airForwardAcceleration = Clamp(airForwardAcceleration, 0f, 50f, 16f);
                profile.airReverseAcceleration = Clamp(airReverseAcceleration, 0f, 50f, 12f);
                profile.airNeutralDeceleration = Clamp(airNeutralDeceleration, 0f, 20f, 2f);
                profile.jumpHeight = Clamp(jumpHeight, 0.1f, 6f, 1.8f);
                profile.timeToApex = Clamp(timeToApex, 0.05f, 1.5f, 0.36f);
                profile.descendingGravityMultiplier = Clamp(descendingGravityMultiplier, 1f, 5f, 1.3f);
                profile.earlyReleaseGravityMultiplier = Clamp(earlyReleaseGravityMultiplier, 1f, 6f, 2.2f);
                profile.coyoteTime = Clamp(coyoteTime, 0f, 0.3f, 0.1f);
                profile.jumpBufferTime = Clamp(jumpBufferTime, 0f, 0.3f, 0.12f);
                profile.maxGroundAngle = Clamp(maxGroundAngle, 0f, 75f, 50f);
                profile.groundProbeDistance = Clamp(groundProbeDistance, 0.01f, 0.25f, 0.08f);
                profile.baseDashSpeed = Clamp(baseDashSpeed, 0.1f, 30f, 12f);
                profile.dashDuration = Clamp(dashDuration, 0.02f, 1f, 0.2f);
                profile.dashRecoveryReference = Clamp(dashRecoveryReference, 0f, 1f, 0.1f);
                profile.dashCooldown = Clamp(dashCooldown, 0f, 3f, 0.35f);
                profile.dashDirectionThreshold = Clamp(dashDirectionThreshold, 0f, 1f, 0.1f);
                profile.flightTimeBudget = Clamp(flightTimeBudget, 0.05f, 10f, 1f);
                profile.flightHorizontalSpeedMultiplier = Clamp(flightHorizontalSpeedMultiplier, 0f, 3f, 1f);
                profile.flightVerticalSpeed = Clamp(flightVerticalSpeed, 0.1f, 10f, 3f);
                profile.flightVerticalResponseTime = Clamp(flightVerticalResponseTime, 0.02f, 2f, 0.25f);
                motor.SetDashEnabled(dashEnabled);
                motor.SetFlightEnabled(flightEnabled);
                motor.SetAirDashAllowed(airDashAllowed);
                GroundResponseMode mode = responseMode >= 0 && responseMode <= (int)GroundResponseMode.Custom
                    ? (GroundResponseMode)responseMode
                    : GroundResponseMode.Linear;
                motor.SelectResponseMode(mode);
            }

            public MovementSnapshot DeepCopy()
            {
                return JsonUtility.FromJson<MovementSnapshot>(JsonUtility.ToJson(this));
            }

            public bool SemanticallyEquals(MovementSnapshot other)
            {
                return other != null && JsonUtility.ToJson(this) == JsonUtility.ToJson(other);
            }

            private static float Clamp(float value, float minimum, float maximum, float fallback)
            {
                if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
                return Mathf.Clamp(value, minimum, maximum);
            }
        }

        [Serializable]
        private sealed class CurveData
        {
            public CurveKeyData[] keys;

            public static CurveData Capture(AnimationCurve curve)
            {
                Keyframe[] source = curve == null ? Array.Empty<Keyframe>() : curve.keys;
                CurveKeyData[] result = new CurveKeyData[source.Length];
                for (int i = 0; i < source.Length; i++)
                    result[i] = new CurveKeyData(source[i]);
                return new CurveData { keys = result };
            }

            public AnimationCurve ToMonotonicCurve()
            {
                List<CurveKeyData> valid = new List<CurveKeyData>();
                if (keys != null)
                {
                    foreach (CurveKeyData key in keys)
                    {
                        if (key != null && IsFinite(key.time) && IsFinite(key.value))
                            valid.Add(key);
                    }
                }
                valid.Sort((left, right) => left.time.CompareTo(right.time));
                List<Keyframe> rebuilt = new List<Keyframe> { new Keyframe(0f, 0f, 0f, 0f) };
                float lastTime = 0f;
                float lastValue = 0f;
                foreach (CurveKeyData key in valid)
                {
                    float time = Mathf.Clamp01(key.time);
                    if (time <= 0f || time >= 1f || time <= lastTime + 0.0001f) continue;
                    float value = Mathf.Clamp(key.value, lastValue, 1f);
                    rebuilt.Add(new Keyframe(time, value, 0f, 0f));
                    lastTime = time;
                    lastValue = value;
                }
                rebuilt.Add(new Keyframe(1f, 1f, 0f, 0f));
                return new AnimationCurve(rebuilt.ToArray());
            }

            private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        }

        [Serializable]
        private sealed class CurveKeyData
        {
            public float time;
            public float value;
            public float inTangent;
            public float outTangent;
            public float inWeight;
            public float outWeight;
            public int weightedMode;

            public CurveKeyData(Keyframe key)
            {
                time = key.time;
                value = key.value;
                inTangent = key.inTangent;
                outTangent = key.outTangent;
                inWeight = key.inWeight;
                outWeight = key.outWeight;
                weightedMode = (int)key.weightedMode;
            }
        }
    }
}
