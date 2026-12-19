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
public class JunkSpawner : MonoBehaviour
{
    [SerializeField] private GameObject[] junkPrefabs;
    public float minSpawnDelay = 8f;   // min wait
    public float maxSpawnDelay = 12f;   // max wait
    internal float xRange = -9f;

    internal bool canSpawn = false;
    public static JunkSpawner Instance;

    private List<GameObject> activeJunks = new List<GameObject>(); // track all junks

    [SerializeField] private Transform posRefrence;
    public float moveSpeed = 3f;



    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
    }

   

    public void LoadSpawnJunk()
    {
        if (PhotonNetwork.IsMasterClient || GS.Instance.IsMirrorMasterClient)
        {
            StartCoroutine(SpawnJunk());
        }
    }

    [Tooltip("Animated bubble column shown on junk resting on the bottom (the fish bubble effect).")]
    public GameObject junkBubblePrefab;

    private bool spawnLoopRunning;

    /// <summary>
    /// 1.20 fixes, item 17: junk no longer reappears as soon as a piece is used. Every "Junk Spawn
    /// Interval" seconds the authority rolls 1-100; a roll at or above "Junk Spawn Threshold" spawns
    /// one piece, unless "Maximum Junk Count" pieces are already in the pond.
    /// </summary>
    IEnumerator SpawnJunk()
    {
        if (spawnLoopRunning)
        {
            yield break;
        }
        spawnLoopRunning = true;

        while (true)
        {
            ScoreSystemSettings settings = GS.Instance != null ? GS.Instance.scoreSystemSettings : null;
            float interval = settings != null ? settings.GetJunkSpawnInterval() : ScoreSystemSettings.DefaultJunkSpawnInterval;
            yield return new WaitForSeconds(interval);

            if (!canSpawn)
            {
                continue;
            }

            activeJunks.RemoveAll(j => j == null);
            int max = settings != null ? settings.GetJunkMaxCount() : ScoreSystemSettings.DefaultJunkMaxCount;
            int threshold = settings != null ? settings.GetJunkSpawnThreshold() : ScoreSystemSettings.DefaultJunkSpawnThreshold;
            int roll = Random.Range(1, 101);
            bool spawn = roll >= threshold && activeJunks.Count < max;
            Debug.Log($"[JunkSpawner] Roll {roll} (needs {threshold}+), {activeJunks.Count}/{max} junk in the pond -> {(spawn ? "spawn" : "no junk")}");
            if (spawn)
            {
                SpawnOne();
            }
        }
    }

    private void SpawnOne()
    {
        int randomNo = Random.Range(0, 2);
        float x = randomNo == 0 ? xRange : -xRange;
        Vector2 pos = new Vector2(x, posRefrence.position.y);
        GameObject prefab = junkPrefabs[Random.Range(0, junkPrefabs.Length)];

        GameObject newJunk;
        if (GS.Instance.isLan)
        {
            newJunk = Instantiate(prefab, pos, Quaternion.identity);
            NetworkServer.Spawn(newJunk);
        }
        else
        {
            newJunk = PhotonNetwork.Instantiate(prefab.name, pos, Quaternion.identity);
        }

        if (newJunk == null)
        {
            return;
        }

        float randomXForce = Random.Range(0f, 2f);
        randomXForce = randomNo == 0 ? randomXForce : -randomXForce;
        Rigidbody2D rb = newJunk.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(randomXForce, 0) * moveSpeed; // thrown in from the side
        }
        activeJunks.Add(newJunk);
    }

    public void StopSpawning()  
    {
        canSpawn = false;
    }

    public void DestroyAllJunks()
    {
        foreach (GameObject junk in activeJunks)
        {
            if (junk != null) Destroy(junk);
        }
        activeJunks.Clear();
    }

    void OnDestroy()
    {
        activeJunks.Remove(this.gameObject);
    }
}





}