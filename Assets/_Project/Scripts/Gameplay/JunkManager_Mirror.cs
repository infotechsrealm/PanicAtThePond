using Mirror;
using Photon.Pun;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Gameplay
{
public class JunkManager_Mirror : NetworkBehaviour
{
    [SerializeField] private JunkManager junkManager;
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    private void Start()
    {
        Debug.Log("=== JunkManager_Mirror CALLED ===");
        Debug.Log("isServer: " + isServer);
        Debug.Log("isClient: " + isClient);
        Debug.Log("isLocalPlayer: " + isLocalPlayer);
        Debug.Log("connectionToClient: " + connectionToClient);
    }

    /// <summary>The junk reached the sand: every player rests it there, with its bubbles. Only the
    /// host used to, so nobody else saw the bubbles or the bobbing.</summary>
    [ClientRpc]
    public void RpcSettleAt(Vector2 rest)
    {
        junkManager.SettleAt(rest);
    }

    public void RequestFreezeObject()
    {
        if (GS.Instance.IsMirrorMasterClient)
        {
            if (transform.position.y < -4f)
            {
                transform.position = new Vector2(transform.position.x, -4f);
            }

            GetComponent<PolygonCollider2D>().enabled = true;
            junkManager.photonRigidbody2DView.enabled = false;
            junkManager.isFreezed = true;
            junkManager.rb.linearVelocity = Vector2.zero;
            junkManager.rb.gravityScale = 0f;
            junkManager.rb.bodyType = RigidbodyType2D.Kinematic; // stops all physics


            FreezeObject();
        }
    }


    [ClientRpc]
    void FreezeObject()
    {
        if (transform.position.y < -4f)
        {
            transform.position = new Vector2(transform.position.x, -4f);
        }
        GetComponent<PolygonCollider2D>().enabled = true;
        junkManager.photonRigidbody2DView.enabled = false;
        junkManager.isFreezed = true;
        junkManager.rb.linearVelocity = Vector2.zero;
        junkManager.rb.gravityScale = 0f;
        junkManager.rb.bodyType = RigidbodyType2D.Kinematic; // stops all physics
    }
}

}