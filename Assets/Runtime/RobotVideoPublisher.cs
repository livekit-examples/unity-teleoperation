using System.Collections;
using LiveKit;
using LiveKit.Proto;
using UnityEngine;

public class RobotVideoPublisher : MonoBehaviour
{
    [SerializeField] private Robot _robot;
    [SerializeField] private Camera _camera;
    [SerializeField] private int _width = 1920;
    [SerializeField] private int _height = 1080;
    [SerializeField] private string _trackName = "robot-camera";
    [SerializeField] private uint _maxBitrate = 1_000_000;
    [SerializeField] private double _maxFramerate = 30;

    private TextureVideoSource _source;
    private LocalVideoTrack _track;
    private Room _room;
    private RenderTexture _renderTexture;
    private bool _ownsRenderTexture;

    IEnumerator Start()
    {
        if (_robot == null)
        {
            Debug.LogError($"{nameof(RobotVideoPublisher)}: Robot is not assigned.");
            yield break;
        }
        if (_camera == null)
        {
            Debug.LogError($"{nameof(RobotVideoPublisher)}: Camera is not assigned.");
            yield break;
        }
        while (_robot.Room == null || !_robot.Room.IsConnected) yield return null;
        _room = _robot.Room;

        if (_camera.targetTexture != null)
        {
            _renderTexture = _camera.targetTexture;
            _ownsRenderTexture = false;
        }
        else
        {
            _renderTexture = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32);
            _renderTexture.Create();
            _camera.targetTexture = _renderTexture;
            _ownsRenderTexture = true;
        }

        _source = new TextureVideoSource(_renderTexture);
        _track = LocalVideoTrack.CreateVideoTrack(_trackName, _source, _room);

        var options = new TrackPublishOptions
        {
            VideoCodec = VideoCodec.H265,
            VideoEncoding = new VideoEncoding { MaxBitrate = _maxBitrate, MaxFramerate = _maxFramerate },
            Simulcast = false,
            Source = TrackSource.SourceCamera,
            // Without this, libwebrtc's default (Balanced) downscales the encoded
            // resolution under bandwidth/CPU pressure even with simulcast off.
            DegradationPreference = DegradationPreference.MaintainResolution,
        };

        var publish = _room.LocalParticipant.PublishTrack(_track, options);
        yield return publish;
        if (publish.IsError)
        {
            Debug.LogError($"{nameof(RobotVideoPublisher)}: failed to publish video track '{_trackName}'.");
            yield break;
        }

        _source.Start();
        StartCoroutine(_source.Update());
        Debug.Log($"{nameof(RobotVideoPublisher)}: published track '{_trackName}' from camera '{_camera.name}' at {_renderTexture.width}x{_renderTexture.height}.");
    }

    void OnDestroy()
    {
        if (_room != null && _track != null)
        {
            try { _room.LocalParticipant.UnpublishTrack(_track, stopOnUnpublish: true); } catch { }
        }
        _source?.Stop();
        _source?.Dispose();

        if (_ownsRenderTexture && _renderTexture != null)
        {
            if (_camera != null && _camera.targetTexture == _renderTexture) _camera.targetTexture = null;
            _renderTexture.Release();
            Destroy(_renderTexture);
        }
    }
}
