using UnityEngine;

public class HealthAttribute : Attribute
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        attributeName = "Health";
        attributeType = "Player";
        attributeValue = 4f;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
