using UnityEngine;

public class MarkerReceiver : MonoBehaviour
{
    [SerializeField] private MarkerPoseEmitter _source;
    [SerializeField] private Transform _target;

    void OnEnable()
    {
        if (_source == null)
        {
            Debug.LogError($"{nameof(MarkerReceiver)}: source is not assigned.");
            return;
        }
        _source.MarkerPosed += OnMarkerPosed;
    }

    void OnDisable()
    {
        if (_source != null) _source.MarkerPosed -= OnMarkerPosed;
    }

    private void OnMarkerPosed(Vector3 position, Quaternion rotation)
    {
        if (_target == null) return;
        _target.SetPositionAndRotation(position, rotation);
        Debug.Log($"{nameof(MarkerReceiver)}: applied marker pose at {position}.");
    }
}
