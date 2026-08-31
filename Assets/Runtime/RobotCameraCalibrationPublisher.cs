using System.Collections;
using System.Collections.Generic;
using LiveKit;
using UnityEngine;

//
// Advertises the simulated stereo rig's lens model as the "camera.calibration" participant
// attribute — the same contract the real ZED streamer publishes, so the viewer needs no
// idea which one it is talking to.
//
// The values are read back out of the cameras themselves rather than duplicated here, so
// whatever the two cameras are set to in the Inspector is what gets advertised. Keep them
// physical and matched to the real ZED Mini and the simulated feed lands on the video
// sphere with the same geometry as the real one.
//
public class RobotCameraCalibrationPublisher : MonoBehaviour
{
    [SerializeField] private Robot _robot;
    [SerializeField] private Camera _leftCamera;
    [SerializeField] private Camera _rightCamera;

    [Tooltip("Track name prefix shared by the -left/-right video tracks.")]
    [SerializeField] private string _trackName = "robot-camera";

    IEnumerator Start()
    {
        if (_robot == null)
        {
            Debug.LogError($"{nameof(RobotCameraCalibrationPublisher)}: Robot is not assigned.");
            yield break;
        }
        if (_leftCamera == null || _rightCamera == null)
        {
            Debug.LogError($"{nameof(RobotCameraCalibrationPublisher)}: both eye cameras must be assigned.");
            yield break;
        }

        while (_robot.Room == null || !_robot.Room.IsConnected) yield return null;

        // RobotVideoPublisher assigns each camera's render texture once the room is up, and
        // a camera's projection only settles on the published frame size after that.
        while (_leftCamera.targetTexture == null || _rightCamera.targetTexture == null) yield return null;

        var texture = _leftCamera.targetTexture;
        if (_rightCamera.targetTexture.width != texture.width || _rightCamera.targetTexture.height != texture.height)
        {
            Debug.LogWarning($"{nameof(RobotCameraCalibrationPublisher)}: the eyes render at different sizes " +
                             $"({texture.width}x{texture.height} vs " +
                             $"{_rightCamera.targetTexture.width}x{_rightCamera.targetTexture.height}); " +
                             "publishing the left eye's size, which the viewer will apply to both.");
        }

        var calibration = new CameraCalibration
        {
            track = _trackName,
            width = texture.width,
            height = texture.height,
            // A Unity camera is an ideal pinhole — nothing for the viewer to undistort —
            // which is the same state the real camera is in once it rectifies.
            rectified = true,
            baseline_mm = Vector3.Distance(_leftCamera.transform.position, _rightCamera.transform.position) * 1000f,
            left = EyeCalibration.FromCamera(_leftCamera, texture.width, texture.height),
            right = EyeCalibration.FromCamera(_rightCamera, texture.width, texture.height),
        };

        var json = JsonUtility.ToJson(calibration);
        var attributes = new Dictionary<string, string> { [CameraCalibration.AttributeKey] = json };

        var set = _robot.Room.LocalParticipant.SetAttributes(attributes);
        yield return set;
        if (set.IsError)
        {
            Debug.LogError($"{nameof(RobotCameraCalibrationPublisher)}: failed to publish " +
                           $"'{CameraCalibration.AttributeKey}' (needs canUpdateOwnMetadata in the token).");
            yield break;
        }

        Debug.Log($"{nameof(RobotCameraCalibrationPublisher)}: published {CameraCalibration.AttributeKey} = {json}");
    }
}
