# Unity Teleoperation

VR teleoperation over [LiveKit](https://livekit.io). A Quest headset streams its head pose to a
robot; the robot streams back a stereo camera feed, which the headset renders on the inside of a
head-locked sphere so the operator looks around from the robot's eyes.

The robot end is either the **Unity simulation** in this repo or a **real ZED Mini**, published by
a separate C++ app, `livekit_stream` (see [The real camera](#the-real-camera)). Both ends speak the
same LiveKit room, publish the same track names, and describe their lenses with the same metadata,
so the headset app does not need to know which one it is talking to.

## How it works

```
   OPERATOR                                                ROBOT
   Quest headset, or Teleoperator.unity                    Robot.unity, or the real ZED Mini
  ┌────────────────────────────────┐                      ┌─────────────────────────────────┐
  │ Teleoperator                   │   data track "pose"  │ Robot                           │
  │   head pose, 28 bytes/frame  ──┼─────────────────────►│   applies it to the robot root  │
  │                                │                      │                                 │
  │ RobotVideoSphere               │   video tracks       │ RobotVideoPublisher  x2         │
  │   samples the two eyes onto  ◄─┼──────────────────────┤   robot-camera-left  / -right   │
  │   a head-locked sphere         │                      │                                 │
  │                                │ participant attribute│ RobotCameraCalibrationPublisher │
  │   configures the shader from ◄─┼──────────────────────┤   camera.calibration            │
  │   the published lens model     │                      │                                 │
  └────────────────────────────────┘                      └─────────────────────────────────┘
```

Both ends connect to room `teleoperation` through a LiveKit Cloud development token server — see
[Configuration](#configuration).

## Scenes

| Scene | Role |
| --- | --- |
| `Assets/Scenes/VR-Teleoperation.unity` | **The headset app.** The only scene in the Meta Quest build profile. Camera rig with `Teleoperator` and the `SkyboxSphere` video sphere. |
| `Assets/Scenes/Simulation/Menu.unity` | Desktop launcher — two buttons that load the Teleoperator or Robot scene. |
| `Assets/Scenes/Simulation/Teleoperator.unity` | Desktop stand-in for the headset: a `FlyCamera` you drive with WASD/mouse, publishing its pose. |
| `Assets/Scenes/Simulation/Robot.unity` | The simulated robot: a stereo camera rig matched to a real ZED Mini, publishing two video tracks plus its calibration. |

## Runtime components

`Assets/Runtime/`

| Script | What it does |
| --- | --- |
| `Teleoperator.cs` | Connects to the room and publishes its own transform on the `pose` data track, once per frame. Owns the `Room` the viewer components borrow. |
| `Robot.cs` | Connects to the room, subscribes to the `pose` data track, and applies the decoded pose to its transform. |
| `PoseCodec.cs` | The pose wire format: 7 little-endian floats — position xyz, rotation xyzw — 28 bytes. |
| `RobotVideoPublisher.cs` | Renders one camera into a `RenderTexture` and publishes it as a video track. One instance per eye. |
| `RobotCameraCalibrationPublisher.cs` | Publishes the simulated rig's lens model as the `camera.calibration` attribute. |
| `RobotVideoSphere.cs` | Subscribes to both eye tracks, feeds them to `RobotVideoSphere.shader`, and applies the published calibration to it. |
| `RobotVideoSphere.shader` | Reprojects each eye's image onto the sphere — see [The video sphere](#the-video-sphere). |
| `CameraCalibration.cs` | The `camera.calibration` wire format, shared by producer and consumer. |
| `RobotVideoView.cs` | Flat-screen alternative to the sphere: one eye onto a `RawImage`. Not currently in any scene. |
| `FlyCamera.cs` | WASD + right-drag look, for driving the desktop teleoperator. |
| `MenuController.cs`, `SceneReference.cs` | Scene loading for the desktop menu. |
| `Utils/ScrollingLog/` | On-screen `Debug.Log` window — the only way to read logs on a standalone headset build. |

## Camera calibration

The lens model of the frames on the wire is **negotiated, not typed in**. The publisher sets the
LiveKit participant attribute `camera.calibration` to a small JSON object, and `RobotVideoSphere`
applies it to the material. Attributes are room state rather than a one-shot message, so the viewer
picks it up whether it joins before or after the camera.

```json
{
  "version": 1,
  "track": "robot-camera",
  "width": 1920, "height": 1080,
  "rectified": true,
  "baseline_mm": 63.0,
  "left":  { "fx": 1562.617, "fy": 1562.617, "cx": 975.194, "cy": 543.474,
             "k1": 0.0, "k2": 0.0, "k3": 0.0, "p1": 0.0, "p2": 0.0 },
  "right": { "...": "same shape" }
}
```

- `width` / `height` are **per eye**, matching one video track.
- `fx, fy, cx, cy` are pixels, with `cx`/`cy` measured from the image **top**-left (OpenCV
  convention — upside down relative to Unity's bottom-up `v`). `k*`/`p*` are Brown–Conrady
  radial/tangential coefficients.
- `rectified: true` means the frames are already undistorted and row-aligned, so the `k*`/`p*` are
  zero and the shader can take its cheap pinhole path. `rectified: false` carries the raw factory
  intrinsics and real distortion, which the shader has to invert per ray.
- `track` is the prefix shared by the `-left`/`-right` video tracks.

Setting the attribute needs `canUpdateOwnMetadata` in the token; the development token server grants it.

Two producers write this shape, and `RobotVideoSphere` consumes it:

- **Simulation** — `RobotCameraCalibrationPublisher` reads the intrinsics back out of each
  `Camera.projectionMatrix`, so it advertises what the cameras actually render rather than a second
  copy of the lens maths. A Unity camera is an ideal pinhole, so it always reports `rectified: true`.
- **Real camera** — `livekit_stream/main.cpp`, from the ZED's factory calibration: the rectified
  projection matrices under `--rectify`, or the raw intrinsics and real distortion under
  `--no-rectify`.

### Applying it to the shader

`RobotVideoSphere.ApplyCalibration` maps the payload onto the material, with `W`/`H` the per-eye
pixel size:

| Shader property | Value |
| --- | --- |
| `_Undistort` | `rectified ? 0 : 1` |
| `_IntrL` / `_IntrR` | `(fx, fy, cx, cy)`, in pixels |
| `_RadialL/R`, `_TangL/R` | `(k1, k2, k3)`, `(p1, p2)` |
| `_FovH`, `_FovV` | `2·atan(W / 2fx)`, `2·atan(H / 2fy)`, in degrees |
| `_PrincipalOffset` | `(cx/W − 0.5, 0.5 − cy/H)` |

The vertical term of `_PrincipalOffset` is negated because the shader's `v` runs bottom-up while
`cy` is measured from the top. Getting that sign wrong shifts the horizon instead of failing
loudly, so it is worth re-deriving rather than copying.

The values authored on `Assets/Resources/SkyboxSphere.mat` are only the fallback for when nothing
is published; untick **Use Published Calibration** on the component to go back to hand-tuning.

## The video sphere

`RobotVideoSphere.shader` renders the inside of a sphere and, for every viewing ray, works out
which pixel of the camera image captured it. It has two branches:

- **Pinhole** (`_Undistort = 0`) — for rectified frames. A plain gnomonic projection from
  `_FovH`/`_FovV`/`_PrincipalOffset`.
- **Brown–Conrady** (`_Undistort = 1`) — for raw frames. Applies the camera's *forward* distortion
  model to each ray, which preserves the full lens field of view instead of cropping it away the
  way a pinhole rectification would.

With zero distortion the two branches are algebraically identical; keep them that way when
changing either one.

## Configuration

The scenes get their connection details from a LiveKit `TokenSourceComponentConfig` that each
developer creates locally. `Assets/Settings/TokenSourceConfigs/` is gitignored, so token server ids
never end up in the repo, and a fresh clone has no config until you make one:

1. Create a development token server for your project in
   [LiveKit Cloud](https://cloud.livekit.io) and copy its id.
2. In Unity, right-click `Assets/Settings/TokenSourceConfigs/` and choose
   **Create → LiveKit → TokenSourceComponentConfig**. Name it after yourself.
3. Set **Token Source Type** to `DevelopmentTokenServer`, paste the id into **Token Server Id**, and
   set **Room Name** to `teleoperation`.
4. Assign the config to the `TokenSourceComponent` in each of the three scenes —
   `VR-Teleoperation.unity`, `Simulation/Robot.unity` and `Simulation/Teleoperator.unity`. Don't
   commit that scene change; it points at a file only you have.

The real ZED app has its token server id hard-coded in `main.cpp`; set it to the same id as your
config, or the two will not meet in the same room.

Two settings matter for image geometry and should stay as they are: the publisher disables
simulcast and uses `MaintainResolution`, and the viewer sets `AdaptiveStream = false`. The
intrinsics are in pixels of the captured frame, so they stop matching the moment WebRTC is allowed
to downscale.

## Running it

### Simulated robot, desktop operator

Two Unity instances (or one Editor plus one player) both joining `teleoperation`: open
`Menu.unity`, hit Play, and pick **Robot** in one and **Virtual Teleoperator** in the other. The
operator flies with WASD, right-drag to look.

### Simulated robot, headset operator

Run `Robot.unity` in the Editor, and the Quest build (or `VR-Teleoperation.unity` over Quest Link)
as the operator.

### The real camera

Run the ZED Mini publisher instead of `Robot.unity`. It lives in a sibling repo — the
`livekit_stream/` directory of a checkout of
[zed-open-capture-mac](https://github.com/christianbator/zed-open-capture-mac), whose README covers
building it. It publishes the same track names, so the headset app needs no changes:

```bash
./zed_livekit_stream --eye both --resolution hd1080     # rectified by default
./zed_livekit_stream --eye both --no-rectify            # raw frames + real distortion
```

Both modes publish `camera.calibration`, so the sphere reconfigures itself either way.

### Building for Quest

The **Meta Quest** build profile ships only `VR-Teleoperation.unity`. Everything else in
`Assets/Scenes/Simulation/` is Editor-side, so changes there need no rebuild — but any C# change
does, because it all compiles into `Assembly-CSharp`.

## Geometry notes

- **Baseline.** The simulated eyes sit ±0.1575 under a root scaled 0.2, i.e. 63 mm apart — human
  IPD, and within a few micrometres of the real ZED Mini's measured 63.0024 mm.
- **The simulated cameras are physical cameras** matched to the real ZED Mini once rectified:
  sensor 3.84 × 2.16 mm (1920×1080 at the imager's 2 µm pixel pitch), focal length 3.1252341 mm,
  lens shift (−0.00791375, +0.00321679), gate fit Horizontal. That works out to fx = fy = 1562.617,
  cx = 975.194, cy = 543.474 — 63.13° horizontal, 38.13° vertical.
- **63°, not 102°.** The ZED Mini's headline field of view is the *distorted* one. The rectilinear
  field the pinhole path can show is about 63° horizontally; only the Brown–Conrady branch on raw
  frames recovers the wide edges.
- **The sphere is locked to the operator's head**, not to the robot camera, so what the operator
  sees is tied to their own physical head height relative to the robot's scene. Recenter the Quest
  (Eye Level origin) before judging whether the image sits too high or low.
