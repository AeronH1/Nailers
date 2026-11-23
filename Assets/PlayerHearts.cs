using UnityEngine;
using TMPro;
using System.Text;

public class PlayerHearts : MonoBehaviour
{
    public Damageable playerHealth;
    public TMP_Text heartText;
    [Tooltip("Draw pixel hearts above the player when no TMP label is assigned.")]
    public bool drawWorldFallback = true;
    public float worldHeight = 2.05f;
    private Texture2D fullHeart, emptyHeart;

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

    void OnGUI()
    {
        if (!drawWorldFallback || heartText != null || playerHealth == null || Camera.main == null) return;
        Vector3 point = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * worldHeight);
        if (point.z <= 0) return;
        if (fullHeart == null)
        {
            fullHeart = MakeHeart(new Color(1f, .34f, .28f));
            emptyHeart = MakeHeart(new Color(.25f, .31f, .36f));
        }
        int count = Mathf.Clamp(Mathf.CeilToInt(playerHealth.MaxHealth), 1, 4);
        int filled = Mathf.CeilToInt(playerHealth.CurrentHealth);
        float size = Mathf.Clamp(Screen.height / 48f, 13, 23);
        float left = point.x - count * size * .5f;
        Color old = GUI.color;
        for (int i = 0; i < count; i++)
        {
            Rect r = new Rect(left + i * size, Screen.height - point.y, size - 2, size - 2);
            GUI.color = new Color(0, 0, 0, .7f);
            GUI.DrawTexture(new Rect(r.x + 1, r.y + 2, r.width, r.height), fullHeart);
            GUI.color = Color.white;
            GUI.DrawTexture(r, i < filled ? fullHeart : emptyHeart);
        }
        GUI.color = old;
    }

    static Texture2D MakeHeart(Color color)
    {
        string[] pixels = {"00000000000", "01110011100", "11111111110", "11111111110", "11111111110", "01111111100", "00111111000", "00011110000", "00001100000", "00000000000"};
        var texture = new Texture2D(11, 10, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 11; x++)
                texture.SetPixel(x, 9 - y, pixels[y][x] == '1' ? color : Color.clear);
        texture.Apply();
        return texture;
    }

    void OnDestroy()
    {
        if (fullHeart != null) Destroy(fullHeart);
        if (emptyHeart != null) Destroy(emptyHeart);
    }
}
