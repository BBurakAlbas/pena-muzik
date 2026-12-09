using UnityEngine;

namespace Riff
{
    public class Spin : MonoBehaviour
    {
        public Vector3 speed = new(0, 40f, 0);
        void Update() => transform.Rotate(speed * Time.deltaTime, Space.Self);
    }
}
