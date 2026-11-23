using UnityEngine;

namespace Nailers.Anger
{
    public sealed class TutorialEffect : MonoBehaviour
    {
        public float lifetime = .3f;
        public Vector3 velocity;
        public bool grow;
        float age;
        Vector3 initialScale;
        void Awake() { initialScale = transform.localScale; }
        void Update()
        {
            age += Time.deltaTime;
            transform.position += velocity * Time.deltaTime;
            float t = Mathf.Clamp01(age / lifetime);
            transform.localScale = initialScale * (grow ? 1 + t * 2 : 1 - t);
            if (age >= lifetime) Destroy(gameObject);
        }
    }
}
