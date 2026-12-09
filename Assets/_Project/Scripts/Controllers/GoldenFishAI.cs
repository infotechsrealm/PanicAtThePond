using Photon.Pun;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Gameplay;

namespace PanicAtThePond.Controllers
{
/// <summary>
/// The golden fish: swims around calmly until a player's fish comes close, then flees.
/// Only the owner (Photon) or the Mirror host runs it; everyone else sees the synced transform.
/// </summary>
/// <remarks>
/// <para><b>Why it was rewritten (client report, Dec 8).</b> The old AI recomputed an escape
/// target every frame. Near a wall that target alternated between "straight at the wall" (clamped
/// into the corner) and a "safest sector" across the pond, so the direction reversed every frame and
/// the fish stood in place flipping left-right — visible in the client's recording. Its danger
/// radius (11 units on a 16-unit pond) also meant it was never calm.</para>
///
/// <para><b>How it moves now.</b> Velocity is steered toward a desired velocity with a capped
/// acceleration, so it physically cannot reverse in one frame. Calm: it picks a point in the water,
/// swims there slowly, sometimes pauses, picks another. Fleeing: away from nearby fish, pushed
/// back from walls, and when cornered it slides along the wall in one committed direction instead
/// of dithering. It faces the way it is actually moving, with a short hold between turns.</para>
/// </remarks>
public class GoldenFishAI : MonoBehaviourPunCallbacks
{
    [Header("Speeds (multiples of the Golden Fish Speed setting, default 3)")]
    [SerializeField] private float calmSpeedFactor = 0.45f;
    [SerializeField] private float fleeSpeedFactor = 1.8f;
    [Tooltip("Flee speed falls to this fraction over timeToFullFatigue, so he can be caught.")]
    [SerializeField] private float fatiguedSpeedFraction = 0.55f;
    [SerializeField] private float timeToFullFatigue = 120f;

    [Header("Steering")]
    [SerializeField] private float calmAcceleration = 3f;
    [SerializeField] private float fleeAcceleration = 16f;
    [Tooltip("A fish closer than this makes him flee.")]
    [SerializeField] private float noticeRadius = 3.5f;
    [Tooltip("He calms down once no fish has been within noticeRadius x 1.4 for this long.")]
    [SerializeField] private float calmDownDelay = 2f;
    [Tooltip("Walls closer than this push him back toward open water.")]
    [SerializeField] private float wallMargin = 1.2f;
    [SerializeField] private float minTimeBetweenTurns = 0.3f;

    [Header("Calm wandering")]
    [SerializeField] private Vector2 wanderLegSeconds = new Vector2(3f, 6f);
    [SerializeField] private Vector2 pauseSeconds = new Vector2(0.4f, 1.4f);
    [SerializeField, Range(0f, 1f)] private float pauseChance = 0.35f;

    [Header("Bounds when the pond map is not showing")]
    public Vector2 minBounds = new Vector2(-8f, -4f);
    [SerializeField] private Vector2 maxBounds = new Vector2(8f, 0f);

    public Animator animator;

    private float baseSpeed = 3f;
    private float spawnTime;
    private float originalScaleX = 1f, originalScaleY = 1f;

    private Vector2 velocity;
    private bool fleeing;
    private float lastThreatTime = -999f;

    private Vector2 wanderTarget;
    private float wanderLegEnds;
    private float pauseEnds;

    private int cornerSlideSign;
    private float cornerSlideChosenAt;

    private float facing = -1f; // -1 = facing left (the art's natural side)
    private float lastTurnTime;

    private SpriteRenderer bodyRenderer;
    private BodyExtents bodyExtents;

    private bool IsSimulating =>
        GS.Instance != null && (GS.Instance.isLan ? GS.Instance.IsMirrorMasterClient : photonView.IsMine);

    private void Start()
    {
        if (!IsSimulating)
        {
            return;
        }

        if (GS.Instance.scoreSystemSettings != null)
        {
            baseSpeed = GS.Instance.scoreSystemSettings.GetGoldenFishSpeed();
        }

        originalScaleX = Mathf.Abs(transform.localScale.x);
        originalScaleY = transform.localScale.y;
        spawnTime = Time.time;
        bodyRenderer = GetComponentInChildren<SpriteRenderer>();
        PickWanderTarget();
    }

    private void Update()
    {
        if (!IsSimulating)
        {
            return;
        }

        if (animator != null)
        {
            animator.SetBool("isMove", true);
        }

        float dt = Time.deltaTime;
        Vector2 position = transform.position;
        GetArea(position, out float left, out float right, out float top, out float bottom);

        Vector2 threat = ThreatDirection(position, out bool threatNear, out bool threatAround);
        if (threatNear)
        {
            fleeing = true;
        }

        if (threatAround)
        {
            lastThreatTime = Time.time;
        }
        else if (fleeing && Time.time - lastThreatTime > calmDownDelay)
        {
            fleeing = false;
            PickWanderTarget();
        }

        float fatigue = Mathf.Lerp(1f, fatiguedSpeedFraction, Mathf.Clamp01((Time.time - spawnTime) / timeToFullFatigue));
        Vector2 desired;
        float acceleration;

        if (fleeing)
        {
            Vector2 away;
            if (threat.sqrMagnitude < 0.0001f)
            {
                // The chaser has dropped back but he hasn't calmed down yet: keep swimming the way
                // he was going (a zero flee direction here used to freeze him in place).
                Vector2 heading = velocity.sqrMagnitude > 0.01f ? velocity.normalized : new Vector2(-facing, 0f);
                away = heading + WallPush(position, left, right, top, bottom);
            }
            else
            {
                away = threat + WallPush(position, left, right, top, bottom);
                away = ResolveCorner(away, threat, position, left, right, top, bottom);
            }

            if (away.sqrMagnitude < 0.0001f)
            {
                away = new Vector2(-facing, 0f);
            }
            desired = away.normalized * baseSpeed * fleeSpeedFactor * fatigue;
            acceleration = fleeAcceleration;
        }
        else
        {
            desired = CalmVelocity(position, left, right, top, bottom);
            acceleration = calmAcceleration;
        }

        velocity = Vector2.MoveTowards(velocity, desired, acceleration * dt);

        Vector2 next = position + velocity * dt;
        Vector2 clamped = new Vector2(Mathf.Clamp(next.x, left, right), Mathf.Clamp(next.y, bottom, top));
        // Stop pushing into a wall; otherwise velocity piles up against it.
        if (!Mathf.Approximately(clamped.x, next.x)) velocity.x = 0f;
        if (!Mathf.Approximately(clamped.y, next.y)) velocity.y = 0f;
        transform.position = new Vector3(clamped.x, clamped.y, transform.position.z);

        UpdateFacing();
    }

    // ------------------------------------------------------------------ behaviour

    private Vector2 CalmVelocity(Vector2 position, float left, float right, float top, float bottom)
    {
        if (Time.time < pauseEnds)
        {
            return Vector2.zero; // resting; acceleration eases him to a stop
        }

        Vector2 toTarget = wanderTarget - position;
        bool arrived = toTarget.magnitude < 0.3f;
        bool outside = wanderTarget.x < left || wanderTarget.x > right || wanderTarget.y < bottom || wanderTarget.y > top;
        if (arrived || outside || Time.time > wanderLegEnds)
        {
            if (arrived && Random.value < pauseChance)
            {
                pauseEnds = Time.time + Random.Range(pauseSeconds.x, pauseSeconds.y);
            }

            PickWanderTarget();
            return Vector2.zero;
        }

        float speed = baseSpeed * calmSpeedFactor;
        // Ease in to the target instead of overshooting it.
        float slow = Mathf.Clamp01(toTarget.magnitude / 1.2f);
        return toTarget.normalized * speed * Mathf.Max(0.35f, slow);
    }

    private void PickWanderTarget()
    {
        Vector2 position = transform.position;
        GetArea(position, out float left, out float right, out float top, out float bottom);
        float inset = 0.5f;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            float x = Random.Range(left + inset, right - inset);
            GetArea(new Vector2(x, position.y), out _, out _, out float t, out float b);
            float y = Random.Range(Mathf.Min(b + inset, t), Mathf.Max(t - inset, b));
            wanderTarget = new Vector2(x, y);
            // Prefer legs long enough to look like swimming somewhere.
            if ((wanderTarget - position).magnitude > 2f)
            {
                break;
            }
        }

        wanderLegEnds = Time.time + Random.Range(wanderLegSeconds.x, wanderLegSeconds.y);
    }

    /// <summary>
    /// Weighted direction away from nearby live fish. threatNear: one is inside noticeRadius.
    /// threatAround: one is inside the wider calm-down radius.
    /// </summary>
    private Vector2 ThreatDirection(Vector2 position, out bool threatNear, out bool threatAround)
    {
        threatNear = false;
        threatAround = false;
        Vector2 away = Vector2.zero;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.allFishes == null)
        {
            return away;
        }

        float aroundRadius = noticeRadius * 1.4f;
        foreach (FishController fish in gm.allFishes)
        {
            if (fish == null || fish.isDead || !fish.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector2 offset = position - (Vector2)fish.transform.position;
            float distance = offset.magnitude;
            if (distance > aroundRadius)
            {
                continue;
            }

            threatAround = true;
            threatNear |= distance < noticeRadius;
            Vector2 direction = distance > 0.01f ? offset / distance : Random.insideUnitCircle.normalized;
            away += direction * (1f - distance / aroundRadius) * 2f;
        }

        return away;
    }

    private Vector2 WallPush(Vector2 p, float left, float right, float top, float bottom)
    {
        Vector2 push = Vector2.zero;
        push.x += Mathf.Clamp01(1f - (p.x - left) / wallMargin);
        push.x -= Mathf.Clamp01(1f - (right - p.x) / wallMargin);
        push.y += Mathf.Clamp01(1f - (p.y - bottom) / wallMargin);
        push.y -= Mathf.Clamp01(1f - (top - p.y) / wallMargin);
        return push * 1.5f;
    }

    /// <summary>
    /// When fleeing straight into a wall, slide along it instead. The slide direction is chosen
    /// once per cornering and kept for a while, so it can't dither between the two ways out.
    /// </summary>
    private Vector2 ResolveCorner(Vector2 desired, Vector2 threat, Vector2 p, float left, float right, float top, float bottom)
    {
        bool nearX = p.x - left < wallMargin * 0.5f || right - p.x < wallMargin * 0.5f;
        bool nearY = p.y - bottom < wallMargin * 0.5f || top - p.y < wallMargin * 0.5f;
        bool blocked = desired.sqrMagnitude < 0.04f || ((nearX || nearY) && threat.sqrMagnitude > 0.01f);
        if (!blocked)
        {
            return desired.sqrMagnitude < 0.0001f ? -velocity : desired;
        }

        Vector2 wallNormal = new Vector2(
            p.x - left < wallMargin ? 1f : (right - p.x < wallMargin ? -1f : 0f),
            p.y - bottom < wallMargin ? 1f : (top - p.y < wallMargin ? -1f : 0f));
        if (wallNormal == Vector2.zero)
        {
            wallNormal = -threat.normalized;
        }

        Vector2 tangent = new Vector2(-wallNormal.y, wallNormal.x).normalized;
        if (cornerSlideSign == 0 || Time.time - cornerSlideChosenAt > 1.5f)
        {
            // Slide the way that leads away from the threat.
            cornerSlideSign = Vector2.Dot(tangent, threat) >= 0f ? 1 : -1;
            cornerSlideChosenAt = Time.time;
        }

        return tangent * cornerSlideSign + wallNormal.normalized * 0.5f + threat * 0.25f;
    }

    private void UpdateFacing()
    {
        if (Mathf.Abs(velocity.x) < 0.15f || Time.time - lastTurnTime < minTimeBetweenTurns)
        {
            return;
        }

        float wanted = Mathf.Sign(velocity.x);
        if (wanted == facing)
        {
            return;
        }

        facing = wanted;
        lastTurnTime = Time.time;
        // The art faces left at positive scale.
        transform.localScale = new Vector3(facing < 0f ? originalScaleX : -originalScaleX, originalScaleY, 1f);
    }

    // ------------------------------------------------------------------ area

    /// <summary>Where his position may go: the pond's water (body kept inside), or the old box.</summary>
    private void GetArea(Vector2 at, out float left, out float right, out float top, out float bottom)
    {
        bodyExtents.Update(bodyRenderer);
        if (PondWaterArea.TryGetFrame(out float l, out float r, out float surface))
        {
            left = l + bodyExtents.HalfWidth;
            right = r - bodyExtents.HalfWidth;
            top = surface - bodyExtents.Above;
            bottom = Mathf.Min(PondWaterArea.SandTopAt(at.x) + bodyExtents.Below, top);
            return;
        }

        left = minBounds.x;
        right = maxBounds.x;
        top = maxBounds.y;
        bottom = minBounds.y;
    }
}

}
