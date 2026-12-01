using UnityEngine;

namespace Nailers.Depression
{
    // Coins dropped by defeated enemies (same as the Anger tutorial's CoinPickup).
    public sealed class LevelCoin : MonoBehaviour
    {
        public DepressionLevelDirector Director;
        public int Value = 3;
        [System.NonSerialized] public DepressionLevelDirector.Room Room;
        float age;
        Vector3 initial;

        void Start() { initial = transform.position; }

        void Update()
        {
            if (Time.timeScale == 0 || Director == null || !Director.CanCollect) return;
            age += Time.deltaTime;
            transform.position = initial + Vector3.up * (Mathf.Sin(age * 3) * .07f);
            transform.Rotate(0, 90 * Time.deltaTime, 0, Space.World);
            Vector3 delta = Director.PlayerTransform.position - transform.position; delta.y = 0;
            if (delta.sqrMagnitude > 1.35f * 1.35f) return;
            Director.CollectCoins(Value);
            Destroy(gameObject);
        }
    }
}
