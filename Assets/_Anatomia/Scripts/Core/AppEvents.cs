using Anatomia.Anatomy;
using UnityEngine;

namespace Anatomia.Core
{
    public enum ScreenId { Splash, Home, Systems, ARScan, Explore, Breathing, Quiz, Results, Credits, ModeSelect, Atlas, Dashboard }

    public enum ViewMode { None, AR, Preview, Webcam }

    public enum TrackingStatus { Initializing, Tracking, Limited, Lost, Unsupported }

    public enum BreathingPhase { Rest, Inspiration, Expiration }

    /// <summary>An organ was selected (Organ == null means the selection was cleared).</summary>
    public struct OrganSelectedEvent { public OrganData Organ; public OrganView Part; }

    /// <summary>The user tapped a visible organ part on the model (raw input, before any screen logic).</summary>
    public struct OrganTappedEvent { public OrganData Organ; public OrganView Part; }

    /// <summary>Visibility / opacity / isolation state of the model changed.</summary>
    public struct AnatomyStateChangedEvent { }

    public struct ModelPlacedEvent { public Pose Pose; }

    public struct TrackingStatusEvent { public TrackingStatus Status; public string ReasonKey; }

    public struct PlacementAvailabilityEvent { public bool CanPlace; }

    public struct BreathingPhaseEvent { public BreathingPhase Phase; }

    public struct LanguageChangedEvent { public Language Language; }

    public struct ScreenChangedEvent { public ScreenId Screen; }

    /// <summary>The four experience modes offered on the mode selection screen.</summary>
    public enum ExperienceMode { MobileAR = 0, Desktop3D = 1, WebcamXR = 2, HeadsetVR = 3 }

    public struct ExperienceModeChangedEvent { public ExperienceMode Mode; }

    public enum WebcamState { Stopped, RequestingPermission, Starting, Running, PermissionDenied, NoDevice, Disconnected, Error }

    public struct WebcamStateEvent { public WebcamState State; public string DeviceName; }

    /// <summary>The active anatomy model changed (thorax module ↔ full-body atlas).</summary>
    public struct ActiveModelChangedEvent { public AnatomyModel Model; }
}
