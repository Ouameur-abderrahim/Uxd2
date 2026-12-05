# Anatomia AR

Original interactive anatomy app for students aged 10–15, with the interface in French first and English ready.
- **Full-body atlas:** 12 systems, 268 parts, 111 structures, educational animations, tours, quizzes and a progress dashboard.
- **Four experience modes:**
  - **Mobile AR** (ARCore/ARKit);
  - **Desktop 3D**;
  - **Webcam XR**: the model over your live webcam image, with experimental hand tracking;
  - **Headset VR** (OpenXR, separate scene).
- **Respiratory module:** the detailed thorax with its breathing simulation is still available.

Built with **Unity 6.3 LTS (6000.3.25f1)**, **AR Foundation 6.3** (ARCore / ARKit), **URP 17.3**, **UI Toolkit** and the **Input System**. The anatomy comes from the open **Z-Anatomy / BodyParts3D** atlas (CC BY-SA).

| | | |
|---|---|---|
| ![](docs/screenshots/desk_atlas_overview.jpg) | ![](docs/screenshots/desk_atlas_heart_selected.jpg) | ![](docs/screenshots/desk_anim_heartbeat.jpg) |
| ![](docs/screenshots/desk_mode_select.jpg) | ![](docs/screenshots/desk_anim_digestion.jpg) | ![](docs/screenshots/tablet_dashboard.jpg) |

| | | | |
|---|---|---|---|
| ![](docs/screenshots/phone_home.jpg) | ![](docs/screenshots/phone_organ_panel_lung.jpg) | ![](docs/screenshots/phone_breathing_inspiration_peak.jpg) | ![](docs/screenshots/phone_quiz_identify_correct.jpg) |

![](docs/screenshots/tablet_breathing_inspiration_peak.jpg)

*Screenshots come from the macOS 3D-preview build, captured by the built-in UI automation. In AR, the camera image replaces the dark background.*

## Features: full-body atlas

- **12 systems:**
  - skeletal, muscular, respiratory, cardiovascular, nervous, sense organs;
  - digestive, urinary, reproductive, endocrine, lymphatic/immune, integumentary.
- **Hierarchy and filters:**
  - explorer tree Human body › System › Organ › Structure;
  - accent-insensitive search (FR/EN/Latin/keywords);
  - per-system show/hide, opacity and "only this system".
- **Viewer:**
  - orbit, zoom and pan;
  - front, back, left, right, top and bottom views;
  - exploded view; focus;
  - "X-ray" (other layers turn see-through when an organ is selected);
  - isolate, ghost and hide; layers; labels; full screen;
  - keyboard shortcuts (1–6 views, X explode, R reset, H hide, I isolate, L labels, Ctrl/⌘+F search).
- **Animations** (simplified, not medically validated): breathing, heartbeat, circulation, digestion, joint movements, muscle contraction, nerve signal, kidney filtration. Each has play/pause/restart, speed control and a stepped timeline with explanations.
- **Learning:**
  - a guided tour and a quiz (MCQ plus "tap the organ") for every system;
  - a dashboard with overall progress, per-system progress and learning history.
- **Webcam XR:**
  - `WebCamTexture` background;
  - camera selection, start/stop, mirroring and disconnect handling;
  - manual placement with mouse, keyboard and touch.
  - **Hand tracking (experimental):** BlazeHand ONNX on Unity Inference Engine with One Euro smoothing. Open hand moves the cursor, pinch selects, fist grabs, two fists scale and rotate.
- **Headset VR:**
  - OpenXR started on demand;
  - controller rays, grab, two-hand scale and world-space menu;
  - a labelled desktop simulation when no headset is present.

Gaps in the source atlas are reported, not faked: no female reproductive organs, no rectum or caecum. See [known limitations](docs/known-limitations.md).

## Features (respiratory MVP)

- **AR**: horizontal plane detection, placement reticle, tap to place at life size facing the user, anchoring, drag to move, twist to rotate, pinch to scale, reset, re-place. Tracking-loss banner with the cause (light, motion, texture) and recovery.
- **3D mode**: automatic fallback on devices without AR, or by choice. Orbit, zoom, pan, and focus on an organ.
- **Anatomy**: 54 selectable meshes grouped into 9 structures: lungs (5 lobes), trachea, bronchial tree, diaphragm, 24 ribs, 20 costal cartilages, sternum and T1–T12. You get a pulsing highlight, an info panel (description, function, fun fact), isolation, hiding, see-through mode, 4 layers with visibility and opacity, and labels with leader lines.
- **Breathing simulation**: diaphragm descent, lung expansion, rib rotation about each rib's own axis (pump-handle and bucket-handle motion) and sternum movement. Play, pause and reset; speed ×0.25–×2; quiet or deep breathing; labels and explanations synced to the phase.
- **Education**: 8-step guided tour, 10-question quiz (multiple choice plus "tap the structure" challenges), scoring with stars and feedback, local progress tracking (discoveries, best score, tour, completion %), and a completion badge.
- **UI**: 10 screens (splash, home, systems, AR scan, explore, organ panel, layers, breathing, quiz, results/progress) plus credits. Responsive phone and tablet layouts in portrait and landscape, safe area, ≥48 dp touch targets, vector icons, and an FR/EN switch.

## Quick start

1. Open the folder with Unity 6000.3.25f1 (Unity Hub ▸ Add project from disk).
2. Open `Assets/_Anatomia/Scenes/Main.unity` and press **Play**. The 3D mode runs in the editor (mouse controls).
3. Home ▸ **Explorer le corps humain** ▸ choose a mode.
4. Builds: [Desktop / Webcam / VR](docs/build-desktop.md) · [Android](docs/build-android.md) · [iOS](docs/build-ios.md). Full setup: [installation guide](docs/installation.md).

Editor menu **Anatomia** ▸ *Setup / Build ▸ Everything / Validate Project* regenerates and checks every generated asset.

## Documentation

- [Reference analysis](docs/reference-analysis.md): what is verified vs assumed about Human Anatomy VR
- [Architecture](docs/architecture.md)
- [3D asset manifest & licenses](docs/asset-manifest.md)
- [Full-anatomy extension plan](docs/full-anatomy-extension-plan.md)
- [Reverse-engineering findings](docs/reverse-engineering-findings.md): REA was not available; no proprietary assets used
- [Test report](docs/test-report.md): 61/61 EditMode tests, macOS build, UI automation, live webcam and hand-tracking checks
- [Known limitations](docs/known-limitations.md): AR, VR headset, Windows/Android builds and live gestures are **not** verified

## Credits & licenses

- 3D models: **"Z-Anatomy – The libre 3D atlas of anatomy" – CC BY-SA 4.0** (G. Kervyn, M. Zielinski, L. Vinent), derived from **"BodyParts3D" – © The Database Center for Life Science – CC BY-SA 2.1 Japan** (K. Okubo). Modified by Anatomia AR (extraction, decimation, pivots). The modified model files are distributed under **CC BY-SA 4.0** (`Assets/_Anatomia/Art/Models/LICENSE-models.md`).
- Hand-tracking models: **BlazeHand** (Unity Technologies, derived from Google MediaPipe Hand Landmarker), **Apache-2.0**, `Assets/_Anatomia/ML/HandTracking/LICENSE-models.md`.
- Code, UI, icons, shaders and texts are original to this project. No assets, code or branding from Human Anatomy VR were used.

## Emplacement dans le dépôt

Le projet Unity est conservé dans `apiUnity/`. Depuis la racine du dépôt, ajoute ce dossier à Unity Hub, ou ouvre-le directement avec Unity 6000.3.25f1. La scène de démarrage est `apiUnity/Assets/_Anatomia/Scenes/Main.unity`.

Les commandes de validation du guide ci-dessus supposent que le terminal se trouve dans `apiUnity/`. Par exemple :

```sh
cd apiUnity
/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath . \
  -runTests -testPlatform EditMode \
  -assemblyNames Anatomia.Tests.EditMode \
  -testResults Logs/editmode-results.xml -logFile Logs/tests.log
```

Les dossiers `Library`, `Temp`, `Logs`, `UserSettings`, les sauvegardes de scène et les fichiers de solution générés par l’éditeur restent locaux et sont ignorés par Git.
