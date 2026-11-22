using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Education;
using Anatomia.Simulation;
using Anatomia.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Static project validation: content completeness, prefab wiring, scene references,
    /// UXML ↔ C# element contracts and localization keys. Used by the menu, batch mode and tests.
    /// </summary>
    public static class AnatomiaValidator
    {
        /// <summary>Element names each screen's C# controller queries (must exist in its UXML).</summary>
        public static readonly Dictionary<string, string[]> RequiredElements = new Dictionary<string, string[]>
        {
            ["Splash"] = new[] { "splash-progress-fill" },
            ["Home"] = new[] { "btn-atlas", "btn-lang", "btn-credits", "btn-continue", "btn-continue-3d", "btn-systems", "btn-progress", "home-system-name", "home-progress-label", "home-progress-fill", "home-ar-status" },
            ["Systems"] = new[] { "btn-back", "systems-grid", "system-sheet", "sheet-title", "sheet-desc", "sheet-stats", "sheet-ar-note", "systems-toast", "btn-ar", "btn-3d", "btn-sheet-close", "btn-quiz" },
            ["ARScan"] = new[] { "btn-back", "btn-3d", "btn-restart", "btn-place", "scan-status", "scan-text", "scan-icon", "tracking-banner", "tracking-text" },
            ["Explore"] = new[] { "btn-back", "explore-title", "explore-mode", "explore-hint", "toast", "btn-layers", "btn-labels", "btn-tour", "btn-breathing", "btn-quiz", "btn-reset", "btn-reposition",
                "organ-panel", "organ-dot", "organ-name", "organ-latin", "organ-part", "organ-layer", "organ-desc", "organ-function", "organ-fact", "btn-organ-close", "btn-isolate", "btn-hide", "btn-ghost", "btn-focus",
                "layers-panel", "layers-list", "btn-layers-close", "btn-layers-showall", "tour-card", "tour-step", "tour-title", "tour-body", "btn-tour-prev", "btn-tour-next", "btn-tour-close", "tracking-banner", "tracking-text" },
            ["Breathing"] = new[] { "btn-back", "phase-panel", "phase-label", "bpm-label", "breath-text", "phase-fill", "btn-play", "play-icon", "btn-breath-reset", "speed-slider", "speed-label", "btn-depth-quiet", "btn-depth-deep", "tracking-banner", "tracking-text" },
            ["Quiz"] = new[] { "btn-back", "quiz-progress-label", "quiz-score", "quiz-progress-fill", "quiz-card", "quiz-type", "quiz-prompt", "quiz-options", "quiz-identify-hint", "quiz-feedback", "feedback-icon", "feedback-title", "feedback-text", "btn-next" },
            ["Results"] = new[] { "btn-home", "btn-retry", "btn-explore", "results-title", "results-score", "results-percent", "results-message", "results-stars", "results-badge", "results-score-block", "stat-organs", "stat-best", "stat-attempts", "stat-tour", "results-completion", "results-completion-fill" },
            ["Credits"] = new[] { "btn-back" },
            ["ModeSelect"] = new[] { "btn-back", "modes-grid", "modes-note" },
            ["Dashboard"] = new[] { "btn-back", "dash-overall", "dash-overall-fill", "dash-organs", "dash-quizzes", "dash-tours", "dash-anims", "dash-systems", "dash-history", "dash-history-empty" },
            ["Atlas"] = new[] { "btn-back", "atlas-title", "atlas-mode", "atlas-hint", "toast", "search-field", "search-placeholder",
                "explorer-panel", "explorer-tree", "explorer-path", "btn-explorer-close", "btn-explorer-showall",
                "btn-search-open", "btn-search-clear", "btn-explorer-collapse", "explorer-summary",
                "organ-panel", "organ-dot", "organ-name", "organ-latin", "organ-system", "organ-part", "organ-desc", "organ-function", "organ-fact", "organ-fact-box",
                "btn-organ-close", "btn-isolate", "btn-ghost", "btn-hide", "btn-focus",
                "views-panel", "view-front", "view-back", "view-left", "view-right", "view-top", "view-bottom", "explode-slider", "layers-list",
                "anim-panel", "anim-list", "anim-bar", "anim-title", "anim-step-title", "anim-step-text", "anim-steps", "anim-timeline", "anim-speed", "anim-speed-label",
                "anim-play-icon", "btn-anim-play", "btn-anim-restart", "btn-anim-close",
                "webcam-panel", "webcam-status", "webcam-device", "cam-toggle-label", "hands-toggle-label", "hands-status", "btn-webcam-close", "btn-cam-toggle",
                "btn-cam-next", "btn-cam-mirror", "btn-place-reset", "btn-hands", "btn-body", "body-toggle-label", "body-status",
                "tour-card", "tour-step", "tour-title", "tour-body", "btn-tour-prev", "btn-tour-next", "btn-tour-close",
                "atlas-toolbar", "btn-explorer", "btn-views", "btn-explode", "btn-labels", "btn-anim", "btn-tour", "btn-quiz", "btn-webcam", "btn-reposition",
                "btn-reset", "btn-fullscreen", "btn-exit-fullscreen", "tracking-banner", "tracking-text" },
        };

        /// <summary>All code-built keys, including the families generated from enums.</summary>
        public static IEnumerable<string> AllCodeKeys()
        {
            foreach (var k in CodeKeys) yield return k;
            foreach (var m in new[] { "ar", "desktop", "webcam", "vr" }) { yield return $"mode.{m}.name"; yield return $"mode.{m}.desc"; }
            foreach (var k in new[] { "mode.reason.mobile_only", "mode.reason.ar_unsupported", "mode.reason.desktop_only", "mode.reason.no_webcam",
                                      "mode.ar.ok", "mode.desktop.ok", "mode.desktop.on_mobile", "mode.webcam.ok", "mode.vr.ok", "mode.vr.simulation" }) yield return k;
            foreach (var st in System.Enum.GetNames(typeof(WebcamState))) yield return "webcam.state." + st.ToLowerInvariant();
            foreach (var st in System.Enum.GetNames(typeof(Anatomia.WebcamXR.HandTracking.HandTrackingStatus))) yield return "hands.status." + st.ToLowerInvariant();
            foreach (var st in System.Enum.GetNames(typeof(Anatomia.WebcamXR.HandTracking.HandTrackingStatus))) yield return "body.status." + st.ToLowerInvariant();
            foreach (var g in System.Enum.GetNames(typeof(Anatomia.WebcamXR.HandTracking.HandGesture))) yield return "hands.gesture." + g.ToLowerInvariant();
            foreach (var l in AnatomyLayers.All) yield return AnatomyLayers.LocKey(l);
            foreach (var k in new[] { "atlas.title", "atlas.body", "atlas.search_results", "atlas.no_results", "atlas.organ_count", "atlas.opacity", "atlas.only",
                                      "atlas.whole", "atlas.labels_tip", "atlas.hint_3d", "atlas.hint_webcam", "webcam.start", "webcam.stop", "webcam.device",
                                      "hands.enable", "hands.disable", "hands.count", "dash.system_meta", "dash.h.organ", "dash.h.quiz", "dash.h.tour",
                                      "dash.h.animation", "dash.h.mode", "vr.simulation", "vr.menu_title", "vr.heartbeat", "vr.breathing", "vr.stop_anim",
                                      "vr.exit", "vr.help", "tool.explode", "tool.reset", "anim.simplified",
                                      "vr.menu", "vr.real_world", "vr.animate", "vr.real_world_sim", "vr.real_world_headset" }) yield return k;
        }

        /// <summary>Localization keys built dynamically in code (not visible as "#key" in UXML).</summary>
        public static readonly string[] CodeKeys =
        {
            "body.play_hint", "body.enable", "body.disable", "body.found", "body.searching", "body.no_skeleton", "body.calibrate_hint",
            "vr.hands", "vr.hands_status", "vr.hands_help", "vr.hands_headset", "vr.hands_failed",
            "vr.tour_heading", "vr.tour_to_quiz", "vr.lesson_stop", "vr.lesson_done", "vr.lesson_bravo", "vr.lesson_home_hint", "vr.lesson_unavailable", "vr.quiz_result", "vr.home", "vr.keep_exploring",
            "vr.body", "vr.body_help", "vr.body_on", "vr.body_found", "vr.body_searching", "vr.body_headset", "vr.body_failed",
            "vr.explorer", "vr.choose_system", "vr.discover", "vr.systems", "vr.recenter", "vr.recenter_hint", "vr.visible", "vr.hidden", "vr.turn_left", "vr.turn_right", "atlas.explorer_help", "atlas.collapse", "atlas.visible_count", "atlas.clear_search", "atlas.toggle_visibility" ,
            "home.progress_value", "home.ar_available", "home.ar_unavailable", "home.start_ar", "home.start_3d",
            "systems.status_progress", "systems.coming_soon", "systems.locked_toast", "systems.sheet_stats",
            "ar.hint_place", "ar.hint_scan", "ar.status_ready", "ar.status_planes", "ar.status_searching", "ar.tracking_lost", "ar.tracking_limited",
            "ar.reason.light", "ar.reason.motion", "ar.reason.features", "ar.reason.relocalizing", "ar.reason.camera", "ar.reason.generic", "ar.status.initializing", "ar.status.unsupported",
            "explore.mode_ar", "explore.mode_3d", "explore.hint_ar", "explore.hint_3d", "explore.discovered",
            "organ.show_all", "organ.isolate", "layer.skeleton", "layer.muscles", "layer.airways", "layer.lungs",
            "tour.step", "tour.finish", "tour.next", "tour.completed",
            "breathing.phase.inspiration", "breathing.phase.expiration", "breathing.phase.rest",
            "breathing.text.inspiration", "breathing.text.expiration", "breathing.text.rest",
            "breathing.pause", "breathing.play", "breathing.speed", "breathing.bpm",
            "breathing.label.diaphragm.in", "breathing.label.diaphragm.out", "breathing.label.lungs.in", "breathing.label.lungs.out",
            "breathing.label.ribs.in", "breathing.label.ribs.out", "breathing.label.trachea.in", "breathing.label.trachea.out",
            "quiz.progress", "quiz.score", "quiz.type_identify", "quiz.type_choice", "quiz.correct", "quiz.wrong", "quiz.was", "quiz.see_results", "quiz.next",
            "results.title_great", "results.title_ok", "results.title_progress", "results.message_0", "results.message_1", "results.message_2", "results.message_3",
            "results.yes", "results.no", "results.completion",
        };

        [MenuItem("Anatomia/Validate Project", priority = 40)]
        public static void ValidateMenu()
        {
            var issues = ValidateAll();
            if (issues.Count == 0) Debug.Log("[Anatomia] Validation passed ✔");
            else foreach (var i in issues) Debug.LogError("[Anatomia] " + i);
        }

        public static List<string> ValidateAll()
        {
            var issues = new List<string>();
            issues.AddRange(ValidateContent());
            issues.AddRange(ValidatePrefab());
            issues.AddRange(ValidateUxml());
            issues.AddRange(ValidateLocalization());
            issues.AddRange(ValidateScene());
            issues.AddRange(ValidateAtlas());
            issues.AddRange(ValidateVRScene());
            return issues;
        }

        public static List<string> ValidateContent()
        {
            var issues = new List<string>();
            var catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);
            if (catalog == null) { issues.Add("SystemCatalog asset missing"); return issues; }
            if (catalog.systems.Count != 12) issues.Add($"Catalog should list 12 systems, has {catalog.systems.Count}");
            foreach (var id in AnatomySystems.All) if (catalog.Find(id) == null) issues.Add($"Catalog lacks system {id}");
            foreach (var s in catalog.systems)
            {
                if (s == null) { issues.Add("Null system in catalog"); continue; }
                if (!s.available) issues.Add($"System {s.id} not available");
                if (!s.displayName.IsComplete) issues.Add($"System {s.id}: name not localized FR+EN");
                foreach (var o in s.organs)
                {
                    if (o == null) { issues.Add($"System {s.id}: null organ"); continue; }
                    if (!o.displayName.IsComplete || !o.description.IsComplete || !o.function.IsComplete) issues.Add($"Organ {o.id}: texts not localized FR+EN");
                }
                if (s.learningCards.Count < 3) issues.Add($"System {s.id}: guided tour needs at least 3 cards");
                foreach (var c in s.learningCards) if (!c.title.IsComplete || !c.body.IsComplete) issues.Add($"System {s.id}: tour card '{c.title.fr}' not localized");
                if (s.quiz == null) { issues.Add($"System {s.id}: quiz missing"); continue; }
                if (s.quiz.questions.Count < 4) issues.Add($"System {s.id}: quiz needs at least 4 questions");
                if (!s.quiz.questions.Any(q => q.type == QuestionType.Identify)) issues.Add($"System {s.id}: quiz has no identification challenge");
                for (int i = 0; i < s.quiz.questions.Count; i++)
                {
                    var q = s.quiz.questions[i];
                    if (!q.IsValid(out var err)) issues.Add($"System {s.id} quiz question {i + 1}: {err}");
                    if (q.type == QuestionType.Identify && q.targetOrgan != null && !s.organs.Contains(q.targetOrgan)) issues.Add($"System {s.id} quiz question {i + 1}: target not in system");
                }
            }
            if (catalog.animations.Count < 8) issues.Add($"Expected 8 animation modules, found {catalog.animations.Count}");
            foreach (var a in catalog.animations)
            {
                if (a == null) { issues.Add("Null animation module"); continue; }
                if (!a.title.IsComplete || !a.description.IsComplete) issues.Add($"Animation {a.id}: texts not localized");
                if (a.steps.Count == 0) issues.Add($"Animation {a.id}: no timeline steps");
                foreach (var st in a.steps) if (!st.title.IsComplete || !st.text.IsComplete) issues.Add($"Animation {a.id}: step not localized");
            }
            var resp = catalog.Find(AnatomySystemId.Respiratory);
            if (resp == null || !resp.available) { issues.Add("Respiratory system missing or unavailable"); return issues; }
            foreach (var id in AnatomiaContentSeeder.OrganIds)
                if (!resp.organs.Any(o => o != null && o.id == id)) issues.Add($"Respiratory system lacks organ '{id}'");
            foreach (var o in resp.organs)
            {
                if (o == null) { issues.Add("Null organ reference in respiratory system"); continue; }
                if (!o.displayName.IsComplete) issues.Add($"Organ {o.id}: name not localized FR+EN");
                if (!o.description.IsComplete) issues.Add($"Organ {o.id}: description not localized FR+EN");
                if (!o.function.IsComplete) issues.Add($"Organ {o.id}: function not localized FR+EN");
            }
            if (resp.quiz == null) issues.Add("Respiratory quiz missing");
            else
            {
                if (resp.quiz.questions.Count < 8) issues.Add("Quiz should have at least 8 questions");
                for (int i = 0; i < resp.quiz.questions.Count; i++)
                {
                    var q = resp.quiz.questions[i];
                    if (!q.IsValid(out var err)) issues.Add($"Quiz question {i + 1}: {err}");
                    if (q.type == QuestionType.Identify && q.targetOrgan != null && !resp.organs.Contains(q.targetOrgan))
                        issues.Add($"Quiz question {i + 1}: target organ not part of the system");
                }
                if (!resp.quiz.questions.Any(q => q.type == QuestionType.Identify)) issues.Add("Quiz has no identification challenge");
            }
            if (resp.learningCards.Count < 3) issues.Add("Guided tour needs at least 3 learning cards");
            foreach (var c in resp.learningCards)
                if (!c.title.IsComplete || !c.body.IsComplete) issues.Add($"Learning card '{c.title.fr}' not localized FR+EN");
            return issues;
        }

        public static List<string> ValidatePrefab()
        {
            var issues = new List<string>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnatomiaSceneBuilder.ThoraxPrefabPath);
            if (prefab == null) { issues.Add("Thorax prefab missing"); return issues; }
            var model = prefab.GetComponent<AnatomyModel>();
            if (model == null) { issues.Add("Thorax prefab has no AnatomyModel"); return issues; }
            if (model.Parts.Count < 50) issues.Add($"Thorax prefab has only {model.Parts.Count} organ parts");
            if (model.Parts.Any(p => p == null || p.Organ == null || p.Renderer == null || p.Collider == null)) issues.Add("Some OrganViews are not fully wired");
            if (model.System == null) issues.Add("AnatomyModel has no system");
            var organsInPrefab = new HashSet<OrganData>(model.Parts.Where(p => p != null).Select(p => p.Organ));
            // The thorax module covers the MVP organs (the atlas adds larynx and nasal cavity).
            if (model.System != null)
                foreach (var o in model.System.organs)
                    if (System.Array.IndexOf(AnatomiaContentSeeder.OrganIds, o.id) >= 0 && !organsInPrefab.Contains(o)) issues.Add($"Organ '{o.id}' has no mesh in the prefab");
            var ribs = prefab.GetComponent<RibCageMotion>();
            if (ribs == null || ribs.Ribs.Count != 24 || ribs.Sternum == null) issues.Add("RibCageMotion should reference 24 ribs and the sternum");
            if (prefab.GetComponent<BreathingSimulation>() == null) issues.Add("BreathingSimulation missing");
            int deformers = prefab.GetComponentsInChildren<BreathingDeformer>(true).Length;
            if (deformers < 7) issues.Add($"Expected ≥7 breathing deformers (5 lobes, diaphragm, bronchi), found {deformers}");
            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && !mf.sharedMesh.isReadable) { issues.Add("Model meshes are not readable (Read/Write disabled)"); break; }
            return issues;
        }

        public static List<string> ValidateUxml()
        {
            var issues = new List<string>();
            foreach (var kv in RequiredElements)
            {
                var vta = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AnatomiaSceneBuilder.UxmlRoot + kv.Key + ".uxml");
                if (vta == null) { issues.Add($"UXML {kv.Key} missing or failed to import"); continue; }
                var tree = vta.Instantiate();
                foreach (var name in kv.Value)
                    if (tree.Q(name) == null) issues.Add($"UXML {kv.Key}: element '{name}' missing");
            }
            return issues;
        }

        public static IEnumerable<string> UxmlKeys()
        {
            var rx = new Regex("text=\"#([a-z0-9_.]+)\"");
            foreach (var s in AnatomiaSceneBuilder.ScreenUxml)
            {
                var path = AnatomiaSceneBuilder.UxmlRoot + s + ".uxml";
                if (!System.IO.File.Exists(path)) continue;
                foreach (Match m in rx.Matches(System.IO.File.ReadAllText(path))) yield return m.Groups[1].Value;
            }
        }

        public static List<string> ValidateLocalization()
        {
            var issues = new List<string>();
            var asset = Resources.Load<TextAsset>(Loc.ResourcePath);
            if (asset == null) { issues.Add("Localization table missing"); return issues; }
            var table = Loc.Parse(asset.text);
            foreach (var key in UxmlKeys().Concat(AllCodeKeys()).Distinct())
            {
                if (!table.TryGetValue(key, out var v)) issues.Add($"Localization key missing: {key}");
                else if (string.IsNullOrWhiteSpace(v[0]) || string.IsNullOrWhiteSpace(v[1])) issues.Add($"Localization key not translated FR+EN: {key}");
            }
            return issues;
        }

        public static List<string> ValidateScene()
        {
            var issues = new List<string>();
            if (!System.IO.File.Exists(AnatomiaSceneBuilder.ScenePath)) { issues.Add("Main scene missing"); return issues; }
            var previous = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(AnatomiaSceneBuilder.ScenePath, OpenSceneMode.Single);
            var app = Object.FindFirstObjectByType<AppController>(FindObjectsInactive.Include);
            if (app == null) issues.Add("Main scene has no AppController");
            else issues.AddRange(NullSerializedReferences(app));
            foreach (var c in new Component[]
                     {
                         Object.FindFirstObjectByType<UIRouter>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.AR.ARSessionController>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.AR.ARPlacementController>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.AR.InteractionController>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.WebcamBackground>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.WebcamAnatomyOverlay>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.WebcamFrameProvider>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.HandTracking.BlazeHandTrackingProvider>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.HandTracking.GestureRecognitionManager>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.HandTracking.GestureInteractionController>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.BodyTracking.BodyPoseTracker>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.BodyTracking.BodyAnatomyFitter>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.Desktop.DesktopInputController>(FindObjectsInactive.Include),
                     })
            {
                if (c == null) issues.Add("Main scene is missing a core component");
                else issues.AddRange(NullSerializedReferences(c));
            }
            var uiDoc = Object.FindFirstObjectByType<UIDocument>(FindObjectsInactive.Include);
            if (uiDoc == null || uiDoc.panelSettings == null || uiDoc.panelSettings.themeStyleSheet == null) issues.Add("UIDocument / PanelSettings / theme not configured");
            if (!EditorBuildSettings.scenes.Any(s => s.path == AnatomiaSceneBuilder.ScenePath && s.enabled)) issues.Add("Main scene not in build settings");
            if (!string.IsNullOrEmpty(previous) && previous != scene.path) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return issues;
        }

        /// <summary>Atlas prefab ↔ model manifest ↔ JSON content consistency, and animation targets.</summary>
        public static List<string> ValidateAtlas()
        {
            var issues = new List<string>();
            var catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefabBuilder.AtlasPrefabPath);
            if (prefab == null) { issues.Add("Atlas prefab missing"); return issues; }
            var model = prefab.GetComponent<AnatomyModel>();
            if (model == null) { issues.Add("Atlas prefab has no AnatomyModel"); return issues; }
            if (model.Parts.Count < 250) issues.Add($"Atlas has only {model.Parts.Count} parts");
            if (model.Parts.Any(p => p == null || p.Organ == null || p.Renderer == null || p.Collider == null)) issues.Add("Atlas: some OrganViews are not fully wired");
            var present = new HashSet<AnatomySystemId>(model.Parts.Where(p => p != null).Select(p => p.System));
            foreach (var id in AnatomySystems.All) if (!present.Contains(id)) issues.Add($"Atlas has no mesh for system {id}");
            var organsInAtlas = new HashSet<string>(model.Parts.Where(p => p != null && p.Organ != null).Select(p => p.Organ.id));
            if (catalog != null)
                foreach (var s in catalog.systems.Where(x => x != null))
                    foreach (var o in s.organs.Where(x => x != null))
                        if (!organsInAtlas.Contains(o.id)) issues.Add($"Organ '{o.id}' ({s.id}) has no mesh in the atlas");
            foreach (var kv in AtlasPrefabBuilder.ReadManifestOrgans())
                foreach (var organ in kv.Value)
                    if (catalog == null || catalog.FindOrgan(organ) == null) issues.Add($"Manifest organ '{organ}' ({kv.Key}) has no educational content");
            // Child-safe content (audience 10–15): no external genitalia in the atlas.
            var forbidden = new Regex("(?i)penis|glans|cavernos|spongios|testis|testes|testicular|epididym|scrot|urogenital region|pubic hair");
            foreach (var p in model.Parts.Where(x => x != null && x.Organ != null))
                if (forbidden.IsMatch(p.Organ.id) || forbidden.IsMatch(p.Organ.displayName.en ?? "")) issues.Add($"Child-safe: atlas contains '{p.Organ.id}'");
            if (System.IO.File.Exists(AtlasPrefabBuilder.ManifestPath))
                foreach (Match m in new Regex("\"sources\": \\[([^\\]]*)\\]").Matches(System.IO.File.ReadAllText(AtlasPrefabBuilder.ManifestPath)))
                    if (forbidden.IsMatch(m.Groups[1].Value)) issues.Add("Child-safe: the model manifest lists a sensitive source structure");
            var player = prefab.GetComponent<AnatomyAnimationPlayer>();
            if (player == null || player.Model == null) issues.Add("Atlas: AnatomyAnimationPlayer missing or not wired");
            else if (!player.HasBreathing) issues.Add("Atlas: breathing rig missing");
            if (catalog != null)
                foreach (var a in catalog.animations.Where(x => x != null))
                    foreach (var t in a.tracks)
                        foreach (var target in t.targets.Concat(string.IsNullOrEmpty(t.pivot) ? new string[0] : new[] { t.pivot }))
                        {
                            string organ = target.Split(':')[0];
                            string part = target.Contains(":") ? target.Split(':')[1] : null;
                            if (!model.Parts.Any(p => p != null && p.Organ != null && p.Organ.id == organ && (part == null || p.PartKey == part)))
                                issues.Add($"Animation {a.id}: target '{target}' not found in the atlas");
                        }
            return issues;
        }

        public static List<string> ValidateVRScene()
        {
            var issues = new List<string>();
            if (!System.IO.File.Exists(VRSceneBuilder.VRScenePath)) { issues.Add("VR scene missing"); return issues; }
            var previous = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.OpenScene(VRSceneBuilder.VRScenePath, OpenSceneMode.Single);
            foreach (var c in new Component[]
                     {
                         Object.FindFirstObjectByType<Anatomia.VR.VRExperienceManager>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.VR.VRInputController>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.VR.VRAnatomyInteraction>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.BodyTracking.BodyAnatomyFitter>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.BodyTracking.BodyPoseTracker>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.VR.VRWebcamHands>(FindObjectsInactive.Include),
                         Object.FindFirstObjectByType<Anatomia.WebcamXR.HandTracking.GestureRecognitionManager>(FindObjectsInactive.Include),
                     })
            {
                if (c == null) issues.Add("VR scene is missing a core component");
                else issues.AddRange(NullSerializedReferences(c));
            }
            if (!EditorBuildSettings.scenes.Any(s => s.path == VRSceneBuilder.VRScenePath && s.enabled)) issues.Add("VR scene not in build settings");
            if (!string.IsNullOrEmpty(previous) && previous != scene.path) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return issues;
        }

        static IEnumerable<string> NullSerializedReferences(Component c)
        {
            var so = new SerializedObject(c);
            var it = so.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.name != "m_Script" && it.objectReferenceValue == null)
                    yield return $"{c.GetType().Name}.{it.name} is not assigned";
            }
        }
    }
}
