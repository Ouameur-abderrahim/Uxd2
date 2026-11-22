# Reverse-engineering and reference findings

Date: 2026-11-14.

## REA MCP

- **Status:** REA is **not configured** in this Claude Code environment. No REA tool was available, and no REA command was run.
- **Authorized artifacts:** none. The reference app (Human Anatomy VR, PlayStation VR2) is a console title. Its binaries and assets are not on this machine and are DRM-protected.
- **Consequence:** this document contains **no reverse-engineering results**. Nothing here claims to come from inspecting the reference's files. No proprietary model, texture, code or UI asset was extracted or reused.

## Public reference behaviour (store page, see `docs/reference-analysis.md`)

From the public store description of the reference, the features we reproduce independently are:
- system-by-system anatomy exploration with organ selection, information and isolation;
- layers and transparency;
- guided learning and quizzes;
- animated physiology.

Anatomia implements these with its own code, its own UI, and open-licensed models (Z-Anatomy / BodyParts3D).

## Legitimate references used for the implementation

| Topic | Source (public, licensed) | What was used |
|---|---|---|
| Full-body anatomy meshes | Z-Anatomy `Startup.blend`, CC BY-SA 4.0 (from BodyParts3D, CC BY-SA 2.1 JP) | Geometry, extracted and grouped by our script `Tools/Blender/export_atlas.py`. Attribution is in-app and in `docs/asset-manifest.md`. |
| Hand landmarks | Unity "inference-engine-blaze-hand" on Hugging Face, Apache-2.0, derived from Google MediaPipe Hand Landmarker | **Models only** (two ONNX files and the anchors CSV). The pre/post-processing (`BlazeHandDecoder`, `HandImageOps`, `BlazeHandPipeline`) was written for this project from the public MediaPipe model description; Unity's sample code was not copied. |
| Model I/O shapes | ONNX graph inspection with the `onnx` Python package | Detector input `[1,192,192,3]` with outputs `[1,2016,18]` and `[1,2016,1]`; landmarker input `[1,224,224,3]` with outputs `[1,63]`, `[1,1]`, `[1,1]`, `[1,63]`. |
| Inference API | `com.unity.ai.inference` 2.6.1 package source (bundled with Unity 6.3) | `ModelLoader.Load`, `Worker(model, BackendType)`, `Schedule`, `PeekOutput(name)`, `Tensor<float>.DownloadToArray`. |
| OpenXR configuration | `com.unity.xr.openxr` 1.16.1 package source | `OpenXRSettings.GetSettingsForBuildTargetGroup` and the interaction-profile feature classes. |
| Temporal smoothing | One Euro filter, Casiez, Roussel and Vogel, CHI 2012 (published algorithm) | Our own implementation (`OneEuroFilter2`). |

## Desktop webcam: what is and is not possible

- A plain webcam gives **no depth, no plane detection and no camera pose**. Webcam XR therefore places the model **by hand** over the live image (`WebcamAnatomyOverlay`). It does not use AR Foundation. ARCore and ARKit providers are mobile-only and are never used on the desktop.
- Spatial tracking (marker or face/body anchored placement) would need an extra computer-vision model. It is not implemented; see `docs/known-limitations.md`.
