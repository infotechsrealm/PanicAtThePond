using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace PanicAtThePond.Gameplay
{
    /// <summary>
    /// Shows another player's object (fish, golden fish, hook) where its owner really had it.
    /// </summary>
    /// <remarks>
    /// The prefabs used PhotonTransformViewClassic with estimated speed and extrapolation, and the
    /// fish also carried a second PhotonTransformView moving the same transform. Extrapolation guesses
    /// ahead and is wrong at every turn, and the two views pulled against each other, so host and
    /// clients saw fish in different places (client, 1.21). This keeps the last positions with the
    /// time they were sent and plays them back a fixed short moment later: every screen shows the
    /// same path, without guessing.
    /// </remarks>
    public sealed class NetworkMotion : MonoBehaviourPun, IPunObservable
    {
        [Tooltip("Also copy the owner's scale (the way a fish faces is its x sign).")]
        [SerializeField] private bool syncScale = true;
        [Tooltip("A jump longer than this between two updates is shown at once instead of swum.")]
        [SerializeField] private float snapDistance = 4f;

        private struct Sample
        {
            public double Time;
            public Vector2 Position;
            public Vector2 Scale;
            public float Angle;
        }

        private readonly List<Sample> samples = new List<Sample>(32);
        private const double MaxExtrapolation = 0.08;

        private static float Interval => 1f / Mathf.Max(1, PhotonNetwork.SerializationRate);

        /// <summary>How far behind the owner this screen shows the object (plus the network delay).</summary>
        public static double PlaybackDelay => Interval * 1.6;

        /// <summary>
        /// Position updates per second for a room of this size. Photon's budget is per room and grows
        /// with the square of the player count, so small rooms get smoother motion.
        /// </summary>
        public static int RateFor(int players)
        {
            return Mathf.Clamp(450 / Mathf.Max(1, players * players), 10, 20);
        }

        public static void ApplyRates()
        {
            if (!PhotonNetwork.InRoom) return;
            PhotonNetwork.SendRate = 40;
            PhotonNetwork.SerializationRate = RateFor(PhotonNetwork.CurrentRoom.PlayerCount);
        }

        public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
        {
            if (stream.IsWriting)
            {
                stream.SendNext((Vector2)transform.position);
                stream.SendNext(transform.eulerAngles.z);
                if (syncScale) stream.SendNext((Vector2)transform.localScale);
                return;
            }

            Sample next = new Sample
            {
                Time = info.SentServerTime,
                Position = (Vector2)stream.ReceiveNext(),
                Angle = (float)stream.ReceiveNext(),
                Scale = syncScale ? (Vector2)stream.ReceiveNext() : Vector2.one
            };

            if (samples.Count > 0)
            {
                Sample last = samples[samples.Count - 1];
                if (next.Time <= last.Time) return; // arrived out of order

                // Nothing is sent while the object rests. Without this it would glide from the old
                // spot over the whole pause instead of setting off now.
                if (next.Time - last.Time > Interval * 3f)
                {
                    last.Time = next.Time - Interval;
                    samples.Add(last);
                }
            }

            samples.Add(next);
            if (samples.Count > 30) samples.RemoveAt(0);
        }

        private void Update()
        {
            if (photonView.IsMine || samples.Count == 0) return;

            double now = PhotonNetwork.Time - PlaybackDelay;
            while (samples.Count > 2 && samples[1].Time <= now) samples.RemoveAt(0);

            Sample a = samples[0];
            Sample shown = a;
            if (samples.Count > 1)
            {
                Sample b = samples[1];
                double span = b.Time - a.Time;
                bool jump = (b.Position - a.Position).magnitude > snapDistance;
                if (now >= b.Time)
                {
                    shown = b;
                    double ahead = now - b.Time;
                    // One late packet: keep the same course for a moment. After that, wait.
                    if (!jump && span > 0.0001 && ahead < MaxExtrapolation)
                    {
                        shown.Position = b.Position + (b.Position - a.Position) * (float)(ahead / span);
                    }
                }
                else if (now > a.Time)
                {
                    float t = (float)((now - a.Time) / span);
                    shown.Position = jump ? a.Position : Vector2.Lerp(a.Position, b.Position, t);
                    shown.Angle = Mathf.LerpAngle(a.Angle, b.Angle, t);
                    shown.Scale = t < 0.5f ? a.Scale : b.Scale;
                }
            }

            transform.position = new Vector3(shown.Position.x, shown.Position.y, transform.position.z);
            transform.rotation = Quaternion.Euler(0f, 0f, shown.Angle);
            if (syncScale) transform.localScale = new Vector3(shown.Scale.x, shown.Scale.y, transform.localScale.z);
        }
    }
}
