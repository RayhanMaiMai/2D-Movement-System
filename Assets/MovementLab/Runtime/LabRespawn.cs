using UnityEngine;
using UnityEngine.InputSystem;

namespace Aschente.MovementLab
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LabRespawn : MonoBehaviour
    {
        [SerializeField] private Vector3 spawnPoint;
        [SerializeField] private float fallThreshold = -10f;

        private Rigidbody _body;
        private MovementMotor _motor;

        public void SetSpawnPoint(Vector3 point) => spawnPoint = point;

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _motor = GetComponent<MovementMotor>();
        }

        private void Update()
        {
            bool manualReset = !MovementTuningPanel.IsTyping &&
                               Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
            if (manualReset || transform.position.y < fallThreshold)
                ResetTrial();
        }

        public void ResetTrial()
        {
            _body.position = spawnPoint;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _motor?.ResetExperimentState();
        }
    }
}
