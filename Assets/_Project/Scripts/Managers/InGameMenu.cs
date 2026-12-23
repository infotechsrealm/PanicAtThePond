using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class InGameMenu : MonoBehaviourPunCallbacks
{
    public static InGameMenu Instance;

    public GameObject settingUI;       // Reference to the whole pause menu UI

    [SerializeField] private List<GameObject> Objects = new List<GameObject>();
    public GameObject preloder;


    private void Awake()
    {
        Instance = this;
    }
    private void Start()
    {
        CallenableObjects();
    }

    public void CallenableObjects()
    {
        StartCoroutine(enableObjects());

    }

    public  IEnumerator enableObjects()
    {
        yield return new WaitForSeconds(2f);
        for (int i = 0; i < Objects.Count; i++)
        {
            if (!Objects[i].activeSelf)
            {
                Objects[i].SetActive(true);
            }
        }
        preloder.SetActive(false);
    }

    /// <summary>Leaves the match and its lobby and goes back to the main menu.</summary>
    public void QuitToMainMenu()
    {
        Debug.Log("[Menu] Leaving the match for the main menu.");
        if (GS.Instance.isLan)
        {
            if (Mirror.NetworkServer.active && Mirror.NetworkClient.isConnected) Mirror.NetworkManager.singleton.StopHost();
            else if (Mirror.NetworkServer.active) Mirror.NetworkManager.singleton.StopServer();
            else if (Mirror.NetworkClient.active) Mirror.NetworkManager.singleton.StopClient();
        }
        else if (PhotonNetwork.InRoom)
        {
            PhotonNetwork.LeaveRoom(); // OnLeftRoom loads the menu
            return;
        }
        SceneManager.LoadScene("Dash");
    }

    public override void OnLeftRoom()
    {
        SceneManager.LoadScene("Dash");
    }

    public void SettingEnable()
    {
        settingUI.SetActive(true);
        if (GS.Instance.isLan)
        {
            if (GameManager.Instance != null)
            {
                if (GameManager.Instance.myFish != null)
                {
                    GameManager.Instance.myFish.fishController_Mirror.CallGamePause(true);
                }
            }
        }
        else
        {
            if (GameManager.Instance != null && GameManager.Instance.myFish != null)
            {
                GameManager.Instance.myFish.CallGamePauseRPC(true);
            }
        }
    }
}

}