using System.Collections;
using LiveKit;
using UnityEngine;

public class Teleoperator : MonoBehaviour
{
    [SerializeField] private TokenSourceComponent _tokenSource;
    [SerializeField] private Transform _source;
    [SerializeField] private string _trackName = "pose";

    private Room _room;
    private LocalDataTrack _track;

    public Room Room => _room;

    IEnumerator Start()
    {
        if (_tokenSource == null)
        {
            Debug.LogError("Teleoperator: TokenSource is not assigned.");
            yield break;
        }

        var fetch = _tokenSource.FetchConnectionDetails();
        yield return fetch;
        if (fetch.IsError)
        {
            Debug.LogError($"Teleoperator: failed to fetch connection details: {fetch.Exception}");
            yield break;
        }
        var details = fetch.Result;

        _room = new Room();
        // Adaptive stream downsamples subscribed video to the renderer's perceived
        // on-screen size. On the video sphere that footprint reads as small, so the
        // server sends a low simulcast layer. Disable it to always get full resolution.
        var roomOptions = new RoomOptions { AdaptiveStream = false };
        var connect = _room.Connect(details.ServerUrl, details.ParticipantToken, roomOptions);
        yield return connect;
        if (connect.IsError)
        {
            Debug.LogError("Teleoperator: failed to connect to room.");
            yield break;
        }
        Debug.Log($"Teleoperator: connected as {_room.LocalParticipant.Identity}");

        var publish = _room.LocalParticipant.PublishDataTrack(_trackName);
        yield return publish;
        if (publish.IsError)
        {
            Debug.LogError($"Teleoperator: failed to publish data track: {publish.Error.Message}");
            yield break;
        }
        _track = publish.Track;
        Debug.Log($"Teleoperator: published data track '{_track.Info.Name}'");

        _room.ParticipantConnected += OnParticipantConnected;
    }

    private void OnParticipantConnected(Participant participant)
    {
        Debug.Log($"Teleoperator: participant '{participant.Identity}' joined, republishing data track.");
        StartCoroutine(RepublishTrack());
    }

    private IEnumerator RepublishTrack()
    {
        if (_track != null)
        {
            _track.Unpublish();
            _track = null;
        }

        var publish = _room.LocalParticipant.PublishDataTrack(_trackName);
        yield return publish;
        if (publish.IsError)
        {
            Debug.LogError($"Teleoperator: failed to republish data track: {publish.Error.Message}");
            yield break;
        }
        _track = publish.Track;
        Debug.Log($"Teleoperator: republished data track '{_track.Info.Name}'");
    }

    void Update()
    {
        if (_track == null || _source == null) return;

        var payload = PoseCodec.Encode(_source.position, _source.rotation);
        try
        {
            _track.TryPush(new DataTrackFrame(payload));
        }
        catch (PushFrameError e)
        {
            Debug.LogWarning($"Teleoperator: TryPush failed: {e.Message}");
        }
    }

    void OnDestroy()
    {
        if (_room != null) _room.ParticipantConnected -= OnParticipantConnected;
        try { _track?.Unpublish(); } catch { }
        _room?.Disconnect();
    }
}
