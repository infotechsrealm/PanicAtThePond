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
        if (resting) KeepBubblesBehind();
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

    /// <summary>The game's animated bubble column, small, rising from the junk.</summary>
    private void EnsureBubbles()
    {
        if (bubbles != null || JunkSpawner.Instance == null || JunkSpawner.Instance.junkBubblePrefab == null)
        {
            return;
        }

        bubbles = Instantiate(JunkSpawner.Instance.junkBubblePrefab, transform);
        bubbles.name = "Junk Bubbles";
        // Client, Dec 21 (item 13): the bubbles come from underneath the junk and rise past it,
        // drawn behind it, as if air were escaping from under the boot or tire.
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        Vector3 parentScale = transform.lossyScale;
        float s = 0.22f;
        bubbles.transform.localScale = new Vector3(s / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)), s / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)), 1f);
        bubbles.transform.position = transform.position + new Vector3(0.05f, 0f, 0.01f);
        bubbleRenderer = bubbles.GetComponent<SpriteRenderer>();
        if (bubbleRenderer != null && body != null)
        {
            // Start the column inside the junk's upper part so it rises out from behind it.
            Bounds column = bubbleRenderer.bounds;
            float startY = body.bounds.max.y - body.bounds.size.y * 0.35f;
            bubbles.transform.position += new Vector3(0f, startY - column.min.y, 0f);
        }
        KeepBubblesBehind();
    }

    private SpriteRenderer bubbleRenderer;

    /// <summary>Bubbles always draw one step behind the junk, whatever order the junk has now.</summary>
    private void KeepBubblesBehind()
    {
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        if (bubbleRenderer == null || body == null) return;
        bubbleRenderer.sortingLayerID = body.sortingLayerID;
        bubbleRenderer.sortingOrder = body.sortingOrder - 1;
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