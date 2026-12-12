using UnityEngine;
using UnityEngine.UI;

using PanicAtThePond.Controllers;
using PanicAtThePond.Gameplay;
using PanicAtThePond.UI;
using PanicAtThePond.Shop;
using PanicAtThePond.Data;
using PanicAtThePond.Utilities;

namespace PanicAtThePond.Managers
{
public class HungerSystem : MonoBehaviour
{
    public static HungerSystem Instance;

    public Slider hungerBar;
    [SerializeField] private float maxHunger = 100f;
    public float hungerDecreaseSpeed = 5f;

    private float currentHunger;

    public bool canDecrease;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ApplyConfiguredDepletionRate();
        canDecrease = true;
        if (GS.Instance != null && GS.Instance.isTiebreakerRound)
        {
            // The tiebreaker is only about catching the golden fish: no hunger, no worms.
            canDecrease = false;
            if (hungerBar != null) hungerBar.gameObject.SetActive(false);
        }
        currentHunger = maxHunger;
        hungerBar.maxValue = maxHunger;
        hungerBar.value = currentHunger;
    }

    private void ApplyConfiguredDepletionRate()
    {
        if (GS.Instance != null && GS.Instance.scoreSystemSettings != null)
        {
            hungerDecreaseSpeed = GS.Instance.scoreSystemSettings.GetHungerDepletionRate();
        }
    }

    void Update()
    {
        if (!canDecrease) return;

        if (GameManager.Instance != null)
        {
            currentHunger -= hungerDecreaseSpeed * Time.deltaTime;
            currentHunger = Mathf.Clamp(currentHunger, 0f, maxHunger);

            hungerBar.value = currentHunger;

            if (currentHunger <= 0)
            {
                WormSpawner.Instance.StopSpawning();
                JunkSpawner.Instance.StopSpawning();
            }
        }
    }

    /// <summary>
    /// Refills hunger by <paramref name="amount"/> out of 100 of the FULL bar — the Debug Mode
    /// "Hunger Worm Rate amount ../100" setting.
    /// </summary>
    /// <remarks>
    /// This used to add <c>amount</c> percent of the CURRENT value, so a worm restored less the
    /// hungrier the fish was (almost nothing near starving) and changing the setting barely showed
    /// in play.
    /// </remarks>
    public void AddHunger(float amount)
    {
        currentHunger += maxHunger * amount / 100f;
        currentHunger = Mathf.Clamp(currentHunger, 0f, maxHunger);
        hungerBar.value = currentHunger;
    }

    public void ResetHungerToFull(bool allowDepletion)
    {
        currentHunger = maxHunger;
        if (hungerBar != null)
        {
            hungerBar.maxValue = maxHunger;
            hungerBar.value = currentHunger;
        }

        canDecrease = allowDepletion;
    }
}

}