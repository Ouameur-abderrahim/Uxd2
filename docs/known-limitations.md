# Known limitations

## Unverified (environment)

- **No AR device testing.** Mobile AR (respiratory module and full-body atlas) has only run in code paths tested in the editor and 3D mode.
- **No Android build.** Android Build Support is not installed.
- **No signed iOS build.** Xcode is not installed. The iOS Xcode project export is the last verified iOS step.
- **No Windows build.** The Windows Build Support module is not installed. `AnatomiaBatch.BuildWindows` exists but has never run.
- **Headset VR is untested with a real headset.**
  - No headset or OpenXR runtime is available on this Mac, and macOS has no OpenXR runtime.
  - The VR scene is built and validated. On this machine it can only run as the labelled *desktop simulation*.
  - Controller bindings use generic `<XRController>` paths and have not been exercised with real controllers.
- **Webcam XR with a live camera is unverified.** On this Mac the automated run detected 2 cameras but stopped at the macOS permission prompt (batch mode cannot answer it). Webcam display, start/stop, switching and disconnection handling still need a manual run.
- **Hand tracking is unverified on live video.**
  - Verified: an automated test runs both models on a real photograph of a hand (CPU backend). It found the hand with confidence 0.94, and the wrist and fingertips are within 6 % of the reference landmarks.
  - Not verified: real-time GPU performance, gesture recognition on live input, and two-hand manipulation. Gesture logic is only unit-tested on synthetic landmarks.
  - Observed once: an experimental diagnostic configuration (detector input remapped to [-1, 1]) hung the CPU backend in a test. The shipped configuration ([0, 1]) did not hang in the runs that followed.
- **Performance on mobile GPUs has not been measured.**
  - The atlas is about 740 k triangles when all 12 systems are visible. The modes start with 6 systems shown.
  - The animation player sets highlight state per part every frame.

## Content and models

- **Child-safe content (audience 10–15):** external genitalia are deliberately not exported; the reproductive system shows internal organs only (prostate, seminal ducts) and the urethra is omitted.
- **Gaps in the source atlas** (reported in the app where relevant, not faked):
  - no female reproductive organs;
  - no rectum, caecum, ileum or anal canal;
  - the spinal cord is shown by its dura;
  - glands and lymph nodes are low detail.
- Muscles and nerves outside the named lists are grouped by body region (e.g. "Autres muscles du membre supérieur"). The vessel trees are grouped into arteries and veins per side.
- **Animations are simplified educational visualisations and are not medically validated.**
  - Flows follow schematic paths through organ centres, not the vessel lumen.
  - Pulses scale structures around their centres.
  - The elbow and knee rotate rigid bones while the biceps scales. Muscles do not deform with the bones, and ligaments are hidden during joint animations.
- **No voice narration.** `AnimationModuleData.narration` is an empty hook; no audio was produced.
- One study level (10–15 years).

## Interaction

- **Webcam XR places the model by hand.**
  - A webcam provides no depth, planes or camera pose, so there is no world tracking.
  - The webcam field of view is assumed (45° vertical), and the camera rotation metadata is not applied to the hand-tracking frames.
- **Hand gestures:**
  - The pinch, fist and open thresholds were tuned on synthetic data and will likely need calibration on real hands.
  - Two-hand rotation only turns the model around its vertical axis.
- **Atlas labels:** every organ is labelled only when 1 or 2 systems are visible. Otherwise only the selected organ is labelled.
- **Picking** uses rest-pose colliders. During animations, the exploded view is reset.
- **VR UI** uses world-space 3D buttons and TextMesh text: no rich text, manual line wrapping.

## Licensing

- The 3D model data is **CC BY-SA 4.0**. Hand- and body-tracking models are **Apache-2.0**. Both attributions are on the Credits screen and in `docs/asset-manifest.md`.
- `com.anatomia.ar` and "Anatomia AR" are placeholders.

## VR additions (2026-11-15)
- **VR toolbar:** the toolbar follows the gaze, and the Systems and Animations panels open on click. Both were built and pass validation, but have not been viewed in a headset.
- **Touch control of the VR simulation** (iPad via Unity Remote): tap selects, drag looks around, pinch scales, twist rotates. Not yet confirmed by a user.
- **"Monde réel" (real world):**
  - In the simulation it shows the computer's webcam (with Unity Remote, the Mac's camera, not the iPad's).
  - On a headset it requests OpenXR alpha-blend passthrough. This only works on runtimes that support it, and was not tested.
  - Meta Quest standalone passthrough would need the Meta OpenXR package (not configured).

## Real body (Webcam XR and VR desktop simulation)

- VR hands (desktop simulation): the hologram hands come from the webcam (BlazeHand, 2D joints plus a relative depth), mapped to a reach box in front of the user; depth and hand size are estimates, so aiming relies on the eye-through-fingertips ray and the cursor ring. In a headset the controllers are used: native headset hand tracking (XR Hands package) is not installed.

- Child-appropriate content: in Webcam XR and in VR with the real world shown, the reproductive system is hidden, not selectable and not listed (`AnatomyModel.SetRestrictedSystems`). The other modes still show it (internal organs only; no external genitalia in the model).

- One person at a time (BlazePose single-person). Face the camera with both shoulders visible; hips improve scale and tilt.
- A webcam gives no depth: distance is estimated from the metric shoulder width of the landmark model, and the anatomy follows the torso only (arms and legs are not posed: the atlas is not rigged).
- The model is calibrated on its own skeleton (humeral and femoral heads), so the thorax-only module cannot be laid on the body; the full-body atlas is required.
- With the selfie (mirrored) view the anatomy is mirrored too, like a real mirror: your heart appears on the same side as in a mirror.
- While following, the orientation comes only from the person's body (turn to turn the anatomy, including side-on and back to the camera); rotate buttons and gestures are ignored. Side-on, the depth is frozen at its last frontal estimate and the turn relies on BlazePose's metric 3D landmarks, which are less precise past ~70°.
- In a headset the real-body mode is not available (the headset's cameras are not accessible); it works in the VR desktop simulation with the computer's webcam.
- Verified: pipeline on the reference image (EditMode test) and the fitting maths. Not yet verified on a live person in this build — see test report.

