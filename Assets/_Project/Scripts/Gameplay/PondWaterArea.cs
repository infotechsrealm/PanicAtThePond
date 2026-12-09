using UnityEngine;

namespace PanicAtThePond.Gameplay
{
    /// <summary>
    /// The water a fish may swim in on the pond map: from the water surface down to the sand, and
    /// from the left edge of the screen to the right edge.
    /// </summary>
    /// <remarks>
    /// <para>The pond background is a UI layer that covers the screen and grows away from the
    /// waterline on screens that aren't 16:9, so the surface and the sand are at different world
    /// heights on different screens. Fixed world bounds (the old -8..8 by -4..-0.4 box) stopped
    /// short of the surface, the sand and the screen sides on most screens. These are read from the
    /// background's rect every time, so they follow the art on any screen shape.</para>
    ///
    /// <para>The art is 960x540. The surface is row 260 (the waterline the layers pivot on). The sand
    /// is wavy, so its top edge is stored as a profile: the first row of sand, measured from
    /// <c>Pond_Base.png</c> every 24 columns (median of 15 columns, black stones smoothed over).</para>
    /// </remarks>
    public static class PondWaterArea
    {
        private const float ArtWidth = 960f;
        private const float ArtHeight = 540f;
        private const float SurfaceRow = 260f;
        private const float ProfileStep = 24f;

        // First sand row (from the top of the art) at x = 0, 24, 48 ... 960.
        private static readonly float[] SandTopRows =
        {
            504f, 496f, 489f, 479f, 472f, 468f, 468f, 476f, 487f, 490f, 494f, 496f, 495f, 492f,
            487f, 488f, 496f, 521f, 509f, 509f, 510f, 513f, 517f, 513f, 506f, 506f, 513f, 517f,
            521f, 526f, 525f, 515f, 507f, 509f, 516f, 517f, 508f, 499f, 497f, 490f, 491f,
        };

        private static RectTransform background;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>
        /// Registers the pond background rect (Canvas_PlayBackground/PondBackgroundLayers). GameManager
        /// calls this each round; the area is unavailable while that layer is switched off.
        /// </summary>
        public static void SetBackground(RectTransform pondBackground)
        {
            background = pondBackground;
        }

        /// <summary>True while the pond map is showing and the area can be measured.</summary>
        public static bool IsAvailable =>
            background != null && background.gameObject.activeInHierarchy && Camera.main != null;

        /// <summary>
        /// The swim area in world units: screen left/right, the water surface, and the lowest sand
        /// point (use <see cref="SandTopAt"/> for the sand under a given x).
        /// </summary>
        public static bool TryGetFrame(out float left, out float right, out float surface)
        {
            left = right = surface = 0f;
            if (!IsAvailable)
            {
                return false;
            }

            Camera cam = Camera.main;
            float halfWidth = cam.orthographicSize * cam.aspect;
            left = cam.transform.position.x - halfWidth;
            right = cam.transform.position.x + halfWidth;

            background.GetWorldCorners(Corners);
            surface = RowToWorldY(SurfaceRow);
            return true;
        }

        /// <summary>World y of the top of the sand under world x (pond map only).</summary>
        public static float SandTopAt(float worldX)
        {
            background.GetWorldCorners(Corners);
            float u = Mathf.InverseLerp(Corners[0].x, Corners[2].x, worldX) * ArtWidth / ProfileStep;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, SandTopRows.Length - 2);
            float row = Mathf.Lerp(SandTopRows[i], SandTopRows[i + 1], Mathf.Clamp01(u - i));
            return RowToWorldY(row);
        }

        /// <summary>
        /// Keeps a body inside the water: its sides inside the screen, its top below the surface,
        /// its bottom above the sand. Extents are measured from the position being clamped.
        /// </summary>
        /// <returns>False when the pond area is unavailable; the position is then unchanged.</returns>
        public static bool TryClamp(ref Vector3 position, float halfWidth, float above, float below)
        {
            if (!TryGetFrame(out float left, out float right, out float surface))
            {
                return false;
            }

            position.x = Mathf.Clamp(position.x, left + halfWidth, right - halfWidth);
            float top = surface - above;
            float bottom = Mathf.Min(SandTopAt(position.x) + below, top);
            position.y = Mathf.Clamp(position.y, bottom, top);
            return true;
        }

        private static float RowToWorldY(float rowFromTop)
        {
            // Corners: 0 = bottom-left, 2 = top-right; the art fills the rect.
            return Mathf.Lerp(Corners[2].y, Corners[0].y, rowFromTop / ArtHeight);
        }
    }

    /// <summary>Measures how far a sprite's drawn pixels reach from its object's position.</summary>
    public struct BodyExtents
    {
        public float HalfWidth;
        public float Above;
        public float Below;

        private Texture measuredTexture;
        private Vector3 measuredScale;

        /// <summary>
        /// Uses the sprite's tight mesh (it hugs the drawn pixels; the sprite rect includes empty
        /// canvas). Re-measures only when the sheet or the scale changes, not every animation frame.
        /// </summary>
        public void Update(SpriteRenderer renderer)
        {
            if (renderer == null || renderer.sprite == null)
            {
                return;
            }

            Vector3 scale = renderer.transform.lossyScale;
            if (renderer.sprite.texture == measuredTexture && scale == measuredScale)
            {
                return;
            }

            measuredTexture = renderer.sprite.texture;
            measuredScale = scale;

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (Vector2 v in renderer.sprite.vertices)
            {
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
                minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
            }

            float sx = Mathf.Abs(scale.x), sy = Mathf.Abs(scale.y);
            HalfWidth = Mathf.Max(Mathf.Abs(minX), Mathf.Abs(maxX)) * sx;
            Above = Mathf.Max(0f, maxY * sy);
            Below = Mathf.Max(0f, -minY * sy);
        }
    }
}
