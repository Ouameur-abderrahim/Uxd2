# Architecture

**Stack:** Unity 6000.3.25f1 (Unity 6.3 LTS) · URP 17.3 · AR Foundation 6.3.5 with ARCore 6.3.5 and ARKit 6.3.5 · XR Plug-in Management 4.6.1 · Input System 1.20 (Input System only) · UI Toolkit · Test Framework 1.6.

XR Interaction Toolkit is **not used**. A dedicated gesture recogniser (`GestureInput`) gives predictable, testable touch handling for one-handed tablet and phone AR. Adding XRI later does not conflict with this design.

## Folder layout (`Assets/_Anatomia/`)

```
Scripts/            Anatomia.Runtime.asmdef
  Core/             AppController (composition root + flow), EventBus, AppEvents,
                    Localization (Loc, LocalizedText), ProgressStore, AutomationRunner
  AR/               ARSessionController, ARPlacementController, PlacementReticle,
                    GestureInput (+GestureMath), InteractionController, PreviewCameraController
  Anatomy/          OrganData, AnatomySystemData (+LearningCard), AnatomyCatalog,
                    AnatomyData (enums), OrganView (+OrganShader), AnatomyModel
  Simulation/       BreathingCycle (+ThoraxFrame), BreathingSimulation, BreathingDeformer, RibCageMotion
  Education/        QuizData, QuizSession, GuidedTour
  UI/               UIRouter, UIScreen, MenuScreens, ExperienceScreens, EducationScreens,
                    LabelOverlay, IconElement
Editor/             Anatomia.Editor.asmdef: ProjectSetup, ContentSeeder, SceneBuilder, Validator, Batch
  Desktop/          DesktopInputController (keyboard shortcuts, view presets)
  WebcamXR/         WebcamManager, WebcamFrameProvider, WebcamBackground, WebcamAnatomyOverlay
    HandTracking/   IHandTrackingProvider, BlazeHandTrackingProvider, BlazeHandPipeline, BlazeHandDecoder,
                    HandImageOps, HandLandmarkProcessor (+OneEuroFilter), GestureRecognizer,
                    GestureRecognitionManager, GestureInteractionController, GestureDebugOverlay
  VR/               VRExperienceManager, VRInputController, VRAnatomyInteraction, VRButton
  Simulation/ (+)   AnimationModuleData, AnatomyAnimationPlayer, AnimationMath
  Anatomy/ (+)      AnatomySearch; AnatomyModel gains system filter, explode, animation overlay
  Core/ (+)         ExperienceModeManager, SceneLoader
  UI/ (+)           AtlasScreen, ModeAndDashboardScreens (ModeSelect, Dashboard)
Content/Atlas/*.json, Content/Animations/animations.json   educational content (source of truth)
ML/HandTracking/    BlazeHand ONNX models + anchors (Apache-2.0)
Editor/ (+)         AtlasContentImporter, AtlasPrefabBuilder, VRSceneBuilder, MacCameraPermissionPostprocess
Tests/EditMode/     Anatomia.Tests.EditMode.asmdef (61 tests)
UI/Uxml, UI/Uss     9 screens + design system; UI/Settings: PanelSettings + runtime theme
Art/Models|Materials|Shaders|Textures|Animations
Data/               Organs/, Systems/, Quiz/, SystemCatalog.asset (generated, then editable)
Prefabs/            Thorax_Respiratory, AR_PlaneVisualizer, AR_Reticle (generated)
Scenes/Main.unity   (generated)
Resources/Localization/ui_strings.txt
Settings/           URP asset + renderer (with ARBackgroundRendererFeature)
```

## Runtime composition (Main scene)

```
App ─ AppController ─┬─ UIRouter (UIDocument) ─ 9 UIScreen controllers + LabelOverlay
                     ├─ GestureInput → InteractionController ─┬─ ARPlacementController → ARSessionController
                     │                                        ├─ PreviewCameraController
                     │                                        └─ AnatomyModel.TryPick → OrganTappedEvent
                     ├─ AutomationRunner (inert unless -anatomiaShots)
Model Anchor ─ Thorax_Respiratory: AnatomyModel, BreathingSimulation, RibCageMotion
                                   Geometry/ 54 × (MeshRenderer, MeshCollider, OrganView [, BreathingDeformer])
XR Origin (inactive until AR) ─ AR Camera (ARCameraManager, ARCameraBackground, TrackedPoseDriver)
                                ARPlaneManager (horizontal), ARRaycastManager, ARAnchorManager
AR Session (disabled until AR) · Preview Camera · Directional Light · AR_Reticle
```

All references are **serialized** and wired by `AnatomiaSceneBuilder`; there are no `Find` calls at runtime. `AppController.ValidateReferences()` disables the app with a clear error if a reference is missing, and `AnatomiaValidator` + tests check this in CI.

## Events (`EventBus<T>`)

| Event | Publisher | Consumers |
|---|---|---|
| `OrganTappedEvent` | InteractionController | Explore (select), Quiz (answer) |
| `OrganSelectedEvent` | AnatomyModel | Explore panel, AppController (discoveries) |
| `AnatomyStateChangedEvent` | AnatomyModel | Explore (layers, buttons) |
| `ModelPlacedEvent`, `PlacementAvailabilityEvent` | ARPlacementController | AppController, AR scan screen |
| `TrackingStatusEvent` | ARSessionController | AR screens' tracking banner |
| `BreathingPhaseEvent` | BreathingSimulation | Breathing screen |
| `LanguageChangedEvent`, `ScreenChangedEvent` | Loc, UIRouter | all screens, AppController |

## Application flow

`Splash` (AR support check, at least 2.2 s) → `Home` → `Systems` (sheet) → AR: `ARScan` → place → `Explore`, or 3D: `Explore` → `Breathing` / `Quiz` → `Results` → `Home`. Back / Esc are handled per screen.

## Key design decisions

- **Anatomy visual state**: a single `ApplyAll()` computes `alpha = isolation ∘ hidden ∘ layerVisible × layerOpacity × ghost`. The custom shader uses one variant for every state. Opaque vs transparent is switched with `_ZWrite` + `renderQueue`, so builds can't strip a needed variant.
- **Breathing is anatomical, not a uniform scale.** Each structure has its own displacement field or kinematics, computed once from the anatomy:
  - Lungs: the base follows the diaphragm and the apex stays fixed; lower lobes widen sideways, upper lobes move forward.
  - Diaphragm: the dome descends while its rim stays attached.
  - Ribs: each rotates about its own costovertebral axis, estimated from the mesh. That produces the pump-handle and bucket-handle motions.
  - Sternum: moves forward and up.
  - Amplitudes: diaphragm 1.5 cm (quiet) to 6 cm (deep); ribs 2.5° to 9°.
  - Cycle: I:E ratio 1:1.5 at 14 breaths per minute.
- **Coordinates**: model root is upright (+Y), anterior faces +Z, base at y = 0, 1 unit = 1 m. Unity is left-handed, so the patient's left is −X.
- **UI**: UI Toolkit with Constant Physical Size (160 dpi), so touch targets are the same physical size on every device. `layout-phone` / `layout-tablet` / `orientation-landscape` classes switch between bottom sheets and side panels. Safe-area padding is applied, and the 3D-mode camera shifts the model into the area panels leave free.
- **Persistence**: JSON in `persistentDataPath`, written atomically; a corrupt file is backed up and reset. No personal data is stored.

## Extending

- **New system**: add a model (see `asset-manifest.md`), organs and quiz in the seeder (or create assets by hand), set `available = true`, and give the system its own prefab. `AppController` currently uses one model reference; for several systems, swap the model under `Model Anchor` in `StartSystem`.
- **New language**: add an enum value plus one column in `ui_strings.txt` and one field in `LocalizedText`.
- **Study levels**: add an advanced-description field to `OrganData` and a toggle in Home.


## Full-anatomy extension (2026-11-14)

See `docs/full-anatomy-extension-plan.md` for the design rationale. Key points:

- **Two models, one engine.**
  - `Prefabs/Thorax_Respiratory` is the detailed respiratory module.
  - `Prefabs/Body_Atlas` holds the 12 systems in 268 parts.
  - Both are driven by `AnatomyModel`. `AppController.Model` returns the active one (`UseAtlas`).
- **Experience modes** (`ExperienceMode`):
  - Mobile AR uses the AR Foundation path with the atlas at 0.3× scale.
  - Desktop 3D uses the orbit camera, presets and keyboard.
  - Webcam XR uses `ViewMode.Webcam`: fixed camera, `WebcamBackground` quad, manual placement in `WebcamAnatomyOverlay`. **No AR Foundation.**
  - Headset VR is the separate `Scenes/VR.unity`, with OpenXR started on demand.
- **One screen for every atlas mode:** `AtlasScreen` (explorer tree, search, organ panel, views, explode, layers, animations, tour, quiz, webcam/hands panel).
- **Hand tracking pipeline:** `WebcamFrameProvider` (CPU frames, top-down) → `BlazeHandPipeline` (letterbox → palm detector → rotated crop → landmarks, landmark-ROI tracking) → `HandLandmarkProcessor` (One Euro smoothing, viewport mapping, features) → `GestureRecognizer` (thresholds, hysteresis, debounce, loss) → `GestureRecognitionManager` (cursor, pinch, grab, two-hand) → `GestureInteractionController` (pick, move, scale, rotate).
- **Animations:** `AnimationModuleData` (JSON) is played by `AnatomyAnimationPlayer` through five generic effects (wave, flow, pulse, joint rotation, contraction) plus the breathing rig. Highlights go through `AnatomyModel.SetAnimationHighlight`, and transforms are restored on Stop.
