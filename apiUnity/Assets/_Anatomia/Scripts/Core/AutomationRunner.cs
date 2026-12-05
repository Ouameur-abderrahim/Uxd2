using System;
using System.Collections;
using System.IO;
using System.Linq;
using Anatomia.Anatomy;
using Anatomia.Education;
using Anatomia.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.Core
{
    /// <summary>
    /// Opt-in UI smoke test for desktop/dev builds. Inert unless the player is started with
    ///   -anatomiaShots &lt;outputDir&gt; [-anatomiaDp &lt;panelWidthDp&gt;] [-anatomiaQuit]
    /// It drives the real application flow (every screen, organ selection, layers, tour,
    /// breathing, a full quiz, results, language switch) and writes a screenshot per step.
    /// </summary>
    public class AutomationRunner : MonoBehaviour
    {
        [SerializeField] AppController m_App;

        string m_Dir;
        int m_Index;
        bool m_Offscreen;
        int m_W = 1080, m_H = 2340;
        RenderTexture m_CamRT, m_UiRT;

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            m_Dir = Arg("-anatomiaShots");
            if (string.IsNullOrEmpty(m_Dir) || m_App == null) { enabled = false; yield break; }
            Directory.CreateDirectory(m_Dir);
            Application.runInBackground = true; // the window may not have focus when launched from a shell/CI
            Debug.Log("[Anatomia][Auto] UI automation started → " + m_Dir);

            // Batch mode has no window back buffer: render camera and UI into textures and composite them.
            m_Offscreen = Application.isBatchMode;
            if (int.TryParse(Arg("-screen-width"), out int w) && w > 0) m_W = w;
            if (int.TryParse(Arg("-screen-height"), out int h) && h > 0) m_H = h;
            var ps = m_App.UI.Document.panelSettings;
            if (m_Offscreen)
            {
                m_CamRT = new RenderTexture(m_W, m_H, 24, RenderTextureFormat.ARGB32);
                m_UiRT = new RenderTexture(m_W, m_H, 24, RenderTextureFormat.ARGB32);
                ps.targetTexture = m_UiRT;
                ps.clearColor = true;
                ps.colorClearValue = new Color(0f, 0f, 0f, 0f);
                m_App.Preview.Camera.aspect = (float)m_W / m_H;
            }
            var dpArg = Arg("-anatomiaDp");
            if (float.TryParse(dpArg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float widthDp) && widthDp > 0f)
            {
                ps.scaleMode = PanelScaleMode.ConstantPixelSize;
                ps.scale = (m_Offscreen ? m_W : Screen.width) / widthDp;
            }

            yield return new WaitForSeconds(0.8f);
            yield return Shot("splash");
            while (!m_App.BootCompleted) yield return null;
            yield return new WaitForSeconds(0.6f);
            yield return Shot("home");

            m_App.GoSystems();
            yield return Wait();
            yield return Shot("systems");
            m_App.UI.Get<SystemsScreen>(ScreenId.Systems).OpenSheet(m_App.DefaultSystem);
            yield return Wait();
            yield return Shot("systems_sheet");

            m_App.UI.Show(ScreenId.ARScan);
            yield return Wait();
            yield return Shot("ar_scan_overlay");

            m_App.StartSystem(m_App.DefaultSystem, false);
            yield return new WaitForSeconds(1.2f);
            yield return Shot("explore");

            var model = m_App.Model;
            OrganData O(string id) => model.Organs.First(o => o.id == id);
            var explore = m_App.UI.Get<ExploreScreen>(ScreenId.Explore);

            model.Select(O("lung_left"), model.Parts.First(p => p.name == "Lung_L_Superior"));
            yield return Wait();
            yield return Shot("organ_panel_lung");
            model.Select(O("diaphragm"));
            yield return Wait();
            yield return Shot("organ_panel_diaphragm");
            model.ToggleIsolate(O("diaphragm"));
            yield return Wait();
            yield return Shot("organ_isolated");
            model.ResetState();

            explore.ToggleLayers();
            model.SetLayerOpacity(AnatomyLayer.Skeleton, 0.25f);
            model.SetLayerVisible(AnatomyLayer.Muscles, false);
            yield return Wait();
            yield return Shot("layers_menu");
            explore.ToggleLayers();
            explore.ToggleLabels();
            yield return Wait();
            yield return Shot("labels_skeleton_transparent");
            explore.ToggleLabels();
            model.ShowAll();

            explore.StartTour();
            yield return new WaitForSeconds(0.8f);
            yield return Shot("tour_step1");
            explore.TourNext();
            explore.TourNext();
            yield return new WaitForSeconds(0.8f);
            yield return Shot("tour_step3");
            explore.EndTour();

            m_App.StartBreathing();
            m_App.Breathing.SetDepth(1f);
            m_App.Breathing.Pause();
            m_App.Breathing.Scrub(0.1f);
            yield return Wait();
            yield return Shot("breathing_rest_phase");
            m_App.Breathing.Scrub(m_App.Breathing.InspiratoryFraction - 0.001f);
            yield return Wait();
            yield return Shot("breathing_inspiration_peak");
            m_App.Breathing.Scrub(0.8f);
            yield return Wait();
            yield return Shot("breathing_expiration");
            m_App.OpenExplore();

            m_App.StartQuiz();
            yield return Wait();
            var quiz = m_App.UI.Get<QuizScreen>(ScreenId.Quiz);
            var session = quiz.Session;
            int q = 0;
            bool shotMcq = false, shotWrong = false, shotIdentify = false;
            while (session != null && !session.IsComplete && q < 30)
            {
                var cur = session.Current;
                if (cur.type == QuestionType.MultipleChoice)
                {
                    if (!shotMcq) { yield return Shot("quiz_question"); shotMcq = true; }
                    bool answerWrong = !shotWrong;
                    quiz.DebugAnswerChoice(answerWrong ? (cur.correctIndex + 1) % cur.options.Count : cur.correctIndex);
                    if (answerWrong) { yield return Wait(); yield return Shot("quiz_feedback_wrong"); shotWrong = true; }
                }
                else
                {
                    if (!shotIdentify) { yield return Shot("quiz_identify"); }
                    EventBus<OrganTappedEvent>.Publish(new OrganTappedEvent { Organ = cur.targetOrgan, Part = model.Parts.First(p => p.Organ == cur.targetOrgan) });
                    if (!shotIdentify) { yield return Wait(); yield return Shot("quiz_identify_correct"); shotIdentify = true; }
                }
                yield return null;
                quiz.DebugNext();
                yield return null;
                q++;
            }
            yield return Wait();
            yield return Shot("results");

            m_App.GoHome();
            yield return Wait();
            m_App.ShowProgress();
            yield return Wait();
            yield return Shot("progress");
            m_App.ShowCredits();
            yield return Wait();
            yield return Shot("credits");

            m_App.GoHome();
            m_App.ToggleLanguage();
            yield return Wait();
            yield return Shot("home_en");
            m_App.StartSystem(m_App.DefaultSystem, false);
            yield return new WaitForSeconds(0.8f);
            model.Select(O("trachea"));
            yield return Wait();
            yield return Shot("organ_panel_en");
            m_App.ToggleLanguage();

            // ---------------- full-body atlas ----------------
            m_App.OpenModeSelect();
            yield return Wait();
            yield return Shot("mode_select");
            m_App.StartExperience(ExperienceMode.Desktop3D);
            yield return new WaitForSeconds(1.2f);
            var atlasScreen = m_App.UI.Get<Anatomia.UI.AtlasScreen>(ScreenId.Atlas);
            atlasScreen.DebugExplorer(true);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("atlas_overview");
            atlasScreen.DebugExpandSystem(Anatomy.AnatomySystemId.Cardiovascular);
            atlasScreen.DebugSelect("heart");
            yield return new WaitForSeconds(1f);
            yield return Shot("atlas_heart_selected");
            atlasScreen.DebugSetSearch("fémur");
            yield return Wait();
            yield return Shot("atlas_search");
            atlasScreen.DebugSetSearch("");
            m_App.Atlas.ClearSelection();
            atlasScreen.DebugExplorer(false);
            m_App.Atlas.ShowOnlySystems();
            atlasScreen.DebugOpenViews();
            atlasScreen.DebugExplode(0.7f);
            yield return new WaitForSeconds(1f);
            yield return Shot("atlas_exploded_all_systems");
            atlasScreen.DebugExplode(0f);
            atlasScreen.DebugClosePopovers();
            m_App.Atlas.ShowOnlySystems(Anatomy.AnatomySystemId.Skeletal);
            atlasScreen.DebugSetView(Anatomia.AR.PreviewCameraController.ViewPreset.Left);
            atlasScreen.DebugLabels(true);
            yield return new WaitForSeconds(1f);
            yield return Shot("atlas_skeleton_left_view_labels");
            atlasScreen.DebugLabels(false);
            atlasScreen.DebugSetView(Anatomia.AR.PreviewCameraController.ViewPreset.Front);
            atlasScreen.DebugOpenAnimations();
            yield return Wait();
            yield return Shot("atlas_animation_list");
            foreach (var anim in new[] { ("heartbeat", 0.3f), ("circulation", 0.2f), ("digestion", 0.4f), ("muscle_contraction", 0.5f), ("nerve_signal", 0.35f), ("kidney_filtration", 0.65f), ("breathing", 0.39f) })
            {
                atlasScreen.DebugPlayAnimation(anim.Item1);
                yield return new WaitForSeconds(0.6f);
                m_App.Animations.Scrub(anim.Item2);
                yield return new WaitForSeconds(0.6f);
                yield return Shot("anim_" + anim.Item1);
            }
            atlasScreen.DebugStopAnimation();
            m_App.SetCurrentSystem(m_App.Catalog.Find(Anatomy.AnatomySystemId.Digestive));
            atlasScreen.DebugTour();
            yield return new WaitForSeconds(1f);
            yield return Shot("atlas_tour_digestive");
            atlasScreen.DebugEndTour();
            m_App.StartQuiz();
            yield return Wait();
            yield return Shot("atlas_quiz_digestive");
            m_App.Back();
            yield return Wait();
            atlasScreen.DebugFullscreen(true);
            yield return Wait();
            yield return Shot("atlas_fullscreen");
            atlasScreen.DebugFullscreen(false);
            m_App.OpenModeSelect();
            if (m_App.CheckMode(ExperienceMode.WebcamXR).Available)
            {
                m_App.StartExperience(ExperienceMode.WebcamXR);
                yield return new WaitForSeconds(3f);
                yield return Shot("webcam_xr");
                Debug.Log($"[Anatomia][Auto] Webcam state: {m_App.Webcam.State}, devices: {m_App.Webcam.Devices.Count}, frame {m_App.Webcam.Width}x{m_App.Webcam.Height}, frames received {m_App.Webcam.FrameCount}");
                bool handsOn = m_App.SetHandTracking(true);
                yield return new WaitForSeconds(6f);
                var hp = m_App.HandProvider;
                Debug.Log($"[Anatomia][Auto] Hand tracking: enabled {handsOn}, status {hp.Status}, frames processed {hp.FrameId}, avg {hp.LastProcessMs:0.0} ms/frame, hands now {hp.Hands.Count}, gesture {m_App.HandGestures.PrimaryGesture}");
                m_App.SetHandTracking(false);
                m_App.OpenModeSelect();
            }
            else Debug.Log("[Anatomia][Auto] Webcam XR unavailable here: " + m_App.CheckMode(ExperienceMode.WebcamXR).ReasonKey);
            m_App.ShowDashboard();
            yield return Wait();
            yield return Shot("dashboard");

            Debug.Log($"[Anatomia][Auto] UI automation finished: {m_Index} screenshots.");
            if (Environment.GetCommandLineArgs().Contains("-anatomiaQuit")) Application.Quit();
        }

        static WaitForSeconds Wait() => new WaitForSeconds(0.5f);

        IEnumerator Shot(string name)
        {
            var path = Path.Combine(m_Dir, $"{++m_Index:00}_{name}.png");
            if (!m_Offscreen)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("[Anatomia][Auto] " + path);
                yield return null;
                yield break;
            }

            var cam = m_App.ActiveCamera;
            if (cam != null)
            {
                cam.targetTexture = m_CamRT;
                cam.aspect = (float)m_W / m_H;
            }
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            if (cam != null) cam.Render();
            var bg = Read(m_CamRT);
            var ui = Read(m_UiRT);
            if (cam != null) cam.targetTexture = null;
            var a = bg.GetPixels32();
            var b = ui.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                // UI is rendered with straight alpha onto a transparent target.
                float ua = b[i].a / 255f;
                a[i] = new Color32(
                    (byte)Mathf.Clamp(b[i].r * ua + a[i].r * (1f - ua), 0, 255),
                    (byte)Mathf.Clamp(b[i].g * ua + a[i].g * (1f - ua), 0, 255),
                    (byte)Mathf.Clamp(b[i].b * ua + a[i].b * (1f - ua), 0, 255), 255);
            }
            bg.SetPixels32(a);
            File.WriteAllBytes(path, bg.EncodeToPNG());
            Destroy(bg);
            Destroy(ui);
            Debug.Log("[Anatomia][Auto] " + path);
        }

        Texture2D Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }
    }
}
