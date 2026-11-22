# Installation guide

## Requirements

- **Unity 6000.3.25f1** (Unity 6.3 LTS) via Unity Hub, with modules:
  - **iOS Build Support** (installed on this machine)
  - **Android Build Support + OpenJDK + Android SDK & NDK Tools** (⚠️ **not installed** on this machine; needed for Android)
  - Mac Build Support (built in on macOS) / **Windows Build Support** (⚠️ not installed here) for the desktop modes
- Packages added by the full-anatomy extension (resolved automatically): `com.unity.xr.openxr` 1.16.1 (headset VR, Standalone only) and `com.unity.ai.inference` 2.6.1 (hand tracking). The latter pulls in Burst, Collections, App UI and Newtonsoft JSON.
- **Xcode 16+** to build to an iPhone or iPad (⚠️ not installed on this machine: only Command Line Tools are present)
- **Blender 4.x / 5.x**: only needed to regenerate the model (5.2.3 used)
- About 6 GB of free disk space (Library ≈ 2–3 GB, iOS build ≈ 1 GB)

## Open the project

1. Unity Hub ▸ **Add ▸ Add project from disk** ▸ select this folder ▸ open with 6000.3.25f1.
2. On first open, packages resolve automatically from `Packages/manifest.json`.
3. Open `Assets/_Anatomia/Scenes/Main.unity` and press **Play**. With no AR available, the editor runs the 3D mode (mouse: left-drag orbit, wheel zoom, right-drag rotate, middle-drag pan, click to select).

Everything generated (scene, prefabs, data, URP / XR / player settings) is already in the project. To rebuild it all:

- **Anatomia ▸ Setup ▸ Configure Project**: player, URP + AR background feature, XR loaders, Input System
- **Anatomia ▸ Build ▸ Everything**: model import settings, data (kept if it exists), materials, prefabs, panel settings, Main scene
- **Anatomia ▸ Validate Project**: content, prefab, UXML, localization and scene checks

Command line (CI):

```bash
UNITY=/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity
$UNITY -batchmode -nographics -projectPath . -executeMethod Anatomia.EditorTools.AnatomiaBatch.SetupAll -logFile Logs/setup.log
$UNITY -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -assemblyNames Anatomia.Tests.EditMode -testResults Logs/editmode-results.xml -logFile Logs/tests.log
```

## Regenerate the full-body atlas (optional)

```bash
/Applications/Blender.app/Contents/MacOS/Blender -b Z-Anatomy/Startup.blend \
  --python Tools/Blender/export_atlas.py -- "$PWD/Assets/_Anatomia/Art/Models/Atlas"      # all systems (~2 min)
# or a subset:  ... -- <outdir> muscular nervous   (then merge atlas_manifest.json)
```

Educational content lives in `Assets/_Anatomia/Content/Atlas/*.json` and `Content/Animations/animations.json`. Run **Anatomia ▸ Content ▸ Import Atlas Content** (or Build ▸ Everything) after editing them.

## Regenerate the 3D model (optional)

```bash
curl -L -o Z-Anatomy.zip https://github.com/Z-Anatomy/Models-of-human-anatomy/raw/master/Z-Anatomy.zip   # 87 MB
unzip Z-Anatomy.zip Z-Anatomy/Startup.blend                                                               # 307 MB
/Applications/Blender.app/Contents/MacOS/Blender -b Z-Anatomy/Startup.blend \
  --python Tools/Blender/export_thorax.py -- "$PWD/Assets/_Anatomia/Art/Models/Respiratory/Thorax_Respiratory.fbx"
```

Then run **Anatomia ▸ Build ▸ Everything**.

## Desktop UI smoke test (optional)

```bash
$UNITY -batchmode -nographics -projectPath . -executeMethod Anatomia.EditorTools.AnatomiaBatch.BuildMac
"Builds/macOS/AnatomiaAR.app/Contents/MacOS/Anatomia AR" -batchmode -screen-width 540 -screen-height 1170 \
  -anatomiaShots /tmp/anatomia_shots -anatomiaDp 400 -anatomiaQuit
```

This drives the whole app (all screens, quiz, tour, breathing, language switch) and writes 25 PNGs. Use `-screen-width 1366 -screen-height 1024 -anatomiaDp 1100` for the tablet layout.
