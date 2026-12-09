using UnityEngine;

namespace Riff
{
    // Eğik üstten (top-down) takip kamerası, tekerlekle zoom, vuruşta sarsıntı.
    public class TopDownCam : MonoBehaviour
    {
        public Transform target;
        public float dist = 15f, pitch = 52f, yaw;
        public float shake;
        Vector3 vel;

        public void Snap()
        {
            if (!target) return;
            transform.SetPositionAndRotation(Want(), Quaternion.Euler(pitch, yaw, 0));
        }

        Vector3 Want() => target.position + Vector3.up * 0.8f - Quaternion.Euler(pitch, yaw, 0) * Vector3.forward * dist;

        void LateUpdate()
        {
            if (!target) return;
            dist = Mathf.Clamp(dist - GameInput.Zoom * 0.01f, 8f, 26f);
            transform.position = Vector3.SmoothDamp(transform.position, Want(), ref vel, 0.15f, Mathf.Infinity, Time.unscaledDeltaTime);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            if (shake > 0)
            {
                transform.position += Random.insideUnitSphere * shake * 0.25f;
                shake = Mathf.Max(0, shake - Time.unscaledDeltaTime * 1.5f);
            }
        }
    }
}
