
using UnityEngine;

[DisallowMultipleComponent]
public class Upgrade : MonoBehaviour
{
    [Header("Upgrade Information")]
    [SerializeField] private string upgradeName = "New Upgrade";

    [TextArea(2, 4)]
    [SerializeField] private string upgradeDescription;

    [Min(0)]
    [SerializeField] private int cost = 10;

    [SerializeField] private bool repeatable = false;

    private bool hasBeenPurchased = false;
    private UpgradeEffect[] effects;

    public string UpgradeName => upgradeName;
    public string UpgradeDescription => upgradeDescription;
    public int Cost => cost;
    public bool Repeatable => repeatable;
    public bool HasBeenPurchased => hasBeenPurchased;

    public void Configure(string title, string description, int price, bool canRepeat = false)
    {
        upgradeName = title;
        upgradeDescription = description;
        cost = Mathf.Max(0, price);
        repeatable = canRepeat;
        hasBeenPurchased = false;
        // Effects may be added immediately after the Upgrade component.
        effects = GetComponents<UpgradeEffect>();
    }

    // The player already owns this one-time upgrade (bought in an earlier level).
    public void MarkPurchased()
    {
        if (!repeatable)
            hasBeenPurchased = true;
    }

    private void Awake()
    {
        // Find all effects attached to this upgrade.
        effects = GetComponents<UpgradeEffect>();
    }

    public bool CanApply(
        PlayerStats player,
        NailThrower thrower)
    {
        if (!repeatable && hasBeenPurchased)
            return false;

        if (effects == null || effects.Length == 0)
            return false;

        // Every effect must be ready to apply.
        foreach (UpgradeEffect effect in effects)
        {
            if (effect == null ||
                !effect.CanApply(player, thrower))
            {
                return false;
            }
        }

        return true;
    }

    // Called by Shop after payment succeeds.
    public void Apply(
        PlayerStats player,
        NailThrower thrower)
    {
        if (!CanApply(player, thrower))
            return;

        foreach (UpgradeEffect effect in effects)
        {
            effect.Apply(player, thrower);
        }

        if (!repeatable)
            hasBeenPurchased = true;
    }
}
