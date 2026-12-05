# Android build (ARCore)

> ⚠️ **Not verified.** The Android Build Support module is not installed on the development machine, so no APK has been built yet. Settings are configured and the ARCore loader is assigned.

## 1. Install the module

Unity Hub ▸ Installs ▸ 6000.3.25f1 ▸ ⚙ ▸ **Add modules** ▸ Android Build Support (+ OpenJDK, Android SDK & NDK Tools). About 5 GB.

## 2. Configured settings (by `AnatomiaProjectSetup`)

| Setting | Value |
|---|---|
| Package name | `com.anatomia.ar` (change it before publishing) |
| Min API level | 25 (Unity 6.3 minimum; ARCore needs 24+) |
| Scripting backend / ABI | IL2CPP / ARM64 |
| Graphics API | OpenGLES3 only (widest ARCore support) |
| XR loader | ARCore, initialize on startup |
| ARCore requirement | **Optional**: non-ARCore phones use the 3D mode |
| Orientation | Auto-rotate (portrait + landscape) |

## 3. Build

- Editor: **File ▸ Build Profiles ▸ Android ▸ Switch Platform**, then **Anatomia ▸ Build ▸ Android APK** (writes `Builds/Android/AnatomiaAR.apk`).
- CLI:
  ```bash
  $UNITY -batchmode -nographics -projectPath . -buildTarget Android -executeMethod Anatomia.EditorTools.AnatomiaBatch.BuildAndroid -logFile Logs/build_android.log
  ```
- Install: `adb install -r Builds/Android/AnatomiaAR.apk`

## 4. Device test checklist

- Device on the [ARCore supported list](https://developers.google.com/ar/devices). Google Play Services for AR is installed or updated on first launch (prompted by `ARSession.Install`).
- Camera permission prompt → accept.
- Home shows "Réalité augmentée disponible" → **Placer en réalité augmentée** → scan a textured table → reticle → tap.
- Try: drag (move), twist (rotate), pinch (scale), **Réinitialiser**, **Déplacer** (re-place), cover the camera (tracking-lost banner, then recovery).
- For a Play Store release: build an AAB (`EditorUserBuildSettings.buildAppBundle = true`), create a keystore, and add a privacy policy.
