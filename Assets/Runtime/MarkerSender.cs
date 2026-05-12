using System.Collections;
using LiveKit;
using UnityEngine;

public class MarkerSender : MonoBehaviour
{
    [SerializeField] private Teleoperator _teleoperator;
    [SerializeField] private string _topic = "marker-anchor";

    private Room _room;
    private Vector3 _lastPosition;
    private Quaternion _lastRotation;
    private bool _hasLast;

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
