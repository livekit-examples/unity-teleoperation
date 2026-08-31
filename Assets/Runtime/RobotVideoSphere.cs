using System;
using System.Collections;
using LiveKit;
using UnityEngine;

public class RobotVideoSphere : MonoBehaviour
{
    // The camera publishes the lens model of the frames it is sending as a participant
    // attribute under this key (see zed-open-capture-mac/livekit_stream/main.cpp).
    // Attributes are room state, not a one-shot message, so it is there whether we join
    // before or after the camera does.
    private const string CalibrationAttribute = "camera.calibration";
    private const int SupportedCalibrationVersion = 1;

    [SerializeField] private Teleoperator _teleoperator;
    [SerializeField] private Renderer _target;
    [SerializeField] private string _leftTrackName  = "robot-camera-left";
    [SerializeField] private string _rightTrackName = "robot-camera-right";
    [SerializeField] private string _leftTexturePropertyName  = "_LeftTex";
    [SerializeField] private string _rightTexturePropertyName = "_RightTex";

    [Tooltip("Drive the shader's lens parameters from the calibration the camera publishes. " +
             "Turn off to keep the values authored on the material.")]
    [SerializeField] private bool _usePublishedCalibration = true;

    private static readonly int UndistortId       = Shader.PropertyToID("_Undistort");
    private static readonly int IntrLId           = Shader.PropertyToID("_IntrL");
    private static readonly int IntrRId           = Shader.PropertyToID("_IntrR");
    private static readonly int RadialLId         = Shader.PropertyToID("_RadialL");
    private static readonly int RadialRId         = Shader.PropertyToID("_RadialR");
    private static readonly int TangLId           = Shader.PropertyToID("_TangL");
    private static readonly int TangRId           = Shader.PropertyToID("_TangR");
    private static readonly int FovHId            = Shader.PropertyToID("_FovH");
    private static readonly int FovVId            = Shader.PropertyToID("_FovV");
    private static readonly int PrincipalOffsetId = Shader.PropertyToID("_PrincipalOffset");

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
        _room.ParticipantConnected += OnParticipantConnected;
        _room.ParticipantAttributesChanged += OnParticipantAttributesChanged;

        // Whoever is already in the room may have published their calibration before we
        // connected; the two events above only cover the camera arriving after us.
        foreach (var participant in _room.RemoteParticipants.Values) TryApplyCalibration(participant);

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

    private void OnParticipantConnected(Participant participant) => TryApplyCalibration(participant);

    private void OnParticipantAttributesChanged(Participant participant) => TryApplyCalibration(participant);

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

    private void TryApplyCalibration(Participant participant)
    {
        if (!_usePublishedCalibration || participant == null || _target == null) return;

        var attributes = participant.Attributes;
        if (attributes == null) return;
        if (!attributes.TryGetValue(CalibrationAttribute, out var json) || string.IsNullOrEmpty(json)) return;

        CameraCalibration calibration;
        try
        {
            calibration = JsonUtility.FromJson<CameraCalibration>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"{nameof(RobotVideoSphere)}: could not parse calibration from {participant.Identity}: {e.Message}");
            return;
        }

        if (calibration == null || calibration.left == null || calibration.right == null)
        {
            Debug.LogWarning($"{nameof(RobotVideoSphere)}: incomplete calibration from {participant.Identity}: {json}");
            return;
        }
        if (calibration.version != SupportedCalibrationVersion)
        {
            Debug.LogWarning($"{nameof(RobotVideoSphere)}: calibration from {participant.Identity} is version " +
                             $"{calibration.version}, expected {SupportedCalibrationVersion} — ignoring.");
            return;
        }
        if (calibration.width <= 0 || calibration.height <= 0 || calibration.left.fx <= 0f || calibration.left.fy <= 0f)
        {
            Debug.LogWarning($"{nameof(RobotVideoSphere)}: implausible calibration from {participant.Identity}: {json}");
            return;
        }

        // Guard against a second camera in the room overwriting the one we render.
        if (!string.IsNullOrEmpty(calibration.track)
            && !_leftTrackName.StartsWith(calibration.track, StringComparison.Ordinal)
            && !_rightTrackName.StartsWith(calibration.track, StringComparison.Ordinal))
        {
            Debug.Log($"{nameof(RobotVideoSphere)}: ignoring calibration for unrelated track " +
                      $"'{calibration.track}' from {participant.Identity}.");
            return;
        }

        ApplyCalibration(calibration);

        Debug.Log($"{nameof(RobotVideoSphere)}: applied {(calibration.rectified ? "rectified" : "raw")} calibration " +
                  $"from {participant.Identity} — {calibration.width}x{calibration.height} per eye, " +
                  $"baseline {calibration.baseline_mm:F1} mm.");
    }

    private void ApplyCalibration(CameraCalibration calibration)
    {
        var left  = calibration.left;
        var right = calibration.right;
        float width  = calibration.width;
        float height = calibration.height;

        _target.GetPropertyBlock(_mpb);

        // Raw frames still carry the lens distortion, so the shader has to invert it per
        // ray; rectified frames are already a clean pinhole image and take the cheaper
        // branch. The distortion coefficients are zero in that case, but set either way
        // so the material never keeps stale values from a previous run.
        _mpb.SetFloat(UndistortId, calibration.rectified ? 0f : 1f);

        _mpb.SetVector(IntrLId,   new Vector4(left.fx,  left.fy,  left.cx,  left.cy));
        _mpb.SetVector(IntrRId,   new Vector4(right.fx, right.fy, right.cx, right.cy));
        _mpb.SetVector(RadialLId, new Vector4(left.k1,  left.k2,  left.k3,  0f));
        _mpb.SetVector(RadialRId, new Vector4(right.k1, right.k2, right.k3, 0f));
        _mpb.SetVector(TangLId,   new Vector4(left.p1,  left.p2,  0f, 0f));
        _mpb.SetVector(TangRId,   new Vector4(right.p1, right.p2, 0f, 0f));

        // The pinhole branch wants the same left-eye intrinsics as an FOV plus a shift of
        // the optical centre. Rectification gives both eyes identical intrinsics, so the
        // one set it applies to both is exact.
        _mpb.SetFloat(FovHId, 2f * Mathf.Atan2(width,  2f * left.fx) * Mathf.Rad2Deg);
        _mpb.SetFloat(FovVId, 2f * Mathf.Atan2(height, 2f * left.fy) * Mathf.Rad2Deg);
        _mpb.SetVector(PrincipalOffsetId, new Vector4(left.cx / width - 0.5f, 0.5f - left.cy / height, 0f, 0f));

        _target.SetPropertyBlock(_mpb);
    }

    void OnDestroy()
    {
        if (_room != null)
        {
            _room.TrackSubscribed -= OnTrackSubscribed;
            _room.ParticipantConnected -= OnParticipantConnected;
            _room.ParticipantAttributesChanged -= OnParticipantAttributesChanged;
        }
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

    //
    // Wire format of the "camera.calibration" attribute. Field names are the JSON keys,
    // so they follow the payload rather than C# convention. Pixel units, and cx/cy are
    // measured from the image top-left (OpenCV).
    //
    [Serializable]
    public class CameraCalibration
    {
        public int version;
        public string track;      // track name prefix the calibration belongs to
        public int width;         // per eye
        public int height;
        public bool rectified;    // frames are already undistorted and row-aligned
        public float baseline_mm;
        public EyeCalibration left;
        public EyeCalibration right;
    }

    [Serializable]
    public class EyeCalibration
    {
        public float fx, fy, cx, cy;
        public float k1, k2, k3;  // radial distortion
        public float p1, p2;      // tangential distortion
    }
}
