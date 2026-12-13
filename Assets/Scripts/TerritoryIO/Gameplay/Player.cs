using System.Collections.Generic;
using TerritoryIO.View;
using UnityEngine;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// One player head. Moves freely: a continuous Position and a Heading that turns at a limited
    /// rate, so it can drive curves and circles. The rules still run on the grid: whenever the head
    /// crosses into a new cell, GameManager processes that cell (trail, capture, collisions).
    /// </summary>
    public class Player : MonoBehaviour
    {
        public int Id { get; private set; }
        public string DisplayName { get; private set; }
        public Color32 Color { get; private set; }
        public bool IsHuman { get; private set; }
        public IPlayerBrain Brain { get; private set; }

        /// <summary>Cells per second.</summary>
        public float Speed;
        /// <summary>Degrees per second.</summary>
        public float TurnRate;

        public Vector2 Position;          // world position (1 unit = 1 cell)
        public Vector2 Heading = Vector2.right; // unit vector
        public Vector2Int Cell;           // grid cell the head is in
        public readonly List<Vector2Int> Trail = new List<Vector2Int>();
        /// <summary>When each Trail cell was laid (GameManager.RoundTime), same order as Trail.</summary>
        public readonly List<float> TrailTimes = new List<float>();
        /// <summary>Supernova Challenge: the drawn trail line only keeps its last this-many seconds (0 = whole trail).</summary>
        public float TrailMaxAge;
        private readonly List<float> lineTimes = new List<float>();

        public bool Alive { get; private set; }
        public int Kills;
        public float BestPercent;
        /// <summary>Seconds of crown mode left (0 = no crown). Kills during crown mode take the victim's land.</summary>
        public float CrownTimeLeft { get; private set; }
        public bool HasCrown => CrownTimeLeft > 0f;
        private SpriteRenderer crownIcon;
        /// <summary>Seconds of nitro left (0 = none). Nitro = high speed; the first enemy touched loses everything to you.</summary>
        public float NitroTimeLeft { get; private set; }
        public bool HasNitro => NitroTimeLeft > 0f;
        private SpriteRenderer nitroIcon;
        /// <summary>Seconds of ghost left (0 = none). A ghost blinks, its trail can't be cut and heads pass through it.</summary>
        public float GhostTimeLeft { get; private set; }
        public bool HasGhost => GhostTimeLeft > 0f;

        private Transform visual;
        private LineRenderer trailLine;
        private readonly List<Vector3> linePoints = new List<Vector3>();
        private float linePointSpacing = 0.25f;
        private static Material lineMaterial;
        private bool rotateVisual = true;
        private float angleOffset;

        public void Setup(int id, string displayName, Color32 color, bool isHuman, IPlayerBrain brain,
            Sprite sprite, bool tintSprite, float headSize, bool rotateSprite, float spriteAngleOffset,
            float trailWidth)
        {
            Id = id;
            DisplayName = displayName;
            Color = color;
            IsHuman = isHuman;
            Brain = brain;
            rotateVisual = rotateSprite;
            angleOffset = spriteAngleOffset;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            if (sprite == null)
            {
                // Default look: a tractor in the player's colour, driving where the head goes.
                var tractor = new GameObject("Tractor").AddComponent<SpriteRenderer>();
                tractor.transform.SetParent(visual, false);
                tractor.sprite = SpriteFactory.Tractor(color);
                tractor.sortingOrder = 10;
                tractor.transform.localScale = Vector3.one * headSize * 1.6f;
            }
            else
            {
                var sr = visual.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = tintSprite ? (UnityEngine.Color)color : UnityEngine.Color.white;
                sr.sortingOrder = 10;
                Vector3 size = sprite.bounds.size;
                float largest = Mathf.Max(size.x, size.y);
                if (largest > 0f) visual.localScale = Vector3.one * (headSize / largest);
            }

            if (trailWidth > 0f) CreateTrailLine(trailWidth);

            gameObject.SetActive(false);
        }

        /// <summary>Smooth trail: a line that follows the exact path of the head.</summary>
        private void CreateTrailLine(float width)
        {
            if (lineMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                lineMaterial = new Material(shader);
            }

            // Separate object, not a child: the head moves, the trail must stay in the world.
            var go = new GameObject($"Trail_{DisplayName}");
            trailLine = go.AddComponent<LineRenderer>();
            trailLine.sharedMaterial = lineMaterial;
            trailLine.useWorldSpace = true;
            trailLine.widthMultiplier = width;
            trailLine.numCapVertices = 8;    // round, smooth ends
            trailLine.numCornerVertices = 6; // smooth bends
            trailLine.sortingOrder = 5; // above land (0), below heads (10)
            Color c = Palette.TrailColor(Color);
            trailLine.startColor = c;
            trailLine.endColor = c;
            trailLine.positionCount = 0;
            linePointSpacing = Mathf.Max(0.1f, width * 0.4f);
        }

        /// <summary>Removes the trail (after a capture or death).</summary>
        public void ClearTrail()
        {
            Trail.Clear();
            TrailTimes.Clear();
            linePoints.Clear();
            lineTimes.Clear();
            if (trailLine != null) trailLine.positionCount = 0;
        }

        private void UpdateTrailLine()
        {
            if (trailLine == null) return;
            if (Trail.Count == 0)
            {
                if (linePoints.Count > 0) ClearTrail();
                return;
            }
            Vector3 head = new Vector3(Position.x, Position.y, 0f);
            if (linePoints.Count == 0 || (head - linePoints[linePoints.Count - 1]).sqrMagnitude >= linePointSpacing * linePointSpacing)
            {
                linePoints.Add(head);
                lineTimes.Add(Time.time);
                trailLine.positionCount = linePoints.Count + 1;
                trailLine.SetPosition(linePoints.Count - 1, head);
            }
            // Supernova: drop the line's points older than TrailMaxAge seconds and redraw.
            if (TrailMaxAge > 0f && lineTimes.Count > 0 && lineTimes[0] < Time.time - TrailMaxAge)
            {
                int old = 0;
                while (old < lineTimes.Count - 1 && lineTimes[old] < Time.time - TrailMaxAge) old++;
                linePoints.RemoveRange(0, old);
                lineTimes.RemoveRange(0, old);
                trailLine.positionCount = linePoints.Count + 1;
                for (int i = 0; i < linePoints.Count; i++) trailLine.SetPosition(i, linePoints[i]);
            }
            trailLine.SetPosition(linePoints.Count, head); // live end follows the head
        }

        private void OnDestroy()
        {
            if (trailLine != null) Destroy(trailLine.gameObject);
        }

        /// <param name="newRound">True at the start of a round: kills and best score start at 0.</param>
        public void Spawn(Vector2Int cell, Vector2 heading, bool newRound = true)
        {
            Cell = cell;
            Position = new Vector2(cell.x + 0.5f, cell.y + 0.5f);
            Heading = heading.normalized;
            ClearTrail();
            if (newRound)
            {
                Kills = 0;
                BestPercent = 0f;
            }
            SetCrown(0f);
            SetNitro(0f);
            SetGhost(0f);
            Alive = true;
            gameObject.SetActive(true);
            Brain.OnSpawn(this);
            UpdateVisual();
        }

        public void Die()
        {
            Alive = false;
            ClearTrail();
            SetCrown(0f);
            SetNitro(0f);
            SetGhost(0f);
            gameObject.SetActive(false);
        }

        /// <summary>Starts (seconds &gt; 0) or ends (0) crown mode and shows a small crown above the head.</summary>
        public void SetCrown(float seconds)
        {
            CrownTimeLeft = Mathf.Max(0f, seconds);
            if (HasCrown && crownIcon == null)
            {
                var go = new GameObject("CrownIcon");
                go.transform.SetParent(transform, false); // not under Visual, so it never rotates
                crownIcon = go.AddComponent<SpriteRenderer>();
                crownIcon.sprite = SpriteFactory.Crown;
                crownIcon.sortingOrder = 12;
            }
            if (crownIcon != null) crownIcon.enabled = HasCrown;
        }

        /// <summary>Counts crown mode down. The icon blinks during the last 2 seconds.</summary>
        public void TickCrown(float dt, float headSize)
        {
            if (!HasCrown) return;
            CrownTimeLeft = Mathf.Max(0f, CrownTimeLeft - dt);
            if (!HasCrown) { SetCrown(0f); return; }
            crownIcon.transform.localScale = Vector3.one * headSize;
            crownIcon.transform.localPosition = new Vector3(0f, headSize * 1.05f, 0f);
            crownIcon.enabled = CrownTimeLeft > 2f || Mathf.Repeat(CrownTimeLeft, 0.3f) > 0.12f;
        }

        /// <summary>Starts (seconds &gt; 0) or ends (0) nitro and shows a small rocket next to the head.</summary>
        public void SetNitro(float seconds)
        {
            NitroTimeLeft = Mathf.Max(0f, seconds);
            if (HasNitro && nitroIcon == null)
            {
                var go = new GameObject("NitroIcon");
                go.transform.SetParent(transform, false);
                nitroIcon = go.AddComponent<SpriteRenderer>();
                nitroIcon.sprite = SpriteFactory.Rocket;
                nitroIcon.sortingOrder = 12;
            }
            if (nitroIcon != null) nitroIcon.enabled = HasNitro;
        }

        /// <summary>Counts nitro down. The rocket sits behind the head and blinks during the last 2 seconds.</summary>
        public void TickNitro(float dt, float headSize)
        {
            if (!HasNitro) return;
            NitroTimeLeft = Mathf.Max(0f, NitroTimeLeft - dt);
            if (!HasNitro) { SetNitro(0f); return; }
            nitroIcon.transform.localScale = Vector3.one * headSize * 1.1f;
            Vector2 back = -Heading * headSize * 0.95f;
            nitroIcon.transform.localPosition = new Vector3(back.x, back.y, 0f);
            // The sprite's nose points up-right (45°): turn it to point where the head goes.
            float angle = Mathf.Atan2(Heading.y, Heading.x) * Mathf.Rad2Deg - 45f;
            nitroIcon.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            nitroIcon.enabled = NitroTimeLeft > 2f || Mathf.Repeat(NitroTimeLeft, 0.3f) > 0.12f;
        }

        /// <summary>Starts (seconds &gt; 0) or ends (0) ghost mode. Ending it makes the head and trail solid again.</summary>
        public void SetGhost(float seconds)
        {
            GhostTimeLeft = Mathf.Max(0f, seconds);
            if (!HasGhost) ShowGhostLook(false, true);
        }

        /// <summary>Counts ghost mode down. The head blinks the whole time (faster in the last 2 seconds) and the trail is see-through.</summary>
        public void TickGhost(float dt)
        {
            if (!HasGhost) return;
            GhostTimeLeft = Mathf.Max(0f, GhostTimeLeft - dt);
            if (!HasGhost) { SetGhost(0f); return; }
            float period = GhostTimeLeft > 2f ? 0.4f : 0.16f;
            ShowGhostLook(true, Mathf.Repeat(GhostTimeLeft, period) > period * 0.4f);
        }

        private void ShowGhostLook(bool ghost, bool headVisible)
        {
            if (visual != null && visual.gameObject.activeSelf != headVisible) visual.gameObject.SetActive(headVisible);
            if (trailLine == null) return;
            Color c = Palette.TrailColor(Color);
            if (ghost) c.a = 0.45f;
            trailLine.startColor = c;
            trailLine.endColor = c;
        }

        /// <summary>Turn toward desired direction, limited by TurnRate.</summary>
        public void Steer(Vector2 desired, float dt)
        {
            if (desired.sqrMagnitude < 0.0001f) return;
            float current = Mathf.Atan2(Heading.y, Heading.x) * Mathf.Rad2Deg;
            float target = Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg;
            float next = Mathf.MoveTowardsAngle(current, target, TurnRate * dt) * Mathf.Deg2Rad;
            Heading = new Vector2(Mathf.Cos(next), Mathf.Sin(next));
        }

        /// <summary>True if cell is one of the last n trail cells (the "neck" behind the head).</summary>
        public bool IsRecentTrail(Vector2Int cell, int n)
        {
            for (int i = Trail.Count - 1; i >= 0 && i >= Trail.Count - n; i--)
                if (Trail[i] == cell) return true;
            return false;
        }

        public void UpdateVisual()
        {
            transform.position = new Vector3(Position.x, Position.y, 0f);
            UpdateTrailLine();
            if (rotateVisual)
            {
                float angle = Mathf.Atan2(Heading.y, Heading.x) * Mathf.Rad2Deg + angleOffset;
                visual.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        public static Vector2 CellCenter(Vector2Int c) => new Vector2(c.x + 0.5f, c.y + 0.5f);
    }
}
