using UnityEngine;
using UnityEngine.InputSystem;

namespace Aschente.MovementLab
{
    /// <summary>Samples input in Update and preserves action edges until the physics motor consumes them.</summary>
    public sealed class MovementInputCollector : MonoBehaviour
    {
        public float Horizontal { get; private set; }
        public float Vertical { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool FlightHeld { get; private set; }

        private bool _hasJumpRequest;
        private bool _hasDashRequest;
        private double _jumpPressedAt;
        private double _jumpReleasedAt = double.NegativeInfinity;

        private void Update()
        {
            if (MovementTuningPanel.IsTyping)
            {
                Horizontal = 0f;
                Vertical = 0f;
                JumpHeld = false;
                FlightHeld = false;
                _hasJumpRequest = false;
                _hasDashRequest = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                Horizontal = 0f;
                Vertical = 0f;
                JumpHeld = false;
                FlightHeld = false;
                return;
            }

            float left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f;
            float right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f;
            Horizontal = right - left;

            float down = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f;
            float up = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f;
            Vertical = up - down;
            FlightHeld = keyboard.fKey.isPressed;

            if (keyboard.leftShiftKey.wasPressedThisFrame)
                _hasDashRequest = true;

            bool held = keyboard.spaceKey.isPressed;
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                // At most one request exists. A genuinely new press refreshes an older unconsumed request.
                _hasJumpRequest = true;
                _jumpPressedAt = Time.timeAsDouble;
            }

            if (keyboard.spaceKey.wasReleasedThisFrame)
                _jumpReleasedAt = Time.timeAsDouble;

            JumpHeld = held;
        }

        public bool HasBufferedJump(double now, float bufferSeconds)
        {
            if (!_hasJumpRequest)
                return false;

            if (now - _jumpPressedAt <= bufferSeconds)
                return true;

            _hasJumpRequest = false;
            return false;
        }

        public bool ConsumeJump(out bool releasedSincePress)
        {
            releasedSincePress = false;
            if (!_hasJumpRequest)
                return false;

            releasedSincePress = !JumpHeld && _jumpReleasedAt >= _jumpPressedAt;
            _hasJumpRequest = false;
            return true;
        }

        public float BufferedTimeRemaining(double now, float bufferSeconds)
        {
            return _hasJumpRequest ? Mathf.Max(0f, bufferSeconds - (float)(now - _jumpPressedAt)) : 0f;
        }

        public bool ConsumeDashRequest()
        {
            if (!_hasDashRequest)
                return false;

            _hasDashRequest = false;
            return true;
        }

        public void ClearDashRequest() => _hasDashRequest = false;
    }
}
