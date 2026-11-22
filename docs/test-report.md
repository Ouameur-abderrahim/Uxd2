# Test report — 2026-11-14 (full-anatomy extension)

Environment:
- macOS (Apple M4 Pro), Unity 6000.3.25f1;
- built-in MacBook Pro camera plus one other camera;
- no AR device, VR headset or OpenXR runtime;
- Android, Windows build modules and Xcode not installed.

## Summary

| Check | Result |
|---|---|
| C# compilation (runtime, editor, tests) | ✅ 0 errors, 0 warnings (Unity and offline `dotnet build` of the generated projects) |
| `AnatomiaBatch.SetupAll`: content import, 2 prefabs, 2 scenes, validation | ✅ 12 systems, 111 organs, 70 quiz questions, 8 animations, 0 import errors, **validation 0 issues** |
| EditMode tests | ✅ **61 / 61 passed** (41 MVP + 20 new), `Logs/editmode-results.xml` |
| macOS build (Desktop 3D, Webcam XR, VR scene) | ✅ succeeded, 157 MB, 0 errors. The ~350 warnings are all Inference Engine package compute-shader warnings. `Info.plist` contains `NSCameraUsageDescription`. |
| Automated UI runs (macOS player) | ✅ 44 steps each at 1600×1000, 1366×1024 and 540×1170, 0 exceptions; screenshots reviewed and fixes applied (below) |
| Webcam XR with the real camera | ✅ partially: "MacBook Pro Camera" running at 1280×720, frames received, model overlaid on the live image (screenshot reviewed, then deleted for privacy). Manual placement by mouse and keyboard was not exercised on a live run. |
| Hand tracking, real photo (EditMode test, CPU) | ✅ palm found (score 0.62); 1 hand at confidence 0.94; wrist and middle fingertip within 0.06 of the reference landmarks; tracked across frames |
| Hand tracking, live camera (automation) | ⚠️ partial: GPUCompute backend, 117 frames in 6 s, **15 ms per frame**. One hand was detected and classified as "fist". Whether that gesture was correct, and select / grab / two-hand manipulation on live hands, are **unverified**. |
| Headset VR | ⚠️ VR scene built and validated (rig, controllers, menu, organ panel). **No headset/runtime**: only the desktop-simulation path exists on this Mac, and it was not run interactively. |
| iOS Xcode export | ❌ **now fails**: the ARKit plug-in's build preprocessor requires an installed Xcode (version check plus `actool` compiling reference-image libraries). The MVP export succeeded on 2026-11-14 morning; why it passed then could not be determined without Xcode. Install Xcode, then re-run `BuildIOS`. |
| Android APK / Windows build | ⛔ not run: modules not installed |
| AR on a real device | ⛔ unverified |

## New EditMode tests (20)

- **AtlasLogic (7)**:
  - accent-insensitive search and ranking;
  - mode-availability decision table (AR never offered for desktop webcams; VR on macOS is a labelled simulation);
  - animation timing maths;
  - progress v1 → v2 upgrade, history cap, animations viewed;
  - webcam background aspect ratio and mirroring;
  - macOS `Info.plist` camera key;
  - view presets.
- **HandGesture (3)**:
  - open / pinch / fist features;
  - recogniser debounce, hysteresis and loss timeout;
  - ROI, letterbox and NMS maths.
- **HandTrackingModel (1)**: both BlazeHand ONNX models run on a real photograph.
- **AtlasModel (5)**, on the real 268-part prefab:
  - upright, 1.74 m, 12 systems, anatomical sides (liver on the right, left ventricle at −X);
  - system filter, forced organs, per-system opacity, picking;
  - exploded view round trip;
  - heartbeat (ventricles contract at systole, timeline step 2), elbow flexion (forearm moves forward), digestion particle, all restored on stop;
  - atlas breathing (diaphragm dome descends by more than 3 cm).
- **AtlasProject (4)**:
  - content ↔ model manifest ↔ animation targets;
  - 12 systems with tours and quizzes;
  - VR scene wiring;
  - JSON content parses (content separated from code).

## Issues found by reviewing the screenshots, and fixed

- **Selected inner organ hidden by other structures:** the heart was hidden behind the ribs and lungs. Every other layer now turns see-through (10 %) while an organ is selected, and the focus framing is wider.
- **Animation framing:**
  - the heart was tiny during "Battement du cœur", so the camera now focuses on the module's organ;
  - other modules frame the whole system;
  - the exploded view re-frames the body.
- **Overlapping timeline labels:** replaced by numbered step markers.
- **Long names centred** in the explorer tree, mode cards and lists: now left-aligned.
- **Ligaments left behind in joint animations:** they are hidden during those modules.
- **Atlas quiz framing:** the model was off-centre; it is now re-framed on the quiz system.
- **Hint text overlapping labels:** the hint hides while labels are shown.

## Bugs found during integration

- `IReadOnlyList.Contains` compile error (Unity compile) → fixed.
- JSON identify questions without a prompt: `JsonUtility` creates empty objects, so the generated prompt was skipped → fixed.
- **BlazeHand crop too small:** presence 0.08 with the documented ROI scale 2.6. Measured scales 3.2 (0.85) and 4.0 (0.96), and set 3.6.
- MVP thorax validation expected larynx and nasal cavity in the thorax → the check is limited to the MVP organs.

## Manual test plan (remaining)

1. **Webcam XR:**
   - start, stop and switch cameras; mirror;
   - unplug an external camera and check the "déconnectée" message and the restart;
   - deny the permission and check the message.
2. **Hand tracking**, with a hand in view: open hand moves the cursor, pinch selects an organ, a fist moves the model, two fists scale and rotate it. Note false positives and latency.
3. **Windows + OpenXR headset** (Quest Link, SteamVR or WMR): the VR scene starts XR; controller rays, trigger, grip and two-hand scaling work; "Quitter" returns to the app.
4. **Mobile AR** (ARCore / ARKit): thorax module and atlas (table size 0.3×); placement, gestures and tracking loss.
5. **Performance:** frame time with all 12 systems on a mid-range phone; atlas animations.
