# Desktop builds (Desktop 3D, Webcam XR, Headset VR)

> ✅ **macOS build verified**: `Builds/macOS/AnatomiaAR.app`, 0 errors. The Inference Engine package's shaders produce compiler warnings only. The UI automation ran at 1600×1000 and 540×1170.
> ⚠️ **Not verified:**
> - **Windows build:** the module is not installed.
> - **Live webcam:** blocked at the macOS permission prompt in batch mode.
> - **Hand tracking on live video.**
> - **Real OpenXR headset.**

## Build

```bash
UNITY=/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity
$UNITY -batchmode -nographics -projectPath . -executeMethod Anatomia.EditorTools.AnatomiaBatch.BuildMac -logFile Logs/build_mac.log
$UNITY -batchmode -nographics -projectPath . -executeMethod Anatomia.EditorTools.AnatomiaBatch.BuildWindows -logFile Logs/build_win.log   # needs Windows Build Support
```

Desktop builds contain both scenes: `Main` (Desktop 3D and Webcam XR) and `VR`. Mobile builds contain only `Main`.

## Webcam XR

- **Camera:** `WebCamTexture` (built into Unity, no native plugin), default 1280×720 at 30 fps.
- **macOS permission:** the post-build step `MacCameraPermissionPostprocess` writes `NSCameraUsageDescription` into `Info.plist`. On first use macOS asks for permission. If it is refused, the app shows "Accès à la caméra refusé" and you can allow it in *System Settings ▸ Privacy & Security ▸ Camera*.
- **Windows:** no manifest entry is needed. The privacy setting "Let desktop apps access your camera" must be on.
- **Controls:**
  - Mouse: drag to rotate, wheel to resize, middle-drag to move.
  - Keyboard: arrows/WASD to move, Q/E to turn, +/- to resize, PgUp/PgDn for depth, R to recenter.
  - The Webcam panel offers start/stop, switching between cameras and mirroring.
- **Disconnection:** the camera is reported as disconnected when the device disappears from the list or delivers no frame for 3 s.

## Hand tracking (experimental)

- **Models:** BlazeHand ONNX (Apache-2.0), run by Unity Inference Engine 2.6.1. They use the GPU (compute shaders) when available, otherwise the CPU.
- **Turning it on:** *Webcam panel ▸ Activer les mains*.
- **Gestures:**
  - open hand moves the cursor;
  - pinch selects;
  - fist grabs and moves the model;
  - two fists resize (by hand separation) and rotate it.
- **Status line:** shows the number of hands, the current gesture and the processing time per frame.
- **Stopping:** mouse and keyboard keep working. Turning hand tracking off stops the inference.

## Headset VR (OpenXR)

- **Package:** `com.unity.xr.openxr` 1.16.1.
- **Loader:** OpenXR is assigned to **Standalone only**, with *Initialize XR on Startup* turned off. XR starts only when the VR scene opens, so the desktop and webcam modes never touch XR.
- **Interaction profiles enabled:** Oculus Touch, Valve Index, HTC Vive, Windows Mixed Reality and KHR Simple.
- **Testing on Windows:**
  1. Install a runtime (Meta Quest Link, SteamVR or Windows Mixed Reality) and set it as the active OpenXR runtime.
  2. Connect the headset.
  3. Start the app ▸ *Explorer le corps humain* ▸ *Casque VR*.
- **Controls:**
  - aim the ray and pull the trigger to select organs and press buttons;
  - grip grabs the body;
  - both grips resize and rotate it;
  - the thumbstick rotates and resizes;
  - the "Quitter" button returns to the main app.
- **Without a runtime** (and always on macOS): the scene shows **"SIMULATION BUREAU — aucun casque OpenXR détecté"**.
  - The mouse acts as the right controller (left click selects, right click grabs).
  - WASD moves, the arrow keys look around and Esc exits.
  - This is **not** stereoscopic VR.
