using System.Collections;
using LiveKit;
using UnityEngine;
using UnityEngine.UI;

public class RobotVideoView : MonoBehaviour
{
    [SerializeField] private Teleoperator _teleoperator;
    [SerializeField] private RawImage _target;
    [SerializeField] private string _trackName = "robot-camera";

    private Room _room;
    private VideoStream _stream;

    IEnumerator Start()
    {
        if (_teleoperator == null)
        {
            Debug.LogError($"{nameof(RobotVideoView)}: Teleoperator is not assigned.");
            yield break;
        }
        if (_target == null)
        {
            Debug.LogError($"{nameof(RobotVideoView)}: RawImage target is not assigned.");
            yield break;
        }
        while (_teleoperator.Room == null) yield return null;
        _room = _teleoperator.Room;

        _room.TrackSubscribed += OnTrackSubscribed;
        Debug.Log($"{nameof(RobotVideoView)}: listening for video track '{_trackName}'.");
    }

    private void OnTrackSubscribed(IRemoteTrack track, RemoteTrackPublication publication, RemoteParticipant participant)
    {
        if (publication.Name != _trackName) return;
        if (track is not RemoteVideoTrack videoTrack) return;
        if (_stream != null) return;

        _stream = new VideoStream(videoTrack);
        _stream.TextureReceived += OnTextureReceived;
        _stream.Start();
        StartCoroutine(_stream.Update());
        Debug.Log($"{nameof(RobotVideoView)}: bound video track '{_trackName}' from {participant.Identity}.");
    }

    private void OnTextureReceived(Texture texture)
    {
        if (_target != null) _target.texture = texture;
    }

    void OnDestroy()
    {
        if (_room != null) _room.TrackSubscribed -= OnTrackSubscribed;
        if (_stream != null)
        {
            _stream.TextureReceived -= OnTextureReceived;
            _stream.Stop();
            _stream.Dispose();
            _stream = null;
        }
    }
}
