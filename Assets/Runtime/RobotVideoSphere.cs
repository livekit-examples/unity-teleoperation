using System.Collections;
using LiveKit;
using UnityEngine;

public class RobotVideoSphere : MonoBehaviour
{
    [SerializeField] private Teleoperator _teleoperator;
    [SerializeField] private Renderer _target;
    [SerializeField] private string _leftTrackName  = "robot-camera-left";
    [SerializeField] private string _rightTrackName = "robot-camera-right";
    [SerializeField] private string _leftTexturePropertyName  = "_LeftTex";
    [SerializeField] private string _rightTexturePropertyName = "_RightTex";

    private Room _room;
    private VideoStream _leftStream;
    private VideoStream _rightStream;
    private MaterialPropertyBlock _mpb;
    private int _leftPropId;
    private int _rightPropId;

    IEnumerator Start()
    {
        if (_teleoperator == null)
        {
            Debug.LogError($"{nameof(RobotVideoSphere)}: Teleoperator is not assigned.");
            yield break;
        }
        if (_target == null)
        {
            Debug.LogError($"{nameof(RobotVideoSphere)}: Renderer target is not assigned.");
            yield break;
        }

        _mpb = new MaterialPropertyBlock();
        _leftPropId  = Shader.PropertyToID(_leftTexturePropertyName);
        _rightPropId = Shader.PropertyToID(_rightTexturePropertyName);

        while (_teleoperator.Room == null) yield return null;
        _room = _teleoperator.Room;

        _room.TrackSubscribed += OnTrackSubscribed;
        Debug.Log($"{nameof(RobotVideoSphere)}: listening for video tracks '{_leftTrackName}' and '{_rightTrackName}'.");
    }

    private void OnTrackSubscribed(IRemoteTrack track, RemoteTrackPublication publication, RemoteParticipant participant)
    {
        if (track is not RemoteVideoTrack videoTrack) return;

        if (publication.Name == _leftTrackName && _leftStream == null)
        {
            _leftStream = BindStream(videoTrack, _leftPropId);
            Debug.Log($"{nameof(RobotVideoSphere)}: bound left track '{_leftTrackName}' from {participant.Identity}.");
        }
        else if (publication.Name == _rightTrackName && _rightStream == null)
        {
            _rightStream = BindStream(videoTrack, _rightPropId);
            Debug.Log($"{nameof(RobotVideoSphere)}: bound right track '{_rightTrackName}' from {participant.Identity}.");
        }
    }

    private VideoStream BindStream(RemoteVideoTrack videoTrack, int propId)
    {
        var stream = new VideoStream(videoTrack);
        stream.TextureReceived += texture => ApplyTexture(propId, texture);
        stream.Start();
        StartCoroutine(stream.Update());
        return stream;
    }

    private void ApplyTexture(int propId, Texture texture)
    {
        if (_target == null) return;
        _target.GetPropertyBlock(_mpb);
        _mpb.SetTexture(propId, texture);
        _target.SetPropertyBlock(_mpb);
    }

    void OnDestroy()
    {
        if (_room != null) _room.TrackSubscribed -= OnTrackSubscribed;
        DisposeStream(ref _leftStream);
        DisposeStream(ref _rightStream);
    }

    private static void DisposeStream(ref VideoStream stream)
    {
        if (stream == null) return;
        stream.Stop();
        stream.Dispose();
        stream = null;
    }
}
