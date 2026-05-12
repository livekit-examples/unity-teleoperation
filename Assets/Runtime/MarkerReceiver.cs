using System.Collections;
using LiveKit;
using LiveKit.Proto;
using UnityEngine;

public class MarkerReceiver : MonoBehaviour
{
    [SerializeField] private Robot _robot;
    [SerializeField] private Transform _target;
    [SerializeField] private string _topic = "marker-anchor";

    private Room _room;

    IEnumerator Start()
    {
        if (_robot == null)
        {
            Debug.LogError($"{nameof(MarkerReceiver)}: Robot is not assigned.");
            yield break;
        }
        while (_robot.Room == null) yield return null;

        _room = _robot.Room;
        _room.DataReceived += OnDataReceived;
        Debug.Log($"{nameof(MarkerReceiver)}: listening on topic '{_topic}'.");
    }

    private void OnDataReceived(byte[] data, Participant participant, DataPacketKind kind, string topic)
    {
        if (topic != _topic) return;
        if (!PoseCodec.TryDecode(data, out var position, out var rotation)) return;
        if (_target == null) return;

        _target.SetPositionAndRotation(position, rotation);
        Debug.Log($"{nameof(MarkerReceiver)}: applied marker pose from {participant?.Identity} at {position}.");
    }

    void OnDestroy()
    {
        if (_room != null) _room.DataReceived -= OnDataReceived;
    }
}
