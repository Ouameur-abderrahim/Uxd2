# iOS build (ARKit)

> ⚠️ **Status (2026-11-14, after the full-anatomy extension): export blocked without Xcode.**
> - The ARKit plug-in's build preprocessor now stops the export: it requires an installed Xcode (version check, plus `actool` to compile reference-image libraries).
> - The MVP export had succeeded earlier the same day (0 errors).
> - Install Xcode first.
> - Compiling, signing and running on a device have never been verified.

## Configured settings

| Setting | Value |
|---|---|
| Bundle id | `com.anatomia.ar` (change it to your team's identifier) |
| Target | iPhone + iPad, iOS 15.0+ |
| Camera usage (Info.plist) | "Anatomia AR utilise la caméra pour afficher le modèle anatomique dans ta pièce (réalité augmentée)." |
| XR loader | ARKit; requirement **Optional** (not added to `UIRequiredDeviceCapabilities`, so non-ARKit devices get the 3D mode); Face Tracking off |
| Scripting backend | IL2CPP (arm64, Metal) |

## Steps

1. Install Xcode from the App Store and run `sudo xcode-select -s /Applications/Xcode.app`.
2. Export the project: **Anatomia ▸ Build ▸ iOS Xcode Project**, or
   ```bash
   $UNITY -batchmode -nographics -projectPath . -buildTarget iOS -executeMethod Anatomia.EditorTools.AnatomiaBatch.BuildIOS -logFile Logs/build_ios.log
   ```
3. Open `Builds/iOS/Unity-iPhone.xcodeproj` ▸ target **Unity-iPhone** ▸ Signing & Capabilities ▸ select your Team.
4. Connect an ARKit device (iPhone 6s or later / iPad 5th gen or later) ▸ Run.
5. Use the same device checklist as in `build-android.md`.
