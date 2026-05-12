using System;
using UnityEngine;

public class MarkerPoseEmitter : MonoBehaviour
{
    public event Action<Vector3, Quaternion> MarkerPosed;

    public void Emit(Vector3 position, Quaternion rotation) => MarkerPosed?.Invoke(position, rotation);
}
