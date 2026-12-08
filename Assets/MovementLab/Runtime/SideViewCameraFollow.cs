using UnityEngine;

namespace Aschente.MovementLab
{
    public sealed class SideViewCameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField, Min(0f)] private float smoothTime = 0.15f;
        [SerializeField] private Vector2 offset = new Vector2(2f, 1f);

        private Vector3 _velocity;

        public void SetTarget(Transform newTarget) => target = newTarget;

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector3 desired = new Vector3(target.position.x + offset.x, target.position.y + offset.y, -10f);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
        }
    }
}
