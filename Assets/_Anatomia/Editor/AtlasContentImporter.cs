using System;
using System.Collections.Generic;
using System.IO;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Education;
using Anatomia.Simulation;
using UnityEditor;
using UnityEngine;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Converts the educational content of the full-body atlas (Content/Atlas/*.json and
    /// Content/Animations/animations.json) into the runtime ScriptableObjects in Data/.
    /// The JSON files are the source of truth for the organs, systems, tours, quizzes and
    /// animations they define: their assets are updated on every import. Organs referenced with
    /// {"ref": id} (the hand-written respiratory MVP organs) are reused and never overwritten.
    /// Menu: Anatomia ▸ Content ▸ Import Atlas Content.
    /// </summary>
    public static class AtlasContentImporter
    {
        public const string ContentRoot = "Assets/_Anatomia/Content";
        public const string AtlasContentDir = ContentRoot + "/Atlas";
        public const string AnimationsJson = ContentRoot + "/Animations/animations.json";
        const string DataRoot = AnatomiaContentSeeder.DataRoot;

        // ---------------------------------------------------------------- DTOs (JsonUtility)
#pragma warning disable 0649
        [Serializable] public class TextDto { public string fr; public string en; }
        [Serializable] public class OrganDto
        {
            public string id, @ref, latin, layer, color, kw;
            public bool own;
            public TextDto name, desc, func, fact;
        }
        [Serializable] public class TourDto { public string organ; public TextDto title, body; }
        [Serializable] public class QuestionDto
        {
            public string type, organ;
            public TextDto prompt, explanation;
            public List<TextDto> options;
            public int correct;
        }
        [Serializable] public class QuizDto { public TextDto title; public List<QuestionDto> questions; }
        [Serializable] public class SystemDto
        {
            public string system, icon, color, defaultLayer;
            public int order;
            public bool merge;
            public TextDto name, description;
            public List<OrganDto> organs;
            public List<TourDto> tour;
            public QuizDto quiz;
        }
        [Serializable] public class TrackDto
        {
            public string effect, color, pivot, pivotEnd;
            public List<string> targets;
            public float phase, duty = 1f, amount = 1f;
            public int count = 1;
            public float[] axis;
        }
        [Serializable] public class StepDto { public float time; public TextDto title, text; }
        [Serializable] public class ModuleDto
        {
            public string id, icon, focus;
            public float cycleSeconds = 4f;
            public List<string> systems, showOrgans;
            public TextDto title, description;
            public List<TrackDto> tracks;
            public List<StepDto> steps;
        }
        [Serializable] public class AnimationsDto { public string note; public List<ModuleDto> modules; }
#pragma warning restore 0649

        public class Report
        {
            public readonly List<string> errors = new List<string>();
            public int organs, systems, questions, animations;
            public override string ToString() => $"{systems} systems, {organs} organs, {questions} quiz questions, {animations} animations, {errors.Count} errors";
        }

        static LocalizedText T(TextDto t) => t == null ? default : new LocalizedText(t.fr, t.en);

        static Color ParseColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c)) return c;
            return fallback;
        }

        static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            created = a == null;
            if (created) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); }
            return a;
        }

        public static List<SystemDto> ReadSystems(Report report = null)
        {
            var list = new List<SystemDto>();
            if (!Directory.Exists(AtlasContentDir)) return list;
            foreach (var file in Directory.GetFiles(AtlasContentDir, "*.json"))
            {
                try
                {
                    var dto = JsonUtility.FromJson<SystemDto>(File.ReadAllText(file));
                    if (dto == null || string.IsNullOrEmpty(dto.system)) { report?.errors.Add(file + ": missing 'system'"); continue; }
                    list.Add(dto);
                }
                catch (Exception e) { report?.errors.Add(file + ": " + e.Message); }
            }
            list.Sort((a, b) => a.order.CompareTo(b.order));
            return list;
        }

        [MenuItem("Anatomia/Content/Import Atlas Content", priority = 25)]
        public static void ImportMenu()
        {
            var r = Import();
            Debug.Log("[Anatomia] Atlas content imported: " + r);
            foreach (var e in r.errors) Debug.LogError("[Anatomia] Atlas content: " + e);
        }

        public static Report Import()
        {
            var report = new Report();
            AnatomiaContentSeeder.EnsureFolder(DataRoot + "/Organs");
            AnatomiaContentSeeder.EnsureFolder(DataRoot + "/Systems");
            AnatomiaContentSeeder.EnsureFolder(DataRoot + "/Quiz");
            AnatomiaContentSeeder.EnsureFolder(DataRoot + "/Animations");
            var catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);
            if (catalog == null) catalog = AnatomiaContentSeeder.Seed(false);

            var dtos = ReadSystems(report);
            var organById = new Dictionary<string, OrganData>();
            foreach (var o in catalog.AllOrgans()) organById[o.id] = o;
            var ordered = new List<AnatomySystemData>();

            // Pass 1: organs (all systems first, so refs across systems resolve, e.g. pancreas in endocrine).
            foreach (var dto in dtos)
            {
                if (!AnatomySystems.TryParse(dto.system, out var sysId)) { report.errors.Add("unknown system " + dto.system); continue; }
                var layerDefault = ParseLayer(dto.defaultLayer, AnatomyLayer.Viscera);
                foreach (var od in dto.organs ?? new List<OrganDto>())
                {
                    if (!string.IsNullOrEmpty(od.@ref)) continue;
                    if (string.IsNullOrEmpty(od.id)) { report.errors.Add(dto.system + ": organ without id"); continue; }
                    var o = LoadOrCreate<OrganData>($"{DataRoot}/Organs/Organ_{od.id}.asset", out _);
                    o.id = od.id;
                    o.system = sysId;
                    o.displayName = T(od.name);
                    o.latinName = od.latin;
                    o.layer = ParseLayer(od.layer, layerDefault);
                    o.color = ParseColor(od.color, Color.white);
                    o.description = T(od.desc);
                    o.function = T(od.func);
                    o.funFact = T(od.fact);
                    o.keywords = od.kw;
                    EditorUtility.SetDirty(o);
                    organById[o.id] = o;
                    report.organs++;
                }
            }

            // Pass 2: systems, tours, quizzes.
            foreach (var dto in dtos)
            {
                if (!AnatomySystems.TryParse(dto.system, out var sysId)) continue;
                var sys = LoadOrCreate<AnatomySystemData>($"{DataRoot}/Systems/System_{sysId}.asset", out _);
                sys.id = sysId;
                sys.defaultLayer = ParseLayer(dto.defaultLayer, AnatomyLayer.Viscera);
                var organs = new List<OrganData>();
                foreach (var od in dto.organs ?? new List<OrganDto>())
                {
                    string id = string.IsNullOrEmpty(od.@ref) ? od.id : od.@ref;
                    if (!organById.TryGetValue(id ?? "", out var o)) { report.errors.Add($"{dto.system}: organ '{id}' not found"); continue; }
                    if (!string.IsNullOrEmpty(od.@ref) && od.own && o.system != sysId) { o.system = sysId; EditorUtility.SetDirty(o); }
                    organs.Add(o);
                }

                if (dto.merge)
                {
                    // Keep the hand-written MVP system (texts, cards, quiz) and only add new organs.
                    foreach (var o in organs) if (!sys.organs.Contains(o)) sys.organs.Add(o);
                    if (sysId == AnatomySystemId.Respiratory) sys.hasDetailedModule = true;
                }
                else
                {
                    sys.displayName = T(dto.name);
                    sys.description = T(dto.description);
                    sys.icon = string.IsNullOrEmpty(dto.icon) ? "body" : dto.icon;
                    sys.accentColor = ParseColor(dto.color, sys.accentColor);
                    sys.organs = organs;
                    sys.learningCards = new List<LearningCard>();
                    foreach (var tour in dto.tour ?? new List<TourDto>())
                    {
                        OrganData target = null;
                        if (!string.IsNullOrEmpty(tour.organ) && !organById.TryGetValue(tour.organ, out target))
                            report.errors.Add($"{dto.system}: tour organ '{tour.organ}' not found");
                        sys.learningCards.Add(new LearningCard { title = T(tour.title), body = T(tour.body), organ = target });
                    }
                    if (dto.quiz != null) sys.quiz = BuildQuiz(sysId, dto, organById, report);
                }
                sys.available = true;
                EditorUtility.SetDirty(sys);
                ordered.Add(sys);
                report.systems++;
            }

            // Catalog order: JSON order; any system without JSON (should not happen) is kept at the end.
            foreach (var s in catalog.systems) if (s != null && !ordered.Contains(s)) ordered.Add(s);
            catalog.systems = ordered;
            catalog.animations = ImportAnimations(report);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return report;
        }

        static AnatomyLayer ParseLayer(string s, AnatomyLayer fallback)
            => !string.IsNullOrEmpty(s) && Enum.TryParse(s, true, out AnatomyLayer l) ? l : fallback;

        static QuizData BuildQuiz(AnatomySystemId sysId, SystemDto dto, Dictionary<string, OrganData> organs, Report report)
        {
            var q = LoadOrCreate<QuizData>($"{DataRoot}/Quiz/Quiz_{sysId}.asset", out _);
            q.id = dto.system;
            q.title = T(dto.quiz.title);
            q.questions = new List<QuizQuestion>();
            foreach (var qd in dto.quiz.questions ?? new List<QuestionDto>())
            {
                if (qd.type == "identify")
                {
                    if (!organs.TryGetValue(qd.organ ?? "", out var target)) { report.errors.Add($"{dto.system}: quiz organ '{qd.organ}' not found"); continue; }
                    var prompt = qd.prompt != null && !string.IsNullOrEmpty(qd.prompt.fr) ? T(qd.prompt)
                        : new LocalizedText("Défi : touche « " + target.displayName.fr + " » sur le modèle.",
                                            "Challenge: tap \"" + target.displayName.en + "\" on the model.");
                    q.questions.Add(new QuizQuestion { type = QuestionType.Identify, prompt = prompt, targetOrgan = target, explanation = T(qd.explanation) });
                }
                else
                {
                    var question = new QuizQuestion { type = QuestionType.MultipleChoice, prompt = T(qd.prompt), correctIndex = qd.correct, explanation = T(qd.explanation) };
                    foreach (var opt in qd.options ?? new List<TextDto>()) question.options.Add(T(opt));
                    q.questions.Add(question);
                }
                if (!q.questions[q.questions.Count - 1].IsValid(out var err)) report.errors.Add($"{dto.system}: question {q.questions.Count}: {err}");
                report.questions++;
            }
            EditorUtility.SetDirty(q);
            return q;
        }

        public static AnimationsDto ReadAnimations()
            => File.Exists(AnimationsJson) ? JsonUtility.FromJson<AnimationsDto>(File.ReadAllText(AnimationsJson)) : null;

        static List<AnimationModuleData> ImportAnimations(Report report)
        {
            var list = new List<AnimationModuleData>();
            AnimationsDto dto;
            try { dto = ReadAnimations(); }
            catch (Exception e) { report.errors.Add("animations.json: " + e.Message); return list; }
            if (dto?.modules == null) return list;
            foreach (var md in dto.modules)
            {
                var a = LoadOrCreate<AnimationModuleData>($"{DataRoot}/Animations/Anim_{md.id}.asset", out _);
                a.id = md.id;
                a.title = T(md.title);
                a.description = T(md.description);
                a.icon = string.IsNullOrEmpty(md.icon) ? "play" : md.icon;
                a.cycleSeconds = md.cycleSeconds;
                a.focusOrgan = md.focus;
                a.systems = new List<AnatomySystemId>();
                foreach (var s in md.systems ?? new List<string>())
                    if (AnatomySystems.TryParse(s, out var id)) a.systems.Add(id); else report.errors.Add($"animation {md.id}: unknown system {s}");
                a.showOrgans = new List<string>(md.showOrgans ?? new List<string>());
                a.tracks = new List<AnimationTrack>();
                foreach (var td in md.tracks ?? new List<TrackDto>())
                {
                    if (!Enum.TryParse(td.effect, out AnimationEffect effect)) { report.errors.Add($"animation {md.id}: unknown effect {td.effect}"); continue; }
                    a.tracks.Add(new AnimationTrack
                    {
                        effect = effect,
                        targets = new List<string>(td.targets ?? new List<string>()),
                        phase = td.phase, duty = td.duty <= 0f ? 1f : td.duty, amount = td.amount, count = Mathf.Max(1, td.count),
                        color = ParseColor(td.color, Color.white),
                        pivot = td.pivot, pivotEnd = string.IsNullOrEmpty(td.pivotEnd) ? "bottom" : td.pivotEnd,
                        axis = td.axis != null && td.axis.Length == 3 ? new Vector3(td.axis[0], td.axis[1], td.axis[2]) : Vector3.right
                    });
                }
                a.steps = new List<AnimationStep>();
                foreach (var sd in md.steps ?? new List<StepDto>())
                    a.steps.Add(new AnimationStep { time = sd.time, title = T(sd.title), text = T(sd.text) });
                EditorUtility.SetDirty(a);
                list.Add(a);
                report.animations++;
            }
            return list;
        }
    }
}
