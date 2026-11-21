using UnityEngine;
using TMPro;
using System.Text;

public class PlayerHearts : MonoBehaviour
{
    public Damageable playerHealth;
    public TMP_Text heartText;

    void Update()
    {
        if (playerHealth == null || heartText == null)
            return;

        int currentHearts = Mathf.CeilToInt(playerHealth.CurrentHealth);
        int maxHearts = Mathf.CeilToInt(playerHealth.MaxHealth);

        StringBuilder hearts = new StringBuilder();

        for (int i = 0; i < maxHearts; i++)
        {
            if (i < currentHearts)
                hearts.Append("♥ ");
            else
                hearts.Append("♡ ");
        }

        heartText.text = hearts.ToString();
    }
}