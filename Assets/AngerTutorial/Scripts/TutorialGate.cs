using UnityEngine;

namespace Nailers.Anger
{
    public sealed class TutorialGate : MonoBehaviour
    {
        public bool Open { get; private set; }
        Vector3 closedPosition;
        Collider[] colliders;
        void Awake() { closedPosition = transform.localPosition; colliders = GetComponentsInChildren<Collider>(); }
        public void SetOpen(bool value)
        {
            Open = value;
            foreach (Collider c in colliders) c.enabled = !value;
        }
        void Update()
        {
            Vector3 target = closedPosition + (Open ? Vector3.down * 2.8f : Vector3.zero);
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, 4.5f * Time.deltaTime);
        }
    }
}
