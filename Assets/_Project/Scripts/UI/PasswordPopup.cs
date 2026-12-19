using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Managers;
using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.UI
{
public class PasswordPopup : MonoBehaviour
{
    public Text passwordInput, passwordInputError;
    private RoomInfo targetRoom;
    public string correctPassword;

    public Button backButton;
    public static PasswordPopup Instance;
    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        GS.Instance.DestroyPreloder();
        BackManager.instance.RegisterScreen(backButton);
    }
    public void Init(RoomInfo room, string correctPwd)
    {
        targetRoom = room;
        correctPassword = correctPwd;
    }

    public void OnJoinClicked()
    {
        if (passwordInput.text.ToString().Trim() == correctPassword.Trim())
        {
            passwordInputError.text = "";
            Debug.Log("Password correct! Joining room...");
            GS.Instance.GeneratePreloder(DashManager.Instance.prefabPanret.transform);
            if(GS.Instance.isLan)
            {
                LANDiscoveryMenu.Instance.JoinRoom();
            }
            else
            {
                PanicAtThePond.Managers.MatchSession.PublishMySid();
                PhotonNetwork.JoinRoom(targetRoom.Name);
            }
            gameObject.SetActive(false);
           // DestroyImmediate(this.gameObject);
        }
        else
        {
            passwordInputError.text = "Please enter a valid password.";
            Debug.LogWarning("Wrong password!");
            // Optionally show error text on UI
        }
    }
    

    public void OnCancelClicked()
    {
        GS.Instance.DestroyPreloder();

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        BackManager.instance.UnregisterScreen();
    }
}

}