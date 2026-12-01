using TerritoryIO.Gameplay;
using UnityEngine;

namespace TerritoryIO.View
{
    /// <summary>
    /// Points out the enemy you must kill in the "Enemy against the clock" challenge:
    /// a red arrow bobbing above its head, and a red arrow at the screen edge when it is off screen.
    /// </summary>
    public class TargetMarker : MonoBehaviour
    {
        public Player Target;

        private static readonly Color Red = new Color(1f, 0.35f, 0.4f);
        private SpriteRenderer above;
        private SpriteRenderer edge;
        private float age;

        private void Awake()
        {
            above = MakeArrow("TargetArrow");
            edge = MakeArrow("TargetEdgeArrow");
        }

        private SpriteRenderer MakeArrow(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Arrow;
            sr.color = Red;
            sr.sortingOrder = 21; // above heads and prize arrows
            sr.enabled = false;
            return sr;
        }

        // After the players and the camera have moved this frame.
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (Target == null || !Target.Alive || cam == null || !cam.orthographic)
            {
                above.enabled = edge.enabled = false;
                return;
            }
            age += Time.deltaTime;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float iconSize = halfH * 0.1f;
            Vector2 camPos = cam.transform.position;
            Vector2 pos = Target.Position;

            // Arrow above the head, pointing down at it.
            above.enabled = true;
            float bob = Mathf.Sin(age * 6f) * iconSize * 0.25f;
            above.transform.position = new Vector3(pos.x, pos.y + iconSize * 1.6f + bob, 0f);
            above.transform.rotation = Quaternion.Euler(0f, 0f, -90f);
            above.transform.localScale = Vector3.one * iconSize;

            // Off screen: arrow at the screen edge pointing toward it.
            Vector2 d = pos - camPos;
            bool onScreen = Mathf.Abs(d.x) < halfW && Mathf.Abs(d.y) < halfH;
            edge.enabled = !onScreen;
            if (onScreen) return;
            float limitX = halfW - iconSize * 1.5f, limitY = halfH - iconSize * 1.5f;
            float k = Mathf.Min(limitX / Mathf.Max(0.001f, Mathf.Abs(d.x)), limitY / Mathf.Max(0.001f, Mathf.Abs(d.y)));
            Vector2 p = camPos + d * k;
            edge.transform.position = new Vector3(p.x, p.y, 0f);
            edge.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            edge.transform.localScale = Vector3.one * iconSize * 1.2f * (1f + 0.15f * Mathf.Sin(age * 8f));
        }
    }
}
