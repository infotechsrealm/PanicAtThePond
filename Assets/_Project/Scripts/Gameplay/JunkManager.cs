using Photon.Pun;
using System.Collections;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Gameplay
{
public class JunkManager : MonoBehaviourPunCallbacks
{
    public Rigidbody2D rb;

    public JunkManager_Mirror junkManager_Mirror;

    internal bool isFreezed = false;
    [SerializeField] private AudioSource audioSource;
    internal bool inWater = false;
    [SerializeField] private GameObject waterDrop;
    public PhotonRigidbody2DView photonRigidbody2DView;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    /// <summary>Junk draws one step behind the fish (which draw at 1, their hats above that), so a
    /// fish and its hat are always in front of a boot or tire (1.20 fixes, item 20). They used to
    /// share order 1, and which one won was arbitrary.</summary>
    public const int JunkSortingOrder = 0;

    void Start()
    {
        foreach (SpriteRenderer junkRenderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            junkRenderer.sortingOrder = JunkSortingOrder;
        }

        if(!PhotonNetwork.IsMasterClient || !GS.Instance.IsMirrorMasterClient)
        {
            GS.Instance.SetSFXVolume(audioSource);
            AudioManager.PlaySource(audioSource);
        }
    }

    // ---------- sinking, resting and bobbing (1.20 fixes, item 18) ----------

    /// <summary>Fastest the junk sinks through the water, units per second.</summary>
    private const float MaxSinkSpeed = 0.9f;
    /// <summary>How far above its resting spot the junk drifts up while bobbing.</summary>
    private const float BobHeight = 0.07f;
    /// <summary>Seconds for one gentle up-and-down.</summary>
    private const float BobPeriod = 2.8f;

    private bool settled;
    private Vector2 restPosition;
    private float bobPhase;
    private GameObject bubbles;

    void Update()
    {
        bool authority = GS.Instance.isLan ? GS.Instance.IsMirrorMasterClient : PhotonNetwork.IsMasterClient;

        // Sink to the bottom instead of hanging in mid-water, then rest there.
        if (authority && !isFreezed && !settled && inWater && transform.parent == null)
        {
            if (rb.linearVelocity.y < -MaxSinkSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -MaxSinkSpeed);
            }
            if (rb.gravityScale < 0.15f)
            {
                rb.gravityScale = 0.15f;
            }

            float restY = BottomRestY(transform.position.x);
            if (transform.position.y <= restY)
            {
                Vector2 rest = new Vector2(transform.position.x, restY);
                if (GS.Instance.isLan)
                {
                    junkManager_Mirror.RequestFreezeObject();
                    SettleAt(rest);
                }
                else
                {
                    photonView.RPC(nameof(SettleAtRPC), RpcTarget.AllBuffered, rest);
                }
            }
        }

        // Resting on the sand: bob gently, never below the resting spot (so never into the sand).
        bool resting = settled && transform.parent == null;
        if (resting)
        {
            bobPhase += Time.deltaTime;
            float lift = BobHeight * 0.5f * (1f - Mathf.Cos(bobPhase * Mathf.PI * 2f / BobPeriod));
            transform.position = new Vector3(restPosition.x, restPosition.y + lift, transform.position.z);
        }

        if (bubbles != null && bubbles.activeSelf != resting)
        {
            bubbles.SetActive(resting);
        }
        if (resting) MoveBubbles(bobPhase);
    }

    /// <summary>Where this junk rests: its bottom edge on the sand under it (pond map), else the
    /// old fixed floor.</summary>
    private float BottomRestY(float x)
    {
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        float below = body != null ? transform.position.y - body.bounds.min.y : 0.2f;
        if (PondWaterArea.IsAvailable)
        {
            return PondWaterArea.SandTopAt(x) + below;
        }
        return -4.5f;
    }

    [PunRPC]
    void SettleAtRPC(Vector2 rest)
    {
        SettleAt(rest);
    }

    private void SettleAt(Vector2 rest)
    {
        settled = true;
        restPosition = rest;
        bobPhase = 0f;
        transform.position = new Vector3(rest.x, rest.y, transform.position.z);
        GetComponent<PolygonCollider2D>().enabled = true;
        if (photonRigidbody2DView != null) photonRigidbody2DView.enabled = false;
        isFreezed = true;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        EnsureBubbles();
    }

    private const int BubbleCount = 3;
    private const float BubbleRiseSeconds = 2.4f;
    private const float BubbleRiseAbove = 0.35f; // how far over the junk's top a bubble gets before it is gone
    private SpriteRenderer[] bubbleRenderers;

    /// <summary>Round bubbles that leave the bottom of the junk one after another (client, 1.21).</summary>
    private void EnsureBubbles()
    {
        Sprite sprite = bubbles == null ? Resources.Load<Sprite>("SP_JunkBubble") : null;
        if (sprite == null) return;

        bubbles = new GameObject("Junk Bubbles");
        bubbles.transform.SetParent(transform, false);
        bubbleRenderers = new SpriteRenderer[BubbleCount];
        for (int i = 0; i < BubbleCount; i++)
        {
            GameObject bubble = new GameObject("Bubble " + (i + 1));
            bubble.transform.SetParent(bubbles.transform, false);
            bubbleRenderers[i] = bubble.AddComponent<SpriteRenderer>();
            bubbleRenderers[i].sprite = sprite;
        }
        MoveBubbles(0f);
    }

    /// <summary>
    /// Every bubble starts at the junk's bottom edge, rises past it and fades out above it. Same
    /// sorting order as the junk but a touch nearer, so it shows in front of the junk and still
    /// behind the fish.
    /// </summary>
    private void MoveBubbles(float time)
    {
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        if (body == null || bubbleRenderers == null) return;

        Bounds junk = body.bounds;
        for (int i = 0; i < bubbleRenderers.Length; i++)
        {
            SpriteRenderer bubble = bubbleRenderers[i];
            float t = Mathf.Repeat(time / BubbleRiseSeconds + (float)i / bubbleRenderers.Length, 1f);
            float x = junk.center.x + junk.extents.x * (0.7f * (i - 1)) + 0.03f * Mathf.Sin((t + i) * Mathf.PI * 4f);
            float y = Mathf.Lerp(junk.min.y, junk.max.y + BubbleRiseAbove, t);
            bubble.transform.position = new Vector3(x, y, transform.position.z - 0.01f);
            bubble.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, t);
            bubble.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1f - t) / 0.25f));
            bubble.sortingLayerID = body.sortingLayerID;
            bubble.sortingOrder = body.sortingOrder;
        }
    }

    public void CallFreezeObjectRPC()
    {
        if(GS.Instance.isLan)
        {
            junkManager_Mirror.RequestFreezeObject();
        }
        else
        {
            photonView.RPC(nameof(FreezeObject), RpcTarget.AllBuffered);
        }
    }

    [PunRPC]
    void FreezeObject()
    {
        if (transform.position.y < -4.5f)
        {
            transform.position = new Vector2(transform.position.x, -4.5f);
        }
        GetComponent<PolygonCollider2D>().enabled = true;
        photonRigidbody2DView.enabled = false;
        isFreezed = true;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic; // stops all physics
    }

    private void OnTriggerEnter2D(Collider2D collision) 
    {
        Debug.Log("collision  = "+collision.gameObject.tag);
        if(collision.gameObject.tag == "Water")
        {
            if (!inWater)
            {
                Vector2 hitPos = transform.position;
                Instantiate(waterDrop, hitPos, Quaternion.identity);

                inWater = true;
                StartCoroutine(ReduceGravity());
            }
        }
    }

    IEnumerator ReduceGravity()
    {
        Rigidbody2D rb = GetComponent<Rigidbody2D>();

        // Continue reducing until gravity is near 0.2
        while (rb.gravityScale > 0.2f)
        {
            // 🪶 Slowly reduce gravity
            rb.gravityScale -= 0.2f;

            // 🌊 Smoothly reduce velocity (simulate thick water drag)
            rb.linearVelocity *= 0.8f;  // 0.8 means it loses 20% speed each step

            yield return new WaitForSeconds(0.05f);
        }

        // Final fine-tune
        rb.gravityScale = 0.00f;
        rb.linearVelocity *= 0.5f; // slow a bit more at the end
    }

    public void LeaveByFish()
    {
        Debug.Log("LeaveByFish called");
        GetComponent<PolygonCollider2D>().enabled = false;
        rb.bodyType = RigidbodyType2D.Dynamic;
        transform.SetParent(null);
        rb.gravityScale = 0.15f;
        isFreezed = false;
        settled = false; // it sinks back to the bottom and rests there again
        inWater = true;
        photonRigidbody2DView.enabled = true;
    }
}
}