using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>Smoothly follows a target on the XY plane with an orthographic camera.</summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public Transform Target;
        public float Smooth = 8f;

        private static float shakeAmount, shakeTime, shakeLength;
        private Vector3 shakeOffset;

        /// <summary>Shakes the camera for a moment (the explosion prize).</summary>
        public static void Shake(float amount, float seconds)
        {
            shakeAmount = amount;
            shakeTime = shakeLength = Mathf.Max(0.01f, seconds);
        }

        public void SnapToTarget()
        {
            shakeOffset = Vector3.zero;
            if (Target == null) return;
            var p = Target.position;
            transform.position = new Vector3(p.x, p.y, transform.position.z);
        }

        private void LateUpdate()
        {
            transform.position -= shakeOffset; // follow from the steady position
            shakeOffset = Vector3.zero;
            if (Target != null && Target.gameObject.activeInHierarchy)
            {
                Vector3 p = Target.position;
                Vector3 goal = new Vector3(p.x, p.y, transform.position.z);
                transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-Smooth * Time.deltaTime));
            }
            if (shakeTime > 0f)
            {
                shakeTime -= Time.deltaTime;
                float k = shakeAmount * Mathf.Clamp01(shakeTime / shakeLength);
                shakeOffset = new Vector3((Random.value * 2f - 1f) * k, (Random.value * 2f - 1f) * k, 0f);
                transform.position += shakeOffset;
            }
        }
    }
}
