using System.Collections.Generic;
using System.IO;
using System.Linq;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Core;
using Anatomia.EditorTools;
using Anatomia.Simulation;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.HandTracking;
using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace Anatomia.Tests
{
    // ======================================================================= pure logic
    public class AtlasLogicTests
    {
        static OrganData MakeOrgan(string id, string fr, string en, string latin = "", string kw = "")
        {
            var o = ScriptableObject.CreateInstance<OrganData>();
            o.id = id; o.displayName = new LocalizedText(fr, en); o.latinName = latin; o.keywords = kw;
            return o;
        }

        [Test]
        public void Search_IsAccentAndCaseInsensitive_AndRanksNameMatchesFirst()
        {
            var heart = MakeOrgan("heart", "Cœur", "Heart", "Cor");
            var femur = MakeOrgan("femur", "Fémur", "Femur", "Femur", "cuisse");
            var veins = MakeOrgan("veins", "Autres veines", "Other veins", "Venae", "coeur retour");
            var all = new[] { heart, femur, veins };
            Assert.AreEqual("coeur", AnatomySearch.Normalize("Cœur"));
            Assert.AreEqual(femur, AnatomySearch.Search(all, "FEMUR")[0].Organ);
            Assert.AreEqual(femur, AnatomySearch.Search(all, "cuisse")[0].Organ, "keywords are searched");
            var r = AnatomySearch.Search(all, "coeur");
            Assert.AreEqual(heart, r[0].Organ, "an exact name beats a keyword");
            Assert.AreEqual(2, r.Count);
            Assert.IsEmpty(AnatomySearch.Search(all, "   "));
            Assert.IsEmpty(AnatomySearch.Search(all, "xyz"));
            foreach (var o in all) Object.DestroyImmediate(o);
        }

        [Test]
        public void ModeAvailability_DecisionTable()
        {
            // phone with AR
            Assert.IsTrue(ExperienceModeManager.Evaluate(ExperienceMode.MobileAR, true, false, false, true, 0).Available);
            Assert.IsFalse(ExperienceModeManager.Evaluate(ExperienceMode.MobileAR, true, false, false, false, 0).Available);
            Assert.IsFalse(ExperienceModeManager.Evaluate(ExperienceMode.WebcamXR, true, false, false, true, 1).Available, "webcam XR is desktop only");
            Assert.IsFalse(ExperienceModeManager.Evaluate(ExperienceMode.HeadsetVR, true, false, false, true, 0).Available);
            // desktop
            Assert.IsFalse(ExperienceModeManager.Evaluate(ExperienceMode.MobileAR, false, true, false, false, 1).Available, "AR Foundation is never used for desktop webcams");
            Assert.IsTrue(ExperienceModeManager.Evaluate(ExperienceMode.Desktop3D, false, true, false, false, 0).Available);
            Assert.IsTrue(ExperienceModeManager.Evaluate(ExperienceMode.WebcamXR, false, true, false, false, 1).Available);
            Assert.AreEqual("mode.reason.no_webcam", ExperienceModeManager.Evaluate(ExperienceMode.WebcamXR, false, true, false, false, 0).ReasonKey);
            var macVr = ExperienceModeManager.Evaluate(ExperienceMode.HeadsetVR, false, true, false, false, 0);
            Assert.IsTrue(macVr.Available && macVr.SimulationOnly, "macOS: VR only as a labelled simulation");
            var winVr = ExperienceModeManager.Evaluate(ExperienceMode.HeadsetVR, false, true, true, false, 0);
            Assert.IsTrue(winVr.Available && !winVr.SimulationOnly);
        }

        [Test]
        public void AnimationMath_WindowsEnvelopesWavesAndPaths()
        {
            Assert.AreEqual(-1f, AnimationMath.Window(0.6f, 0.15f, 0.35f));
            Assert.AreEqual(0.5f, AnimationMath.Window(0.325f, 0.15f, 0.35f), 1e-4f);
            Assert.AreEqual(0.5f, AnimationMath.Window(0.05f, 0.75f, 0.6f), 1e-4f, "windows wrap around the cycle");
            Assert.AreEqual(1f, AnimationMath.Envelope(0.5f, 0.3f), 1e-4f);
            Assert.AreEqual(0f, AnimationMath.Envelope(-1f, 0.3f));
            Assert.AreEqual(0f, AnimationMath.Envelope(0f, 1f), 1e-4f);
            Assert.AreEqual(1f, AnimationMath.Envelope(0.5f, 1f), 1e-4f, "full-cycle: flex at mid-cycle");
            Assert.Greater(AnimationMath.Wave(0.1f, 0, 5), AnimationMath.Wave(0.1f, 3, 5), "the front is at the first item");
            Assert.Greater(AnimationMath.Wave(0.9f, 4, 5), AnimationMath.Wave(0.9f, 0, 5));
            var path = new[] { Vector3.zero, new Vector3(1, 0, 0), new Vector3(1, 3, 0) };
            Assert.That(Vector3.Distance(AnimationMath.AlongPolyline(path, 0.25f), new Vector3(1, 0, 0)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(AnimationMath.AlongPolyline(path, 1f), new Vector3(1, 3, 0)), Is.LessThan(1e-4f));
            Assert.AreEqual(-1f, AnimationMath.ParticleParam(0f, 2, 3), "later particles enter later");
            Assert.That(AnimationMath.ParticleParam(1f, 0, 3), Is.EqualTo(-1f).Or.InRange(0f, 1f));
        }

        [Test]
        public void ProgressStore_HistoryAnimationsAndOldFileUpgrade()
        {
            var path = Path.Combine(Path.GetTempPath(), "anatomia_test_" + System.Guid.NewGuid() + ".json");
            File.WriteAllText(path, "{\"version\":1,\"language\":\"en\",\"systems\":[{\"systemId\":\"respiratory\",\"organsViewed\":[\"trachea\"]}]}");
            var store = new ProgressStore(path);
            store.Load();
            Assert.AreEqual(2, store.Data.version);
            Assert.IsNotNull(store.Data.history);
            Assert.AreEqual(1, store.GetSystem("respiratory").organsViewed.Count, "v1 progress is kept");
            for (int i = 0; i < ProgressStore.MaxHistory + 10; i++) store.AddHistory("organ", "skeletal", "femur");
            Assert.AreEqual(ProgressStore.MaxHistory, store.Data.history.Count);
            Assert.IsTrue(store.MarkAnimationViewed("heartbeat"));
            Assert.IsFalse(store.MarkAnimationViewed("heartbeat"));
            Assert.IsTrue(store.Save());
            var again = new ProgressStore(path); again.Load();
            Assert.Contains("heartbeat", again.Data.animationsViewed);
            File.Delete(path);
        }

        [Test]
        public void WebcamBackground_KeepsAspectRatio()
        {
            // 16:9 camera on a 9:19.5 phone-like screen, "cover": crop horizontally
            var s = WebcamBackground.ComputeUVScale(16f / 9f, 9f / 19.5f, true, false);
            Assert.AreEqual(1f, s.y, 1e-4f);
            Assert.Less(s.x, 1f);
            // same aspect: identity; mirror flips u
            var m = WebcamBackground.ComputeUVScale(16f / 9f, 16f / 9f, true, true);
            Assert.AreEqual(-1f, m.x, 1e-4f);
            Assert.AreEqual(1f, m.y, 1e-4f);
        }

        [Test]
        public void MacPlist_GetsCameraUsageOnce()
        {
            var plist = "<plist><dict>\n<key>CFBundleName</key><string>A</string>\n</dict></plist>";
            Assert.IsTrue(MacCameraPermissionPostprocess.InsertCameraUsage(ref plist, "Caméra & webcam"));
            StringAssert.Contains("<key>NSCameraUsageDescription</key>", plist);
            StringAssert.Contains("Caméra &amp; webcam", plist);
            Assert.IsFalse(MacCameraPermissionPostprocess.InsertCameraUsage(ref plist, "x"));
        }

        [Test]
        public void ViewPresets_LeftShowsPatientsLeftSide()
        {
            // The preview camera at yaw -90 sits on -X, which is the patient's left side.
            Assert.AreEqual(-90f, PreviewCameraController.PresetAngles(PreviewCameraController.ViewPreset.Left).x);
            Assert.AreEqual(180f, PreviewCameraController.PresetAngles(PreviewCameraController.ViewPreset.Back).x);
            Assert.Greater(PreviewCameraController.PresetAngles(PreviewCameraController.ViewPreset.Top).y, 60f);
        }
    }

    // ======================================================================= hand tracking (logic)
    public class HandGestureTests
    {
        /// <summary>Synthetic hand landmarks (normalized image coords, y down) for basic poses.</summary>
        public static Vector3[] SyntheticHand(string pose)
        {
            var lm = new Vector3[HandJoint.Count];
            var wrist = new Vector2(0.5f, 0.8f);
            lm[0] = wrist;
            float[] fx = { -0.09f, -0.04f, 0f, 0.04f, 0.08f }; // thumb..pinky base x offsets
            for (int f = 0; f < 5; f++)
            {
                var mcp = wrist + new Vector2(fx[f], -0.12f);
                int b = 1 + f * 4;
                bool curled = pose == "fist" || (pose == "pinch" && f <= 1);
                for (int j = 0; j < 4; j++)
                {
                    Vector2 p;
                    if (!curled) p = mcp + new Vector2(fx[f] * 0.3f * j, -0.05f * j);
                    else p = mcp + new Vector2(0f, 0.015f * j); // folded back towards the palm
                    lm[b + j] = p;
                }
            }
            if (pose == "pinch")
            {
                lm[HandJoint.ThumbTip] = new Vector2(0.47f, 0.62f);
                lm[HandJoint.IndexTip] = new Vector2(0.475f, 0.625f);
                lm[HandJoint.ThumbIp] = new Vector2(0.44f, 0.65f);
                lm[HandJoint.IndexPip] = new Vector2(0.47f, 0.66f);
            }
            if (pose == "fist") { lm[HandJoint.ThumbTip] = new Vector2(0.48f, 0.66f); lm[HandJoint.IndexTip] = new Vector2(0.47f, 0.665f); }
            return lm;
        }

        [Test]
        public void Features_DistinguishOpenPinchFist()
        {
            var open = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("open"), 1f);
            var fist = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("fist"), 1f);
            var pinch = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("pinch"), 1f);
            Assert.Greater(open.Extension, 1.45f);
            Assert.GreaterOrEqual(open.ExtendedFingers, 3);
            Assert.Less(fist.Extension, 1.15f);
            Assert.LessOrEqual(fist.ExtendedFingers, 1);
            Assert.Less(pinch.Pinch, 0.28f);
        }

        [Test]
        public void Recognizer_DebouncesHysteresisAndLoss()
        {
            var r = new GestureRecognizer();
            var open = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("open"), 1f);
            var fist = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("fist"), 1f);
            var pinch = HandLandmarkProcessor.ComputeFeatures(SyntheticHand("pinch"), 1f);
            float t = 0f;
            r.Update(open, 0.9f, t);
            for (int i = 0; i < 6; i++) r.Update(open, 0.9f, t += 0.033f);
            Assert.AreEqual(HandGesture.Open, r.State);
            // one-frame flicker to fist is ignored (debounce)
            r.Update(fist, 0.9f, t += 0.033f);
            r.Update(open, 0.9f, t += 0.033f);
            Assert.AreEqual(HandGesture.Open, r.State);
            // sustained fist is accepted
            for (int i = 0; i < 6; i++) r.Update(fist, 0.9f, t += 0.033f);
            Assert.AreEqual(HandGesture.Fist, r.State);
            // hysteresis: a slightly-less-curled hand stays a fist
            var almost = fist; almost.Extension = 1.25f;
            for (int i = 0; i < 6; i++) r.Update(almost, 0.9f, t += 0.033f);
            Assert.AreEqual(HandGesture.Fist, r.State);
            // pinch
            for (int i = 0; i < 8; i++) r.Update(pinch, 0.9f, t += 0.033f);
            Assert.AreEqual(HandGesture.Pinch, r.State);
            // low confidence counts as missing; release after the timeout
            r.Update(pinch, 0.2f, t += 0.1f);
            Assert.AreEqual(HandGesture.Pinch, r.State, "short dropouts are tolerated");
            r.Missing(t += 1f);
            Assert.AreEqual(HandGesture.None, r.State);
            Assert.IsTrue(r.Changed);
        }

        [Test]
        public void Decoder_RoiAndLetterboxMath()
        {
            // crop "up" maps onto wrist → middle MCP
            var wrist = new Vector2(100, 200); var mcp = new Vector2(100, 100);
            var roi = new HandRoi { Center = new Vector2(100, 150), Size = 200, Rotation = BlazeHandDecoder.RotationFrom(wrist, mcp) };
            var top = roi.CropToImage(new Vector2(0.5f, 0f));
            Assert.Less(top.y, 150f, "crop top is towards the fingers");
            var lb = HandImageOps.ComputeLetterbox(640, 480, 192);
            var back = HandImageOps.LetterboxToImage(lb, new Vector2(0.5f, 0.5f));
            Assert.AreEqual(320f, back.x, 0.01f);
            Assert.AreEqual(240f, back.y, 0.01f);
            // decode + NMS: two overlapping boxes merge into one
            var anchors = new[] { new Vector4(0.5f, 0.5f, 1, 1), new Vector4(0.51f, 0.5f, 1, 1), new Vector4(0.1f, 0.1f, 1, 1) };
            var boxes = new float[3 * 18]; var scores = new float[] { 5f, 4f, -5f };
            for (int i = 0; i < 2; i++) { boxes[i * 18 + 2] = 40; boxes[i * 18 + 3] = 40; }
            var dets = BlazeHandDecoder.Decode(boxes, scores, anchors, 0.5f);
            Assert.AreEqual(2, dets.Count);
            Assert.AreEqual(1, BlazeHandDecoder.WeightedNms(dets).Count);
        }
    }

    // ======================================================================= hand tracking on a real image
    public class HandTrackingModelTests
    {
        static HandImage LoadImage(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(path)), "test image unreadable");
            var px = tex.GetPixels32();
            var img = new HandImage(tex.width, tex.height);
            for (int y = 0; y < tex.height; y++) System.Array.Copy(px, (tex.height - 1 - y) * tex.width, img.Pixels, y * tex.width, tex.width);
            Object.DestroyImmediate(tex);
            return img;
        }

        [Test]
        public void BlazeHand_FindsTheHandOnTheReferenceImage()
        {
            var det = AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.HandModelDir + "/hand_detector.onnx");
            var lm = AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.HandModelDir + "/hand_landmarks_detector.onnx");
            var anchors = AssetDatabase.LoadAssetAtPath<TextAsset>(AnatomiaSceneBuilder.HandModelDir + "/blazehand_anchors.csv");
            Assert.IsNotNull(det); Assert.IsNotNull(lm); Assert.IsNotNull(anchors);
            var img = LoadImage("Assets/_Anatomia/Tests/EditMode/TestData/blazehand_test_hand.jpg");
            using (var pipeline = new BlazeHandPipeline(det, lm, anchors.text, BackendType.CPU))
            {
                var palms = pipeline.DetectPalms(img);
                Assert.GreaterOrEqual(palms.Count, 1, "palm detector found nothing");
                var pd = palms[0];
                Debug.Log($"[Anatomia][Test] image {img.Width}x{img.Height} palm score {pd.Score:0.00} center {pd.Center} size {pd.Size}");
                var hands = pipeline.Process(img);
                Assert.GreaterOrEqual(hands.Count, 1, "landmark model rejected the hand");
                var h = hands[0];
                // Reference landmarks are drawn on the image itself (Unity sample output):
                // wrist ≈ (0.46, 0.72), middle fingertip ≈ (0.62, 0.45) in normalized image coordinates.
                Debug.Log($"[Anatomia][Test] hand conf {h.Confidence:0.00} wrist {h.Landmarks[0]} middleTip {h.Landmarks[HandJoint.MiddleTip]} indexTip {h.Landmarks[HandJoint.IndexTip]}");
                Assert.Greater(h.Confidence, 0.5f);
                Assert.Less(Vector2.Distance(h.Landmarks[HandJoint.Wrist], new Vector2(0.46f, 0.72f)), 0.06f, "wrist position");
                Assert.Less(Vector2.Distance(h.Landmarks[HandJoint.MiddleTip], new Vector2(0.618f, 0.453f)), 0.06f, "middle fingertip position");
                var f = HandLandmarkProcessor.ComputeFeatures(h.Landmarks, img.Width / (float)img.Height);
                Assert.GreaterOrEqual(f.ExtendedFingers, 3, "the reference hand is open");
                // tracking: the second frame uses the landmark ROI and keeps the same id
                var again = pipeline.Process(img);
                Assert.AreEqual(1, again.Count(x => x.TrackId == h.TrackId), "hand should be tracked across frames");
            }
        }
    }

    // ======================================================================= atlas prefab
    public class AtlasModelTests
    {
        GameObject m_Instance;
        AnatomyModel m_Model;
        AnatomyAnimationPlayer m_Player;
        AnatomyCatalog m_Catalog;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefabBuilder.AtlasPrefabPath);
            Assert.IsNotNull(prefab, "Atlas prefab missing: run Anatomia ▸ Build ▸ Everything");
            m_Catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(AnatomiaContentSeeder.CatalogPath);
            m_Instance = Object.Instantiate(prefab);
            m_Model = m_Instance.GetComponent<AnatomyModel>();
            m_Player = m_Instance.GetComponent<AnatomyAnimationPlayer>();
            m_Model.EnsureInit();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Player != null) m_Player.Stop();
            if (m_Instance != null) Object.DestroyImmediate(m_Instance);
            EventBus<OrganSelectedEvent>.Clear();
            EventBus<AnatomyStateChangedEvent>.Clear();
        }

        OrganView Part(string organ, string part) => m_Model.Parts.First(p => p.Organ.id == organ && p.PartKey == part);
        Bounds OrganBounds(string id) { m_Model.TryGetOrganBounds(m_Catalog.FindOrgan(id), out var b); return b; }

        [Test]
        public void ChildSafety_RestrictedSystemIsNeverShownSelectedOrListed()
        {
            var prostate = m_Catalog.FindOrgan("prostate");
            var heart = m_Model.Parts.First(p => p.System == AnatomySystemId.Cardiovascular).Organ;
            Assert.IsTrue(m_Model.HasSystem(AnatomySystemId.Reproductive));
            m_Model.SetRestrictedSystems(AnatomySystemId.Reproductive);
            Assert.IsFalse(m_Model.HasSystem(AnatomySystemId.Reproductive), "not offered in the lists");
            Assert.IsFalse(m_Model.IsOrganVisible(prostate));
            m_Model.ShowAll(); m_Model.Isolate(prostate); m_Model.SetForcedVisible(new[] { prostate }); m_Model.SetHint(prostate);
            foreach (var part in m_Model.PartsOf(prostate)) Assert.AreEqual(0f, m_Model.PartAlpha(part), "nothing can reveal it");
            m_Model.Select(prostate);
            Assert.IsNull(m_Model.Selected);
            Assert.IsNull(m_Model.Isolated, "isolating it is ignored (no empty body)");
            Assert.IsTrue(m_Model.IsOrganVisible(heart), "other systems unaffected");
            m_Model.SetRestrictedSystems();
            m_Model.ResetState();
            Assert.IsTrue(m_Model.IsOrganVisible(prostate));
        }

        [Test]
        public void Atlas_IsUpright_LifeSize_AllSystemsPresent()
        {
            Assert.AreEqual(12, m_Model.SystemsPresent.Count);
            Assert.IsTrue(m_Model.TryGetAllBounds(out var b));
            Assert.That(b.size.y, Is.InRange(1.55f, 1.95f), "body height (m)");
            Assert.AreEqual(0f, b.min.y, 0.02f, "feet on the origin");
            Assert.Greater(OrganBounds("skull").center.y, OrganBounds("femur").center.y);
            Assert.Greater(OrganBounds("sternum").center.z, OrganBounds("spine").center.z, "anterior faces +Z");
            // patient's left is -X: the heart's left ventricle is left of the right atrium
            Assert.Less(Part("heart", "LV").WorldBounds.center.x, Part("heart", "RA").WorldBounds.center.x);
            Assert.Greater(OrganBounds("liver").center.x, OrganBounds("spleen").center.x, "liver on the patient's right (+X), spleen on the left");
        }

        [Test]
        public void SystemFilter_ForcedOrgans_AndPicking()
        {
            var femur = m_Catalog.FindOrgan("femur");
            var biceps = m_Catalog.FindOrgan("biceps_brachii");
            m_Model.ShowOnlySystems(AnatomySystemId.Skeletal);
            Assert.IsTrue(m_Model.IsOrganVisible(femur));
            Assert.IsFalse(m_Model.IsOrganVisible(biceps));
            Assert.IsFalse(Part("heart", "LV").Renderer.enabled, "hidden systems are not rendered");
            m_Model.SetForcedVisible(new[] { biceps });
            Assert.IsTrue(m_Model.IsOrganVisible(biceps));
            m_Model.SetSystemOpacity(AnatomySystemId.Skeletal, 0.3f);
            Assert.AreEqual(0.3f, m_Model.PartAlpha(Part("femur", "L")), 1e-4f);
            m_Model.ShowAll();
            Assert.IsTrue(m_Model.IsOrganVisible(m_Catalog.FindOrgan("heart")));
            // pick the skull from the front: ray along -Z at head height
            m_Model.ShowOnlySystems(AnatomySystemId.Skeletal);
            Physics.SyncTransforms();
            var skull = OrganBounds("skull");
            Assert.IsTrue(m_Model.TryPick(new Ray(skull.center + Vector3.forward * 2f, Vector3.back), out var hit));
            Assert.AreEqual("skull", hit.Organ.id);
        }

        [Test]
        public void ExplodedView_MovesPartsAndRestores()
        {
            var p = Part("femur", "L");
            var rest = p.transform.position;
            m_Model.SetExplode(1f);
            Assert.Greater(Vector3.Distance(rest, p.transform.position), 0.02f);
            m_Model.SetExplode(0f);
            Assert.Less(Vector3.Distance(rest, p.transform.position), 1e-4f);
        }

        [Test]
        public void Animations_PlayModifyAndRestoreTheModel()
        {
            Assert.AreEqual(8, m_Catalog.animations.Count);
            var lv = Part("heart", "LV");
            var lvScale = lv.transform.localScale;
            m_Player.Play(m_Catalog.FindAnimation("heartbeat"));
            m_Player.Scrub(0.32f); // middle of ventricular systole
            Assert.Less(lv.transform.localScale.x, lvScale.x, "ventricles contract");
            Assert.AreEqual(1, m_Player.StepIndex, "timeline step 'ventricular systole'");
            m_Player.Stop();
            Assert.AreEqual(lvScale, lv.transform.localScale);

            var radius = Part("radius", "L");
            var rp = radius.transform.position;
            m_Player.Play(m_Catalog.FindAnimation("joint_movement"));
            m_Player.Scrub(0.5f); // full flexion
            Assert.Greater(radius.transform.position.z - rp.z, 0.05f, "elbow flexion brings the forearm forward (+Z)");
            var tibia = Part("tibia", "R");
            m_Player.Stop();
            Assert.Less(Vector3.Distance(rp, radius.transform.position), 1e-4f);

            m_Player.Play(m_Catalog.FindAnimation("digestion"));
            int particles = m_Instance.GetComponentsInChildren<Transform>(true).Count(t => t.name == "AnimParticle");
            Assert.AreEqual(1, particles);
            m_Player.Stop();
            Assert.AreEqual(0, m_Instance.GetComponentsInChildren<Transform>(true).Count(t => t.name == "AnimParticle"));
            Assert.IsNotNull(tibia);
        }

        [Test]
        public void AtlasBreathing_LowersTheDiaphragm()
        {
            var sim = m_Instance.GetComponent<BreathingSimulation>();
            Assert.IsNotNull(sim);
            sim.EnsureInit();
            var mf = Part("diaphragm", "C").GetComponent<MeshFilter>();
            float Top() => mf.sharedMesh.vertices.Max(v => mf.transform.TransformPoint(v).y);
            float rest = Top();
            sim.SetDepth(1f);
            sim.Scrub(sim.InspiratoryFraction - 1e-4f);
            Assert.Less(Top(), rest - 0.03f, "diaphragm dome descends on deep inspiration");
            sim.ResetCycle();
        }
    }

    // ======================================================================= project
    public class AtlasProjectTests
    {
        [Test]
        public void Atlas_ContentManifestAndAnimationTargets_AreConsistent()
        {
            var issues = AnatomiaValidator.ValidateAtlas();
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }

        [Test]
        public void Content_TwelveSystems_WithToursQuizzesAndAnimations()
        {
            var issues = AnatomiaValidator.ValidateContent();
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }

        [Test]
        public void VRScene_IsWired()
        {
            var issues = AnatomiaValidator.ValidateVRScene();
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }

        [Test]
        public void ContentJson_IsSeparatedFromCode_AndParses()
        {
            var systems = AtlasContentImporter.ReadSystems();
            Assert.AreEqual(12, systems.Count);
            Assert.IsTrue(systems.All(s => s.organs != null && s.organs.Count > 0));
            var anims = AtlasContentImporter.ReadAnimations();
            Assert.AreEqual(8, anims.modules.Count);
        }
    }
}
