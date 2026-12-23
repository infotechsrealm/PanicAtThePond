using Mirror;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Gameplay
{
public class WormSpawner : MonoBehaviourPunCallbacks 
{
    /// <summary>
    /// In-game worm size, as a scale on the Worm / HookWorm prefabs (client asked for half size,
    /// Dec 8). Code that re-parents a worm onto the hook restores this instead of 1.
    /// </summary>
    public const float WormScale = 0.5f;


    public GameObject wormPrefab, goldFish;
    [SerializeField] private float spawnInterval = 3f;
    public float xRange = 8f;
    [SerializeField] private float yRange = 4f;

    public bool canSpawn = true;

    public static WormSpawner Instance;


    internal List<GameObject> activeWorms = new List<GameObject>(); // track all junks
    private Coroutine spawnCoroutine;


    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

    void Start()
    {
        if (GS.Instance.isLan)
        {
            if(GS.Instance.IsMirrorMasterClient)
            {
                LoadSpawnWorm();
                Invoke(nameof(SpawnGoldWorm), Random.Range(5, 10));

            }
        }
        else
        {
            if (PhotonNetwork.IsMasterClient)
            {
                if (GS.Instance.isTiebreakerRound)
                {
                    // Tiebreaker round: no worms, just the golden fish, almost at once.
                    Invoke(nameof(SpawnGoldWorm), 2f);
                }
                else
                {
                    LoadSpawnWorm();
                    Invoke(nameof(SpawnGoldWorm), Random.Range(5, 10));
                }
            }
        }
        canSpawn = true;
    }

    public void LoadSpawnWorm()
    {
        if (spawnCoroutine == null)
        {
            spawnCoroutine = StartCoroutine(SpawnWorm());
        }
    }

    IEnumerator SpawnWorm()
    {
        while (true)
        {
            if (canSpawn)
            {
                for (int i = activeWorms.Count - 1; i >= 0; i--)
                {
                    if (activeWorms[i] == null)
                    {
                        activeWorms.RemoveAt(i);
                    }
                }

                int maxWorms = 5;
                if (GS.Instance != null && GS.Instance.scoreSystemSettings != null)
                {
                    maxWorms = (int)GS.Instance.scoreSystemSettings.GetWormSpawnRate();
                }

                if (activeWorms.Count < maxWorms)
                {
                    Vector2 pos = PickReachableSpawnPoint();

                    if (GS.Instance.isLan)
                    {
                        GameObject worm = Instantiate(wormPrefab, pos, Quaternion.identity);
                        NetworkServer.Spawn(worm);
                        activeWorms.Add(worm);
                    }
                    else
                    {
                        GameObject worm = PhotonNetwork.Instantiate(wormPrefab.name, pos, Quaternion.identity).gameObject;
                        if (FishermanController.Instance != null)
                        {
                            worm.GetComponent<AudioSource>().mute = true;
                        }
                        activeWorms.Add(worm);
                    }
                }
            }

            yield return new WaitForSeconds(GetConfiguredSpawnInterval());
        }
    }

    /// <summary>How far above the sand a worm must be for a fish's mouth to reach it (the fish
    /// is kept above the sand by its body, so its mouth never gets right down to the bottom).</summary>
    private const float ReachableAboveSand = 0.45f;

    /// <summary>
    /// 1.20 fixes, item 19: a spawn point in the water the fish can actually reach. The old box
    /// (y from -yRange to 0) reached into the higher parts of the sandy bank, where no fish can go.
    /// </summary>
    private Vector2 PickReachableSpawnPoint()
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float x = Random.Range(-xRange, xRange);
            float y = Random.Range(-yRange, 0f);
            if (!PondWaterArea.IsAvailable)
            {
                return new Vector2(x, y);
            }

            float floor = PondWaterArea.SandTopAt(x) + ReachableAboveSand;
            if (PondWaterArea.TryGetFrame(out float left, out float right, out float surface))
            {
                x = Mathf.Clamp(x, left + 0.5f, right - 0.5f);
                floor = PondWaterArea.SandTopAt(x) + ReachableAboveSand;
                float ceiling = Mathf.Min(0f, surface - 0.6f);
                if (floor >= ceiling)
                {
                    continue;
                }
                return new Vector2(x, Random.Range(floor, ceiling));
            }
        }
        return new Vector2(0f, -1f);
    }

    private float GetConfiguredSpawnInterval()
    {
        if (GS.Instance != null && GS.Instance.scoreSystemSettings != null)
        {
            float rate = GS.Instance.scoreSystemSettings.GetWormSpawnRate();
            if (rate > 0f)
            {
                return Mathf.Clamp(25.0f / rate, 0.25f, 60f);
            }
        }

        return Mathf.Clamp(spawnInterval, 0.25f, 60f);
    }

    public void SpawnGoldWorm()
    {
        int r = Random.Range(0, 2);
        float x = r == 0 ? -10f : 10f;

        float y = Random.Range(-yRange, 1);
        Vector2 pos = new Vector2(x, y);

        if (GS.Instance.isLan)
        {
            GameObject goldfish = Instantiate(goldFish, pos, Quaternion.identity);
            NetworkServer.Spawn(goldfish);
        }
        else
        {
            PhotonNetwork.Instantiate(goldFish.name, pos, Quaternion.identity);
        }
    }

    public void StopSpawning()
    {
        canSpawn = false;
    }

    public void DestroyAllWorms()
    {
        canSpawn = false;

        if (GS.Instance.isLan)
        {
            foreach (GameObject worm in activeWorms)
            {
                if (worm != null)
                {
                    WormSpawner_Mirror.Instance.DestroyWorm_Mirror(worm);
                }
            }
        }
        else
        {
            if (PhotonNetwork.IsMasterClient)
            {
                foreach (GameObject worm in activeWorms)
                {
                    if (worm != null)
                    {
                        PhotonView pv = worm.GetComponent<PhotonView>();
                        if (pv != null)
                        {
                            PhotonNetwork.Destroy(worm);
                        }
                    }
                }

                activeWorms.Clear();
                Debug.LogWarning("⚠️ Only MasterClient can destroy worms!");
            }
        }
    }
    void OnDestroy()
    {
        activeWorms.Remove(this.gameObject);
    }


    public void EnableWormDaceAnimation()
    {
        for (int i = 0; i < activeWorms.Count; i++)
        {
            if (activeWorms[i] != null)
            {
                activeWorms[i].GetComponent<WormManager>().OnDanceAnimation();
            }
        }
    }
}

}