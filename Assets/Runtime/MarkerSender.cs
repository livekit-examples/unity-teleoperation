using System.Collections;
using LiveKit;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(MarkerPoseEmitter))]
public class MarkerSender : MonoBehaviour
{
    [SerializeField] private Teleoperator _teleoperator;
    [SerializeField] private string _topic = "marker-anchor";

    [SerializeField] private ARTrackedImageManager _manager;
    [SerializeField] private string _imageName = "Marker";
    [SerializeField] private bool _follow = true;
    [SerializeField] private Transform _mockMarker;

    private MarkerPoseEmitter _emitter;
    private Room _room;
    private Vector3 _lastPosition;
    private Quaternion _lastRotation;
    private bool _hasLast;

    void Awake() => _emitter = GetComponent<MarkerPoseEmitter>();

    void OnEnable()
    {
        if (_manager == null) _manager = FindAnyObjectByType<ARTrackedImageManager>();
        if (_manager != null) _manager.trackablesChanged.AddListener(OnTrackablesChanged);
    }

    void OnDisable()
    {
        if (_manager != null) _manager.trackablesChanged.RemoveListener(OnTrackablesChanged);
    }

    IEnumerator Start()
    {
        if (_teleoperator == null)
        {
            Debug.LogError($"{nameof(MarkerSender)}: Teleoperator is not assigned.");
            yield break;
        }
        while (_teleoperator.Room == null) yield return null;

        _room = _teleoperator.Room;
        _room.ParticipantConnected += OnParticipantConnected;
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
            Debug.LogWarning($"{nameof(MarkerSender)}: MockDetect called but _mockMarker is not assigned.");
            return;
        }
        Debug.Log($"{nameof(MarkerSender)}: mock-detected '{_mockMarker.name}' at {_mockMarker.position}");
        Send(_mockMarker.position, _mockMarker.rotation);
    }

    private void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        foreach (var img in args.added) TryApply(img);
        foreach (var img in args.updated) TryApply(img);
    }

    private void TryApply(ARTrackedImage image)
    {
        if (image.referenceImage.name != _imageName) return;
        if (image.trackingState != TrackingState.Tracking) return;

        Debug.Log($"{nameof(MarkerSender)}: detected '{_imageName}' at {image.transform.position}");
        Send(image.transform.position, image.transform.rotation);

        if (!_follow && _manager != null)
            _manager.trackablesChanged.RemoveListener(OnTrackablesChanged);
    }

    public void Send(Vector3 position, Quaternion rotation)
    {
        var room = _teleoperator != null ? _teleoperator.Room : null;
        if (room == null)
        {
            Debug.LogWarning($"{nameof(MarkerSender)}: room not ready, dropping marker pose.");
            return;
        }

        _lastPosition = position;
        _lastRotation = rotation;
        _hasLast = true;

        var payload = PoseCodec.Encode(position, rotation);
        room.LocalParticipant.PublishData(payload, destination_identities: null, reliable: true, topic: _topic);
        Debug.Log($"{nameof(MarkerSender)}: sent marker pose on topic '{_topic}' at {position}.");

        _emitter.Emit(position, rotation);
    }

    private void OnParticipantConnected(Participant participant)
    {
        if (!_hasLast || _room == null || participant == null) return;

        var payload = PoseCodec.Encode(_lastPosition, _lastRotation);
        _room.LocalParticipant.PublishData(payload, destination_identities: new[] { participant.Identity }, reliable: true, topic: _topic);
        Debug.Log($"{nameof(MarkerSender)}: resent marker pose to late joiner '{participant.Identity}'.");
    }

    void OnDestroy()
    {
        if (_room != null) _room.ParticipantConnected -= OnParticipantConnected;
    }
}
