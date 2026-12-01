using UnityEngine;

namespace PanicAtThePond.Gameplay
{
    /// <summary>
    /// Keeps a world-space prop (the seabed rocks) seated on a fixed spot of the pond background art.
    /// </summary>
    /// <remarks>
    /// The pond background is a UI layer that COVERS the screen at 16:9 and grows away from the
    /// waterline on any other shape (see PondBackgroundBuilder). The rocks are world sprites, so on a
    /// screen wider than 16:9 the sandy bottom slid down beneath them and they floated in the water.
    /// This pins the rock's visible bottom to a point given in the background's own normalized rect,
    /// so the rock follows the sand on every screen. Only the position changes; the collider moves
    /// with the transform. Recomputed only when the background rect actually changes.
    /// </remarks>
    public sealed class PinToPondBackground : MonoBehaviour
    {
        [Tooltip("Canvas_PlayBackground/PondBackgroundLayers, the world-space (ScreenSpaceCamera) copy.")]
        [SerializeField] private RectTransform background;

        [Tooltip("Where the rock's visible bottom-centre sits, as a fraction of the background rect " +
                 "(0,0 = bottom-left, 1,1 = top-right).")]
        [SerializeField] private Vector2 seatOnBackground;

        [Tooltip("World offset from the rock's visible bottom-centre to its transform position.")]
        [SerializeField] private Vector2 pivotFromSeat;

        [Tooltip("Where the rock stands on the single-image maps (LargeMap), whose seabed is baked into " +
                 "one picture. Used whenever the pond layers are switched off by GameManager.")]
        [SerializeField] private Vector3 singleImageMapPosition;

        private readonly Vector3[] corners = new Vector3[4];
        private Vector3 lastMin = new Vector3(float.NaN, 0f, 0f);
        private Vector3 lastMax;
        private bool onPond = true;

        public void Configure(RectTransform backgroundRect, Vector2 seat, Vector2 pivotOffset, Vector3 singleImagePosition)
        {
            background = backgroundRect;
            seatOnBackground = seat;
            pivotFromSeat = pivotOffset;
            singleImageMapPosition = singleImagePosition;
            lastMin = new Vector3(float.NaN, 0f, 0f);
        }

        private void LateUpdate()
        {
            if (background == null)
            {
                return;
            }

            // GameManager picks the map each round and only enables the pond layers on the pond map.
            bool pondShowing = background.gameObject.activeInHierarchy;
            if (!pondShowing)
            {
                if (onPond)
                {
                    onPond = false;
                    transform.position = singleImageMapPosition;
                }
                return;
            }

            if (!onPond)
            {
                onPond = true;
                lastMin = new Vector3(float.NaN, 0f, 0f);
            }

            background.GetWorldCorners(corners);
            Vector3 min = corners[0];
            Vector3 max = corners[2];
            if (min == lastMin && max == lastMax)
            {
                return;
            }

            lastMin = min;
            lastMax = max;

            float x = Mathf.LerpUnclamped(min.x, max.x, seatOnBackground.x) + pivotFromSeat.x;
            float y = Mathf.LerpUnclamped(min.y, max.y, seatOnBackground.y) + pivotFromSeat.y;
            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
