using System.Linq;
using UnityEditor;
using UnityEditor.XR.ARSubsystems;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

public static class FindReferenceImageLibraries
{
    [MenuItem("Tools/List XR Reference Image Libraries")]
    public static void List()
    {
        var guids = AssetDatabase.FindAssets($"t:{nameof(XRReferenceImageLibrary)}");
        Debug.Log($"Found {guids.Length} XRReferenceImageLibrary asset(s).");
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(path);
            Debug.Log($"  GUID={guid}  Path={path}  Name={lib?.name}  Images={lib?.count}");
            if (lib != null)
            {
                for (var i = 0; i < lib.count; i++)
                {
                    var img = lib[i];
                    Debug.Log($"    [{i}] Name='{img.name}' Texture={(img.texture != null ? img.texture.name : "<null>")} SpecifySize={img.specifySize} Size={img.size}");
                }
            }
        }
    }

    [MenuItem("Tools/Fix XR Reference Image Libraries (match texture by name)")]
    public static void Fix()
    {
        var libraryGuids = AssetDatabase.FindAssets($"t:{nameof(XRReferenceImageLibrary)}");
        var fixedCount = 0;

        foreach (var guid in libraryGuids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/")) continue;

            var lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(path);
            if (lib == null) continue;

            for (var i = 0; i < lib.count; i++)
            {
                var img = lib[i];
                if (img.texture != null) continue;

                var texture = FindTextureByName(img.name);
                if (texture == null)
                {
                    Debug.LogWarning($"  [{i}] '{img.name}' has no texture and no Texture2D named '{img.name}' was found in the project.");
                    continue;
                }

                lib.SetTexture(i, texture, keepTexture: true);
                Debug.Log($"  [{i}] '{img.name}' → linked to '{AssetDatabase.GetAssetPath(texture)}'");
                fixedCount++;
            }

            EditorUtility.SetDirty(lib);
        }

        if (fixedCount > 0) AssetDatabase.SaveAssets();
        Debug.Log($"Fixed {fixedCount} empty texture slot(s).");
    }

    private static Texture2D FindTextureByName(string name)
    {
        var guids = AssetDatabase.FindAssets($"{name} t:Texture2D");
        return guids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == name)
            .Select(AssetDatabase.LoadAssetAtPath<Texture2D>)
            .FirstOrDefault(t => t != null);
    }
}
