using System.Collections.Generic;
using UnityEngine;

namespace PanicAtThePond.Data
{
    /// <summary>
    /// Where the fishing rod's tip is in every frame of the v2 fisherman's rod layer (FM_Rods), so
    /// the fishing line starts exactly at the drawn tip and follows it through every animation.
    /// </summary>
    /// <remarks>
    /// <para>Measured from <c>Art/Sprites/v2_320/Fisherman/Fisherman_Rods_Sheet.png</c> (96 frames of
    /// 320x320, pivot at the centre, 100 PPU). Each frame draws ONE rod, the one in use. Tip = the
    /// pixel of the rod's solid body farthest from the hands (where the rod overlaps the arms layer);
    /// the white motion arcs of the swing frames are excluded. Values are pixels from the frame's
    /// top-left corner. Regenerate if the rod sheet changes.</para>
    /// <para>Before this the line started at fixed offsets from the "Left Rod"/"Right Rod" transforms,
    /// which match no particular frame, so the line visibly missed the tip (client, Dec 11).</para>
    /// </remarks>
    public static class FishermanRodTips
    {
        public const float FrameSize = 320f;

        /// <summary>Tip pixel per frame, keyed by the sprite name without its "Rods_" prefix.</summary>
        public static readonly Dictionary<string, Vector2> Tips = new Dictionary<string, Vector2>
        {
            { "Casting_L_0", new Vector2(248f, 58f) },
            { "Casting_L_1", new Vector2(276f, 75f) },
            { "Casting_L_2", new Vector2(91f, 59f) },
            { "Casting_L_3", new Vector2(35f, 150f) },
            { "Casting_R_0", new Vector2(59f, 51f) },
            { "Casting_R_1", new Vector2(31f, 68f) },
            { "Casting_R_2", new Vector2(216f, 52f) },
            { "Casting_R_3", new Vector2(272f, 143f) },
            { "Cry_L_0", new Vector2(80f, 66f) },
            { "Cry_L_1", new Vector2(80f, 66f) },
            { "Cry_L_2", new Vector2(81f, 65f) },
            { "Cry_L_3", new Vector2(79f, 68f) },
            { "Cry_R_0", new Vector2(227f, 59f) },
            { "Cry_R_1", new Vector2(227f, 59f) },
            { "Cry_R_2", new Vector2(226f, 58f) },
            { "Cry_R_3", new Vector2(230f, 68f) },
            { "Fighting_L_0", new Vector2(66f, 75f) },
            { "Fighting_L_1", new Vector2(90f, 90f) },
            { "Fighting_L_2", new Vector2(94f, 100f) },
            { "Fighting_L_3", new Vector2(53f, 80f) },
            { "Fighting_R_0", new Vector2(241f, 68f) },
            { "Fighting_R_1", new Vector2(217f, 83f) },
            { "Fighting_R_2", new Vector2(211f, 92f) },
            { "Fighting_R_3", new Vector2(254f, 73f) },
            { "Fishing_L_0", new Vector2(41f, 108f) },
            { "Fishing_L_1", new Vector2(42f, 104f) },
            { "Fishing_L_2", new Vector2(40f, 106f) },
            { "Fishing_L_3", new Vector2(40f, 108f) },
            { "Fishing_R_0", new Vector2(266f, 101f) },
            { "Fishing_R_1", new Vector2(265f, 97f) },
            { "Fishing_R_2", new Vector2(267f, 99f) },
            { "Fishing_R_3", new Vector2(267f, 101f) },
            { "GoToCry_L_0", new Vector2(97f, 110f) },
            { "GoToCry_L_1", new Vector2(65f, 71f) },
            { "GoToCry_L_2", new Vector2(65f, 70f) },
            { "GoToCry_L_3", new Vector2(65f, 70f) },
            { "GoToCry_R_0", new Vector2(194f, 109f) },
            { "GoToCry_R_1", new Vector2(242f, 64f) },
            { "GoToCry_R_2", new Vector2(242f, 63f) },
            { "GoToCry_R_3", new Vector2(242f, 63f) },
            { "Idle_L_0", new Vector2(52f, 145f) },
            { "Idle_L_1", new Vector2(57f, 143f) },
            { "Idle_L_2", new Vector2(56f, 145f) },
            { "Idle_L_3", new Vector2(55f, 149f) },
            { "Idle_R_0", new Vector2(52f, 145f) },
            { "Idle_R_1", new Vector2(53f, 144f) },
            { "Idle_R_2", new Vector2(58f, 145f) },
            { "Idle_R_3", new Vector2(56f, 149f) },
            { "MoveBackward_L_0", new Vector2(52f, 145f) },
            { "MoveBackward_L_1", new Vector2(57f, 143f) },
            { "MoveBackward_L_2", new Vector2(56f, 145f) },
            { "MoveBackward_L_3", new Vector2(55f, 149f) },
            { "MoveBackward_R_0", new Vector2(59f, 146f) },
            { "MoveBackward_R_1", new Vector2(64f, 144f) },
            { "MoveBackward_R_2", new Vector2(63f, 146f) },
            { "MoveBackward_R_3", new Vector2(62f, 150f) },
            { "MoveForward_L_0", new Vector2(52f, 145f) },
            { "MoveForward_L_1", new Vector2(57f, 143f) },
            { "MoveForward_L_2", new Vector2(56f, 145f) },
            { "MoveForward_L_3", new Vector2(55f, 149f) },
            { "MoveForward_R_0", new Vector2(59f, 146f) },
            { "MoveForward_R_1", new Vector2(64f, 144f) },
            { "MoveForward_R_2", new Vector2(64f, 149f) },
            { "MoveForward_R_3", new Vector2(62f, 150f) },
            { "Reeling_L_0", new Vector2(33f, 152f) },
            { "Reeling_L_1", new Vector2(263f, 48f) },
            { "Reeling_L_2", new Vector2(276f, 75f) },
            { "Reeling_L_3", new Vector2(282f, 74f) },
            { "Reeling_R_0", new Vector2(273f, 145f) },
            { "Reeling_R_1", new Vector2(44f, 41f) },
            { "Reeling_R_2", new Vector2(31f, 68f) },
            { "Reeling_R_3", new Vector2(80f, 92f) },
            { "Scared_L_0", new Vector2(68f, 75f) },
            { "Scared_L_1", new Vector2(68f, 74f) },
            { "Scared_L_2", new Vector2(68f, 76f) },
            { "Scared_L_3", new Vector2(68f, 79f) },
            { "Scared_R_0", new Vector2(239f, 68f) },
            { "Scared_R_1", new Vector2(239f, 67f) },
            { "Scared_R_2", new Vector2(239f, 69f) },
            { "Scared_R_3", new Vector2(239f, 72f) },
            { "SwappingPoles_L_0", new Vector2(66f, 75f) },
            { "SwappingPoles_L_1", new Vector2(94f, 96f) },
            { "SwappingPoles_L_2", new Vector2(213f, 98f) },
            { "SwappingPoles_L_3", new Vector2(242f, 77f) },
            { "SwappingPoles_R_0", new Vector2(241f, 68f) },
            { "SwappingPoles_R_1", new Vector2(213f, 89f) },
            { "SwappingPoles_R_2", new Vector2(94f, 91f) },
            { "SwappingPoles_R_3", new Vector2(65f, 70f) },
            { "Win_L_0", new Vector2(52f, 145f) },
            { "Win_L_1", new Vector2(57f, 143f) },
            { "Win_L_2", new Vector2(56f, 145f) },
            { "Win_L_3", new Vector2(55f, 149f) },
            { "Win_R_0", new Vector2(56f, 145f) },
            { "Win_R_1", new Vector2(60f, 144f) },
            { "Win_R_2", new Vector2(63f, 145f) },
            { "Win_R_3", new Vector2(57f, 149f) },
        };

        /// <summary>
        /// World position of the rod tip drawn by <paramref name="rods"/> right now, if the drawn rod is on
        /// the requested side (left = tip left of the frame centre). False when the frame is unknown or
        /// the drawn rod is the other one, so the caller can fall back.
        /// </summary>
        public static bool TryGetWorldTip(SpriteRenderer rods, bool leftRod, out Vector3 world)
        {
            world = Vector3.zero;
            if (rods == null || rods.sprite == null || !rods.enabled)
            {
                return false;
            }

            string name = rods.sprite.name;
            if (name.StartsWith("Rods_")) name = name.Substring(5);
            if (!Tips.TryGetValue(name, out Vector2 tip))
            {
                return false;
            }

            bool tipOnLeft = tip.x < FrameSize * 0.5f;
            if (rods.flipX) tipOnLeft = !tipOnLeft;
            if (tipOnLeft != leftRod)
            {
                return false;
            }

            Sprite s = rods.sprite;
            float x = (tip.x - s.pivot.x) / s.pixelsPerUnit;
            float y = ((FrameSize - tip.y) - s.pivot.y) / s.pixelsPerUnit;
            if (rods.flipX) x = -x;
            world = rods.transform.TransformPoint(new Vector3(x, y, 0f));
            return true;
        }
    }
}
