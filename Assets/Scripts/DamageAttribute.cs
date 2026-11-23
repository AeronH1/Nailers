using UnityEngine;

public class DamageAttribute : Attribute
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        attributeName = "Damage";
        attributeType = "Player";
        attributeValue = 3f;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
