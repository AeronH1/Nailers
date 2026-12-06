using UnityEngine;
using UnityEngine.Rendering.Universal;

/***************************************************************
*file: LevelLighting.cs
*author: Aaron Hamm
*class: CS 4700 – Game Development
*assignment: Semester Project
*date last modified: 12/4/2026
*
*purpose: Controls the lighting setup for each level.
*
****************************************************************/

public static class LevelLighting
{
    public static readonly Color SunColor = new Color(1f, .84f, .72f);
    public static readonly Quaternion SunAngle = Quaternion.Euler(52, -32, 0);
    public static readonly Color Ambient = new Color(.49f, .54f, .6f);
    public static readonly Color Background = new Color(.02f, .03f, .04f, 1f);

    // sun: the level's sunlight (may be null: the first directional light is used).
    // tint: multiplies the sun and ambient colours (white = no tint).
    public static void Apply(Light sun, Camera camera) => Apply(sun, camera, Color.white);

    public static void Apply(Light sun, Camera camera, Color tint)
    {
        if (sun == null)
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.enabled) { sun = light; break; }
        if (sun != null)
        {
            sun.transform.rotation = SunAngle;
            sun.color = SunColor * tint;
            sun.intensity = 1f;
            sun.shadows = LightShadows.None;
            sun.enabled = true;
        }
        // A second directional light would light the level twice (and add shadows).
        foreach (var light in Object.FindObjectsByType<Light>())
            if (light != sun && light.type == LightType.Directional) light.enabled = false;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient * tint;
        RenderSettings.fog = false;

        if (camera != null)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            var urp = camera.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = false;
        }
    }

    public static void Apply(Transform sun, Camera camera, Color tint) => Apply(sun != null ? sun.GetComponent<Light>() : null, camera, tint);
    public static void Apply(Transform sun, Camera camera) => Apply(sun, camera, Color.white);
}
