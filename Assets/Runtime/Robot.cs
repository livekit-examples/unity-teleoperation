using System.Collections;
using LiveKit;
using LiveKit.Proto;
using UnityEngine;

[RequireComponent(typeof(MarkerPoseEmitter))]
public class Robot : MonoBehaviour
{
    [SerializeField] private TokenSourceComponent _tokenSource;
    [SerializeField] private Transform _target;
    [SerializeField] private string _trackName = "pose";
    [SerializeField] private string _markerTopic = "marker-anchor";

    private MarkerPoseEmitter _emitter;
    private Room _room;
    private DataTrackStream _stream;

    public Room Room => _room;

    private Vector3 _pendingPosition;
    private Quaternion _pendingRotation;
    private bool _hasPending;

    void Awake() => _emitter = GetComponent<MarkerPoseEmitter>();

    IEnumerator Start()
    {
        if (_tokenSource == null)
        {
            Debug.LogError("Robot: TokenSource is not assigned.");
            yield break;
        }

        var fetch = _tokenSource.FetchConnectionDetails();
        yield return fetch;
        if (fetch.IsError)
        {
            Debug.LogError($"Robot: failed to fetch connection details: {fetch.Exception}");
            yield break;
        }
        var details = fetch.Result;

        _room = new Room();
        var connect = _room.Connect(details.ServerUrl, details.ParticipantToken, new LiveKit.RoomOptions());
        yield return connect;
        if (connect.IsError)
        {
            Debug.LogError("Robot: failed to connect to room.");
            yield break;
        }
        Debug.Log($"Robot: connected as {_room.LocalParticipant.Identity}");

        _room.DataTrackPublished += OnDataTrackPublished;
        _room.DataReceived += OnDataReceived;
    }

    private void OnDataReceived(byte[] data, Participant participant, DataPacketKind kind, string topic)
    {
        if (topic != _markerTopic) return;
        if (!PoseCodec.TryDecode(data, out var position, out var rotation)) return;
        Debug.Log($"Robot: marker pose received from {participant?.Identity} at {position}.");
        _emitter.Emit(position, rotation);
    }

    private void OnDataTrackPublished(RemoteDataTrack track)
    {
        Debug.Log($"Robot: data track published — name='{track.Info.Name}' from {track.PublisherIdentity}");

        if (track.Info.Name != _trackName)
        {
            Debug.Log($"Robot: ignoring data track '{track.Info.Name}' (expecting '{_trackName}')");
            return;
        }
        if (_stream != null)
        {
            Debug.Log($"Robot: replacing existing '{_trackName}' stream with new publication from {track.PublisherIdentity}");
            _stream.Close();
        }

        _stream = track.Subscribe();
        Debug.Log($"Robot: subscribed to data track '{track.Info.Name}' from {track.PublisherIdentity}");
        StartCoroutine(ReadLoop(_stream));
    }

    private IEnumerator ReadLoop(DataTrackStream stream)
    {
        while (!stream.IsEos)
        {
            var read = stream.ReadFrame();
            yield return read;
            if (!read.IsCurrentReadDone) continue;
            if (PoseCodec.TryDecode(read.Frame.Payload, out var p, out var r))
            {
                _pendingPosition = p;
                _pendingRotation = r;
                _hasPending = true;
            }
        }
    }

    void Update()
    {
        if (!_hasPending || _target == null) return;
        _target.SetPositionAndRotation(_pendingPosition, _pendingRotation);
    }

    void OnDestroy()
    {
        if (_room != null)
        {
            _room.DataTrackPublished -= OnDataTrackPublished;
            _room.DataReceived -= OnDataReceived;
        }
        _stream?.Close();
        _room?.Disconnect();
    }
}
