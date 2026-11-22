using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.EditorTools;
using Anatomia.VR;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Anatomia.Tests
{
    public class VRExperienceTests
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void Wrap_PreservesParagraphsAndBoundsLongWords()
        {
            Assert.AreEqual("Un cœur\n\nqui bat", VRExperienceManager.Wrap("Un cœur\n\nqui bat", 8));
            string wrapped = VRExperienceManager.Wrap("Cardiovasculaire\r\nUn cœur qui bat", 6);
            Assert.IsTrue(wrapped.Split('\n').All(line => line.Length <= 6));
            Assert.AreEqual("CardiovasculaireUncœurquibat", wrapped.Replace("\n", "").Replace(" ", ""));
            Assert.AreEqual("", VRExperienceManager.Wrap(null, 0));
            Assert.AreEqual("a\nb", VRExperienceManager.Wrap("ab", 0));
        }

        [Test]
        public void HologramHand_BuildsAHandSizedVolume()
        {
            // a flat open right hand, palm facing +Z, wrist at the origin (metres)
            var joints = new Vector3[Anatomia.WebcamXR.HandTracking.HandJoint.Count];
            float[] fx = { -0.045f, -0.02f, 0f, 0.02f, 0.038f };
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 4; j++)
                    joints[1 + f * 4 + j] = new Vector3(fx[f] * (1f + j * 0.15f), (f == 0 ? 0.025f : 0.085f) + j * 0.028f, 0f);
            var hand = new VRGhostHandMesh();
            try
            {
                hand.Build(joints, Matrix4x4.identity);
                Assert.Greater(hand.Mesh.vertexCount, 500);
                Assert.AreEqual(hand.Mesh.vertexCount, hand.Mesh.normals.Length);
                var size = hand.Mesh.bounds.size;
                Assert.That(size.y, Is.InRange(0.15f, 0.25f), "wrist stub to fingertips");
                Assert.That(size.x, Is.InRange(0.08f, 0.16f));
                Assert.That(size.z, Is.InRange(0.015f, 0.05f), "a volume, not a flat skeleton");
            }
            finally { Object.DestroyImmediate(hand.Mesh); }
        }

        [Test]
        public void MissingController_DoesNotProducePressOrGripEdges()
        {
            var method = typeof(VRInputController).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Static);
            var args = new object[] { null, 1f, 1f, Vector2.one, false, false, false };
            var state = (VRHandState)method.Invoke(null, args);
            Assert.IsFalse(state.Tracked);
            Assert.IsFalse(state.TriggerDown);
            Assert.IsFalse(state.GripDown);
        }

        [Test]
        public void Button_TwoHandHoverAndDisabledPressAreIndependent()
        {
            var parent = new GameObject("Button test");
            var material = new Material(Shader.Find("Anatomia/UnlitTransparent"));
            try
            {
                int presses = 0;
                var button = VRButton.Create(parent.transform, "Système cardiovasculaire", Vector3.zero, new Vector2(.50f, .096f),
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), material, () => presses++);
                var collider = button.GetComponent<BoxCollider>();
                Assert.GreaterOrEqual(collider.size.y, .085f);
                Assert.AreEqual(5, button.gameObject.layer);
                button.SetHover(true, 0); button.SetHover(true, 1); button.SetHover(false, 0);
                var properties = new MaterialPropertyBlock();
                button.GetComponent<MeshRenderer>().GetPropertyBlock(properties);
                var hovered = properties.GetColor("_BaseColor");
                button.SetHover(false, 1);
                button.GetComponent<MeshRenderer>().GetPropertyBlock(properties);
                Assert.AreNotEqual(hovered, properties.GetColor("_BaseColor"), "The second hand must retain hover after the first leaves.");
                button.Press(); Assert.AreEqual(1, presses);
                button.SetInteractable(false); button.Press();
                Assert.AreEqual(1, presses); Assert.IsFalse(collider.enabled);
                button.SetInteractable(true); button.Press(); Assert.AreEqual(2, presses);
                Assert.LessOrEqual(button.GetComponentInChildren<TextMesh>().GetComponent<Renderer>().bounds.size.x, .48f);
            }
            finally { Object.DestroyImmediate(parent); Object.DestroyImmediate(material); }
        }

        [Test]
        public void AtlasBindingsAndAllNewTranslationsAreValid()
        {
            Assert.IsEmpty(AnatomiaValidator.ValidateUxml());
            Assert.IsEmpty(AnatomiaValidator.ValidateLocalization());
        }

        static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, Private).GetValue(obj);
        static void Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Private).Invoke(obj, args);

        [Test]
        public void WorldMenu_PagesSelectsInternalOrgansAndStaysStillWhenLookingAround()
        {
            var previous = SceneManager.GetActiveScene();
            Scene scene = default;
            try
            {
                scene = EditorSceneManager.OpenPreviewScene(VRSceneBuilder.VRScenePath);
                var manager = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<VRExperienceManager>(true)).Single();
                // Start only the synchronous interface setup; do not initialize an XR runtime.
                var start = (IEnumerator)typeof(VRExperienceManager).GetMethod("Start", Private).Invoke(manager, null);
                Assert.IsTrue(start.MoveNext());
                var menu = Field<Transform>(manager, "m_MenuRoot");
                var head = Field<Camera>(manager, "m_Head");
                var model = Field<AnatomyModel>(manager, "m_Model");
                var rows = Field<Transform>(manager, "m_MenuContent");
                Assert.AreEqual(8, rows.childCount, "Four systems, each with a separate visibility target.");
                Assert.IsFalse(Field<VRButton>(manager, "m_Previous").Interactable);
                Field<VRButton>(manager, "m_Next").Press();
                Assert.IsTrue(Field<VRButton>(manager, "m_Previous").Interactable);
                Field<VRButton>(manager, "m_Previous").Press();
                var before = menu.position;
                head.transform.Rotate(0, 60, 0);
                Call(manager, "UpdateMenus");
                Assert.AreEqual(before, menu.position, "Looking away must not move an aiming target.");
                manager.RecenterWorkspace();
                Assert.Greater(Vector3.Distance(before, menu.position), .5f);
                head.transform.rotation = Quaternion.identity;
                manager.RecenterWorkspace();
                var heart = model.Organs.First(o => o.id == "heart");
                Call(manager, "SelectFromMenu", heart);
                Assert.AreSame(heart, model.Selected);
                Assert.AreSame(heart, model.Isolated);
                Assert.IsTrue(model.IsOrganVisible(heart));
                Assert.IsTrue(Field<VRButton>(manager, "m_IsolateButton").Interactable);
                Field<VRButton>(manager, "m_IsolateButton").Press();
                Assert.IsNull(model.Isolated);
                Call(manager, "SetInfoText", string.Join("\n", Enumerable.Repeat("Découvrir le corps humain", 25)));
                Assert.IsTrue(Field<VRButton>(manager, "m_InfoNext").Interactable);
                Field<VRButton>(manager, "m_InfoNext").Press();
                Assert.IsTrue(Field<VRButton>(manager, "m_InfoPrevious").Interactable);
                Call(manager, "ResetModel");
                Assert.IsFalse(Field<VRButton>(manager, "m_HideButton").Interactable);
                Assert.IsNull(model.Selected);

                // Guided tour → quiz on the right-hand card, then back to free exploration.
                var lesson = Field<Transform>(manager, "m_LessonRoot");
                Assert.IsNotNull(lesson);
                Field<VRButton>(manager, "m_TourButton").Press();
                Assert.IsTrue(lesson.gameObject.activeSelf, "the tour takes the info card");
                Assert.IsFalse(Field<VRButton>(manager, "m_IsolateButton").gameObject.activeInHierarchy);
                var tour = Field<Anatomia.Education.GuidedTour>(manager, "m_Tour");
                Assert.Greater(tour.Count, 0);
                manager.RecenterWorkspace();
                Render(head, scene, "Logs/vr-ux/world-tour.png");
                if (tour.Count > 1)
                {
                    Field<VRButton>(manager, "m_LessonNext").Press();
                    Assert.AreEqual(1, tour.Index);
                    Field<VRButton>(manager, "m_LessonPrev").Press();
                    Assert.AreEqual(0, tour.Index);
                }
                Call(manager, "StartQuiz"); // what the last "Next" of the tour does (without saving progress)
                var quiz = Field<Anatomia.Education.QuizSession>(manager, "m_Quiz");
                Assert.Greater(quiz.Count, 0);
                var question = quiz.Current;
                if (question.type == Anatomia.Education.QuestionType.MultipleChoice)
                {
                    Assert.IsTrue(Field<VRButton[]>(manager, "m_LessonOptions")[0].gameObject.activeSelf);
                    Field<VRButton[]>(manager, "m_LessonOptions")[question.correctIndex].Press();
                }
                else Call(manager, "OnOrganSelected", question.targetOrgan, null);
                Assert.IsTrue(quiz.CurrentAnswered);
                Assert.AreEqual(1, quiz.Score);
                Assert.IsTrue(Field<VRButton>(manager, "m_LessonNext").gameObject.activeSelf);
                manager.RecenterWorkspace();
                Render(head, scene, "Logs/vr-ux/world-lesson.png");
                Field<VRButton>(manager, "m_LessonStop").Press();
                Assert.IsFalse(lesson.gameObject.activeSelf);
                Assert.IsTrue(Field<VRButton>(manager, "m_IsolateButton").gameObject.activeInHierarchy, "info card restored");

                // Hologram hands in front of the user (two open hands, as the webcam would give them).
                var handsComponent = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<VRWebcamHands>(true)).Single();
                var handMaterial = Field<Material>(handsComponent, "m_HandMaterial");
                Assert.IsNotNull(handMaterial);
                Assert.AreEqual("Anatomia/GhostHand", handMaterial.shader.name);
                var shown = new System.Collections.Generic.List<GameObject>();
                for (int side = -1; side <= 1; side += 2)
                {
                    var joints = new Vector3[Anatomia.WebcamXR.HandTracking.HandJoint.Count];
                    var cam = head.transform;
                    var wrist = cam.position + cam.forward * 0.45f + cam.right * (0.17f * side) + cam.up * -0.25f;
                    float[] fx = { -0.045f, -0.02f, 0f, 0.02f, 0.038f };
                    joints[0] = wrist;
                    for (int f = 0; f < 5; f++)
                        for (int j = 0; j < 4; j++)
                        {
                            float spread = fx[f] * (1f + j * 0.18f) * -side;
                            float along = (f == 0 ? 0.03f : 0.085f) + j * 0.027f;
                            joints[1 + f * 4 + j] = wrist + cam.right * (spread + (f == 0 ? -0.02f * side : 0f)) + cam.up * along + cam.forward * (along * 0.5f - (j == 3 && f == 1 ? 0.02f : 0f));
                        }
                    var mesh = new VRGhostHandMesh();
                    mesh.Build(joints, Matrix4x4.identity);
                    var go = new GameObject("Test hologram hand");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh.Mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = handMaterial;
                    shown.Add(go);
                }
                Render(head, scene, "Logs/vr-ux/world-hands.png");
                foreach (var go in shown) { Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(go); }

                // Render actual scene geometry, menu labels and materials for visual review.
                // A preview scene does not change the user's open scene or start cameras/XR.
                Render(head, scene, "Logs/vr-ux/world-menu.png");
            }
            finally
            {
                if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        static void Render(Camera head, Scene scene, string path)
        {
            head.scene = scene;
            head.aspect = 1.6f;
            head.fieldOfView = 82f;
            var texture = new RenderTexture(1600, 1000, 24);
            var previousRT = RenderTexture.active;
            try
            {
                head.targetTexture = texture;
                head.Render();
                RenderTexture.active = texture;
                var png = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
                png.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0); png.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, png.EncodeToPNG());
                Object.DestroyImmediate(png);
            }
            finally { head.targetTexture = null; RenderTexture.active = previousRT; texture.Release(); Object.DestroyImmediate(texture); }
        }
    }
}
