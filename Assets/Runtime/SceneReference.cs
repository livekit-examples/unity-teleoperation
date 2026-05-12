using System;
using UnityEngine;

[Serializable]
public class SceneReference : ISerializationCallbackReceiver
{
#if UNITY_EDITOR
    [SerializeField] private UnityEditor.SceneAsset _sceneAsset;
#endif
    [SerializeField, HideInInspector] private string _sceneName;

    public string SceneName => _sceneName;

    public void OnBeforeSerialize()
    {
#if UNITY_EDITOR
        _sceneName = _sceneAsset != null ? _sceneAsset.name : string.Empty;
#endif
    }

    public void OnAfterDeserialize() { }
}
