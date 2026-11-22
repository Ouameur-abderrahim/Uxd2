using System.IO;
using Anatomia.Anatomy;
using Anatomia.EditorTools;
using Anatomia.WebcamXR;
using Anatomia.WebcamXR.BodyTracking;
using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace Anatomia.Tests
{
    public class BodyTrackingTests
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
        public void BlazePose_FindsAndTracksThePersonOnTheReferenceImage()
        {
            var det = AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.BodyModelDir + "/pose_detection.onnx");
            var lm = AssetDatabase.LoadAssetAtPath<ModelAsset>(AnatomiaSceneBuilder.BodyModelDir + "/pose_landmarks_detector_full.onnx");
            var anchors = AssetDatabase.LoadAssetAtPath<TextAsset>(AnatomiaSceneBuilder.BodyModelDir + "/blazepose_anchors.csv");
            Assert.IsNotNull(det); Assert.IsNotNull(lm); Assert.IsNotNull(anchors);
            Assert.AreEqual(BlazePoseDecoder.AnchorCount, BlazePoseDecoder.ParseAnchors(anchors.text).Length);
            // Upside-down yoga pose (Unity sample image): a hard case for orientation handling.
            var img = LoadImage("Assets/_Anatomia/Tests/EditMode/TestData/blazepose_test_pose.jpg");
            using (var pipeline = new BlazePosePipeline(det, lm, anchors.text, BackendType.CPU))
            {
                var pose = pipeline.Process(img);
                Assert.IsNotNull(pose, "no person found");
                Debug.Log($"[Anatomia][Test] pose conf {pose.Confidence:0.00} nose {pose.Landmarks[0]} Lsh {pose.Landmarks[PoseJoint.LeftShoulder]} Lhip {pose.Landmarks[PoseJoint.LeftHip]}");
                // Reference values measured with onnxruntime on the same models (normalized image coordinates).
                Assert.Less(Vector2.Distance(pose.Landmarks[PoseJoint.Nose], new Vector2(0.483f, 0.801f)), 0.04f, "nose");
                Assert.Less(Vector2.Distance(pose.Landmarks[PoseJoint.LeftShoulder], new Vector2(0.517f, 0.706f)), 0.04f, "left shoulder");
                Assert.Less(Vector2.Distance(pose.Landmarks[PoseJoint.LeftHip], new Vector2(0.588f, 0.544f)), 0.04f, "left hip");
                Assert.Greater(pose.Visibility[PoseJoint.LeftHip], 0.5f);
                // metric world landmarks are hip-centred
                Assert.Less(((pose.World[PoseJoint.LeftHip] + pose.World[PoseJoint.RightHip]) * 0.5f).magnitude, 0.05f);
                Assert.IsTrue(pipeline.IsTracking);
                var again = pipeline.Process(img);
                Assert.IsNotNull(again, "tracking from the alignment points lost the person");
                Assert.Less(Vector2.Distance(again.Landmarks[PoseJoint.LeftShoulder], pose.Landmarks[PoseJoint.LeftShoulder]), 0.03f);
            }
        }

        static BodyCalibration Calibration() => new BodyCalibration
        {
            // patient's left is −X
            LeftShoulder = new Vector3(-0.18f, 1.45f, 0f), RightShoulder = new Vector3(0.18f, 1.45f, 0f),
            LeftHip = new Vector3(-0.09f, 0.95f, 0f), RightHip = new Vector3(0.09f, 0.95f, 0f), HasHips = true
        };

        static Vector3 Map(BodyFit fit, Vector3 local) => Matrix4x4.TRS(fit.Position, fit.Rotation, fit.Scale).MultiplyPoint3x4(local);

        [TestCase(false)]
        [TestCase(true)]
        public void Fit_LaysTheSkeletonOnTheMeasuredJoints(bool mirrored)
        {
            float side = mirrored ? -1f : 1f; // unmirrored camera: the person's left shoulder appears on the right
            var m = new BodyMeasure
            {
                LeftShoulder = new Vector3(0.18f * side, 0.1f, 2f), RightShoulder = new Vector3(-0.18f * side, 0.1f, 2f),
                LeftHip = new Vector3(0.09f * side, -0.4f, 2f), RightHip = new Vector3(-0.09f * side, -0.4f, 2f), HasHips = true
            };
            var cal = Calibration();
            Assert.IsTrue(BodyFitMath.TryFit(cal, m, mirrored, out var fit));
            Assert.AreEqual(1f, fit.UniformScale, 1e-3f);
            Assert.Less(Vector3.Distance(Map(fit, cal.LeftShoulder), m.LeftShoulder), 1e-3f);
            Assert.Less(Vector3.Distance(Map(fit, cal.RightHip), m.RightHip), 1e-3f);
            // the anterior side faces the camera, upright
            var anterior = Matrix4x4.TRS(Vector3.zero, fit.Rotation, fit.Scale).MultiplyVector(Vector3.forward);
            Assert.Less(anterior.z, -0.99f);
            Assert.Greater((fit.Rotation * Vector3.up).y, 0.99f);
            Assert.AreEqual(mirrored, fit.Scale.x < 0f);
        }

        [Test]
        public void Fit_FollowsATurnedTiltedSmallerPersonWithoutHips()
        {
            var cal = Calibration();
            var rot = Quaternion.Euler(0f, 0f, 15f) * Quaternion.Euler(0f, 30f, 0f);
            // build the measured shoulders from a known pose: person half size, turned 30° and tilted 15°
            var truth = new BodyFit { Position = new Vector3(0.2f, -0.6f, 1.5f), Rotation = rot * Quaternion.LookRotation(Vector3.back, Vector3.up), Scale = Vector3.one * 0.5f };
            var m = new BodyMeasure { LeftShoulder = Map(truth, cal.LeftShoulder), RightShoulder = Map(truth, cal.RightShoulder), HasHips = false };
            Assert.IsTrue(BodyFitMath.TryFit(cal, m, false, out var fit));
            Assert.AreEqual(0.5f, fit.UniformScale, 1e-3f);
            Assert.Less(Vector3.Distance(Map(fit, cal.LeftShoulder), m.LeftShoulder), 1e-3f);
            Assert.Less(Vector3.Distance(Map(fit, cal.RightShoulder), m.RightShoulder), 1e-3f);
            Assert.Greater(Vector3.Dot(fit.Rotation * Vector3.up, truth.Rotation * Vector3.up), 0.95f, "upright direction follows the shoulder tilt");
        }

        [TestCase(80f)]
        [TestCase(-80f)]
        [TestCase(180f)]
        public void Fit_TurnsWithThePersonSidewaysOrBackWithoutHips(float yaw)
        {
            // the person turns on the spot: the anatomy must turn with them, upright and at the same size
            var cal = Calibration();
            var truth = new BodyFit { Position = new Vector3(0f, -1.2f, 1.6f), Rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.LookRotation(Vector3.back, Vector3.up), Scale = Vector3.one };
            var m = new BodyMeasure { LeftShoulder = Map(truth, cal.LeftShoulder), RightShoulder = Map(truth, cal.RightShoulder), HasHips = false, Up = Vector3.up };
            Assert.IsTrue(BodyFitMath.TryFit(cal, m, false, out var fit));
            Assert.AreEqual(1f, fit.UniformScale, 1e-3f);
            Assert.Greater((fit.Rotation * Vector3.up).y, 0.99f, "stays upright side-on");
            Assert.Greater(Vector3.Dot(fit.Rotation * Vector3.forward, truth.Rotation * Vector3.forward), 0.99f, "faces where the person faces");
            Assert.Less(Vector3.Distance(Map(fit, cal.LeftShoulder), m.LeftShoulder), 1e-3f);
        }

        [Test]
        public void Depth_FromShoulderWidth()
        {
            var l = new Vector3(0.1f, 0f, 1f); var r = new Vector3(-0.1f, 0f, 1f);
            Assert.AreEqual(2f, BodyFitMath.EstimateDepth(l, r, 0.4f), 1e-4f);
        }

        [Test]
        public void Calibration_UsesTheAtlasSkeleton()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AtlasPrefabBuilder.AtlasPrefabPath);
            var anchor = new GameObject("anchor");
            try
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor.transform);
                var model = go.GetComponent<AnatomyModel>();
                model.EnsureInit();
                anchor.transform.localScale = new Vector3(-0.4f, 0.4f, 0.4f); // calibration ignores the anchor's scale and mirroring
                Assert.IsTrue(BodyFitMath.TryCalibrate(model, anchor.transform, out var cal));
                Debug.Log($"[Anatomia][Test] atlas shoulders L {cal.LeftShoulder} R {cal.RightShoulder} hips L {cal.LeftHip} R {cal.RightHip}");
                Assert.IsTrue(cal.HasHips);
                Assert.Less(cal.LeftShoulder.x, 0f, "patient's left is −X");
                Assert.That(cal.ShoulderWidth, Is.InRange(0.22f, 0.5f));
                Assert.That(cal.TorsoLength, Is.InRange(0.35f, 0.7f));
                Assert.Greater(cal.MidShoulder.y, cal.MidHip.y);
            }
            finally { Object.DestroyImmediate(anchor); }
        }
    }
}
