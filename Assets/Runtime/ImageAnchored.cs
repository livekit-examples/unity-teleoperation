using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ImageAnchored : MonoBehaviour
{
    [SerializeField] private ARTrackedImageManager _manager;
    [SerializeField] private string _imageName = "Marker";
    [SerializeField] private bool _follow = true;
    [SerializeField] private Transform _mockMarker;
    [SerializeField] private MarkerSender _markerSender;

    void OnEnable()
    {
        if (_manager == null) _manager = FindAnyObjectByType<ARTrackedImageManager>();
        if (_manager == null)
        {
            Debug.LogError($"{nameof(ImageAnchored)}: no ARTrackedImageManager found in scene.");
            enabled = false;
            return;
        }
        _manager.trackablesChanged.AddListener(OnChanged);
    }

    void OnDisable()
    {
        if (_manager != null) _manager.trackablesChanged.RemoveListener(OnChanged);
    }

    private void OnChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        foreach (var img in args.added) TryApply(img);
        foreach (var img in args.updated) TryApply(img);
    }

    private void TryApply(ARTrackedImage image)
    {
        if (image.referenceImage.name != _imageName) return;
        if (image.trackingState != TrackingState.Tracking) return;

        transform.SetPositionAndRotation(image.transform.position, image.transform.rotation);
        Debug.Log($"{nameof(ImageAnchored)}: snapped to '{_imageName}' at {image.transform.position}");

        if (_markerSender != null) _markerSender.Send(image.transform.position, image.transform.rotation);

        if (!_follow) _manager.trackablesChanged.RemoveListener(OnChanged);
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            MockDetect();
    }

    public void MockDetect()
    {
        if (_mockMarker == null)
        {
            Debug.LogWarning($"{nameof(ImageAnchored)}: MockDetect called but _mockMarker is not assigned.");
            return;
        }
        transform.SetPositionAndRotation(_mockMarker.position, _mockMarker.rotation);
        Debug.Log($"{nameof(ImageAnchored)}: mock-snapped to '{_mockMarker.name}' at {_mockMarker.position}");

        if (_markerSender != null) _markerSender.Send(_mockMarker.position, _mockMarker.rotation);
    }
}
