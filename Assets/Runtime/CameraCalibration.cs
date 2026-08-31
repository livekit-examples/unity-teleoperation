using System;
using UnityEngine;

//
// Wire format of the "camera.calibration" participant attribute: the lens model of the
// frames a camera is publishing, so a viewer can reproject them without anyone typing the
// numbers in. Two producers write this shape — the real ZED streamer from C++
// (zed-open-capture-mac/livekit_stream/main.cpp) and RobotCameraCalibrationPublisher for
// the simulated robot — and RobotVideoSphere consumes it.
//
// Field names are the JSON keys, so they follow the payload rather than C# convention.
// Units are pixels of one eye's frame; cx/cy are measured from the image top-left
// (OpenCV convention), which is upside down relative to Unity's bottom-up v.
//
[Serializable]
public class CameraCalibration
{
    public const string AttributeKey = "camera.calibration";
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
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

    //
    // Reads the intrinsics back out of a Unity camera's own projection matrix, so whatever
    // the camera actually is — physical properties, gate fit, aspect — the published
    // numbers describe the pixels it renders, with no second copy of the lens maths to
    // drift. Unity builds the matrix as
    //
    //     m00 = 2·fx/W    m11 = 2·fy/H    m02 = 1 − 2·cx/W    m12 = 2·cy/H − 1
    //
    // (m02/m12 are twice the gate-fitted lens shift). A Unity camera is an ideal pinhole,
    // so the distortion terms stay zero.
    //
    public static EyeCalibration FromCamera(Camera camera, int width, int height)
    {
        var projection = camera.projectionMatrix;
        return new EyeCalibration
        {
            fx = projection.m00 * width * 0.5f,
            fy = projection.m11 * height * 0.5f,
            cx = (1f - projection.m02) * width * 0.5f,
            cy = (1f + projection.m12) * height * 0.5f,
        };
    }
}
