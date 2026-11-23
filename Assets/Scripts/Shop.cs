
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Shop : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private NailThrower nailThrower;
    [SerializeField] private Button buyButton;

    [Header("Shop UI")]
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text selectedNameText;
    [SerializeField] private TMP_Text selectedDescriptionText;
    [SerializeField] private TMP_Text selectedCostText;
    [SerializeField] private TMP_Text statusText;

    private Upgrade selectedUpgrade;

    private void Awake()
    {
        if (buyButton != null)
        {
            buyButton.onClick.AddListener(
                BuySelectedUpgrade);
        }
    }

    private void OnEnable()
    {
        if (playerStats == null)
            playerStats = PlayerStats.Instance;

        if (playerStats != null)
            playerStats.StatsChanged += RefreshUI;

        if (nailThrower != null)
            nailThrower.SetCanThrow(false);

        RefreshUI();
    }

    private void OnDisable()
    {
        if (playerStats != null)
            playerStats.StatsChanged -= RefreshUI;

        if (nailThrower != null)
            nailThrower.SetCanThrow(true);
    }

    private void OnDestroy()
    {
        if (buyButton != null)
        {
            buyButton.onClick.RemoveListener(
                BuySelectedUpgrade);
        }
    }

    // Called when the player clicks an upgrade.
    public void SelectUpgrade(Upgrade upgrade)
    {
        selectedUpgrade = upgrade;
        SetStatus("");
        RefreshUI();
    }

    // Called when the player clicks Buy.
    public void BuySelectedUpgrade()
    {
        BuyUpgrade(selectedUpgrade);
    }

    public bool BuyUpgrade(Upgrade upgrade)
    {
        if (upgrade == null)
        {
            SetStatus("Select an upgrade first.");
            return false;
        }

        if (playerStats == null)
        {
            SetStatus("PlayerStats is missing.");
            return false;
        }

        // Check all effects before taking payment.
        if (!upgrade.CanApply(playerStats, nailThrower))
        {
            SetStatus(
                "This upgrade cannot be purchased.");

            return false;
        }

        if (!playerStats.TrySpendMoney(upgrade.Cost))
        {
            SetStatus("Not enough money.");
            return false;
        }

        // Apply every effect attached to the upgrade.
        upgrade.Apply(playerStats, nailThrower);

        SetStatus(
            "Purchased " + upgrade.UpgradeName + "!");

        RefreshUI();
        return true;
    }

    private void RefreshUI()
    {
        if (moneyText != null)
        {
            moneyText.text = playerStats != null
                ? "Money: " + playerStats.TotalMoney
                : "Money: --";
        }

        if (selectedNameText != null)
        {
            selectedNameText.text = selectedUpgrade != null
                ? selectedUpgrade.UpgradeName
                : "Select an upgrade";
        }

        if (selectedDescriptionText != null)
        {
            selectedDescriptionText.text =
                selectedUpgrade != null
                ? selectedUpgrade.UpgradeDescription
                : "";
        }

        if (selectedCostText != null)
        {
            selectedCostText.text = selectedUpgrade != null
                ? "Cost: " + selectedUpgrade.Cost
                : "Cost: --";
        }

        bool canBuy =
            playerStats != null &&
            selectedUpgrade != null &&
            playerStats.TotalMoney >= selectedUpgrade.Cost &&
            selectedUpgrade.CanApply(
                playerStats, nailThrower);

        if (buyButton != null)
            buyButton.interactable = canBuy;
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;

        if (!string.IsNullOrEmpty(message))
            Debug.Log("Shop: " + message);
    }
}
