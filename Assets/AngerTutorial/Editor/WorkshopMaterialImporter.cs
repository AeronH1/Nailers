using UnityEditor;
using UnityEngine;

namespace Nailers.Anger.Editor
{
    // The team's OBJ palette textures are kept intact, with a URP-compatible
    // material on first import. Never modifies or replaces source OBJ files.
    public sealed class WorkshopMaterialImporter : AssetPostprocessor
    {
        void OnPostprocessMaterial(Material material)
        {
            if (!assetPath.StartsWith("Assets/Models/") && !assetPath.StartsWith("Assets/Characters/") && !assetPath.StartsWith("Assets/ImportedGameplay/")) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            Texture texture = material.mainTexture;
            Color tint = material.color;
            material.shader = shader;
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", .08f);
        }
    }
}
