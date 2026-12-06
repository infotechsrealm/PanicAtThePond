using System.Collections;
using PanicAtThePond.Controllers;
using PanicAtThePond.Data;
using PanicAtThePond.Managers;
using UnityEngine;

namespace PanicAtThePond.Testing
{
    /// <summary>
    /// Developer shortcuts for testing a match. They only exist in the Editor and in Development
    /// builds, so a release build never has them.
    /// </summary>
    /// <remarks>
    /// <para><b>F9: become the fisherman now.</b> Every match opens with the golden fish chase,
    /// and whoever eats the golden fish becomes the fisherman. Testing anything on the fisherman
    /// side (hats, hair, the rod, the catch mini-game) used to mean steering a fish onto the golden
    /// fish by hand first. F9 moves your own fish onto the golden fish, so the game's real catch
    /// runs: the same trigger, the same network calls, the same fisherman spawn. Nothing is faked,
    /// so whatever is tested after it is what a player would get.</para>
    ///
    /// <para>The automated test (<see cref="AutoTestDirector"/>) uses
    /// <see cref="CatchGoldenFish"/> for the same thing.</para>
    /// </remarks>
    public sealed class DevShortcuts : MonoBehaviour
    {
        private const KeyCode BecomeFishermanKey = KeyCode.F9;

        private Coroutine catching;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (!Application.isEditor && !Debug.isDebugBuild)
            {
                return;
            }

            var go = new GameObject("~DevShortcuts");
            DontDestroyOnLoad(go);
            go.AddComponent<DevShortcuts>();
        }

        private void Update()
        {
            if (Input.GetKeyDown(BecomeFishermanKey) && catching == null)
            {
                catching = StartCoroutine(Run());
            }
        }

        private IEnumerator Run()
        {
            yield return CatchGoldenFish(10f, message => Debug.Log("[DevShortcuts] " + message));
            catching = null;
        }

        /// <summary>
        /// Moves the local player's fish onto the golden fish until the game turns someone into
        /// the fisherman, or until <paramref name="timeout"/> seconds pass.
        /// </summary>
        /// <param name="timeout">Seconds to keep trying.</param>
        /// <param name="log">Receives one line per outcome.</param>
        public static IEnumerator CatchGoldenFish(float timeout, System.Action<string> log)
        {
            float deadline = Time.realtimeSinceStartup + timeout;
            bool reported = false;

            while (Time.realtimeSinceStartup < deadline)
            {
                if (IsFishermanInPlay())
                {
                    log("a fisherman is in play; golden fish round is over");
                    yield break;
                }

                FishController fish = GameManager.Instance != null ? GameManager.Instance.myFish : null;
                GameObject golden = FindGoldenFish();
                if (fish != null && golden != null)
                {
                    if (!reported)
                    {
                        log($"moving my fish '{fish.name}' onto '{golden.name}'");
                        reported = true;
                    }

                    // The fish's hitbox is a small patch at its mouth, about half a unit ahead of
                    // the body, so it is the mouth that goes onto the golden fish, not the pivot.
                    Vector2 target = golden.transform.position;
                    Collider2D mouth = fish.GetComponent<Collider2D>();
                    if (mouth != null)
                    {
                        target += (Vector2)(fish.transform.position - mouth.bounds.center);
                    }

                    // The fish is ours, so its position is authoritative and the move replicates
                    // like normal swimming. Rigidbody position, so physics sees the overlap and
                    // fires the fish's own OnTriggerEnter2D on the golden fish.
                    Rigidbody2D body = fish.GetComponent<Rigidbody2D>();
                    if (body != null)
                    {
                        body.position = target;
                    }
                    else
                    {
                        fish.transform.position = target;
                    }
                }

                yield return new WaitForFixedUpdate();
            }

            log(FindGoldenFish() == null
                ? "gave up: no golden fish in the scene (is this the Play scene, before the catch?)"
                : "gave up: my fish reached the golden fish but no fisherman appeared");
        }

        /// <summary>True once the golden fish has been eaten and the fisherman exists.</summary>
        public static bool IsFishermanInPlay()
        {
            return FishermanController.Instance != null
                || (GameManager.Instance != null && GameManager.Instance.fisherManIsSpawned);
        }

        private static GameObject FindGoldenFish()
        {
            foreach (Collider2D c in Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                if (c != null && c.enabled && c.gameObject.name.Contains(SceneObjectNames.GoldenFish))
                {
                    return c.gameObject;
                }
            }

            return null;
        }
    }
}
