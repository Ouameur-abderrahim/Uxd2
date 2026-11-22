using System.Linq;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.EditorTools;
using Anatomia.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Anatomia.Tests
{
    /// <summary>Exercises the real respiratory prefab: anatomy engine, picking and breathing rig.</summary>
    public class ThoraxModelTests
    {
        GameObject m_Instance;
        AnatomyModel m_Model;

        [SetUp]
        public void SetUp()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AnatomiaSceneBuilder.ThoraxPrefabPath);
            Assert.IsNotNull(prefab, "Thorax prefab missing: run Anatomia ▸ Build ▸ Everything");
            m_Instance = Object.Instantiate(prefab);
            m_Model = m_Instance.GetComponent<AnatomyModel>();
            m_Model.EnsureInit();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Instance != null) Object.DestroyImmediate(m_Instance);
            EventBus<OrganSelectedEvent>.Clear();
        }

        OrganData Organ(string id) => m_Model.Organs.First(o => o.id == id);

        [Test]
        public void Model_IsUpright_LifeSize_AndFacesPlusZ()
        {
            Assert.IsTrue(m_Model.TryGetAllBounds(out var b));
            Assert.That(b.size.y, Is.InRange(0.3f, 0.6f), "thorax height (m)");
            Assert.That(b.size.x, Is.InRange(0.2f, 0.4f), "thorax width (m)");
            Assert.AreEqual(0f, b.min.y, 0.01f, "model base should sit on the origin");
            m_Model.TryGetOrganBounds(Organ("trachea"), out var trachea);
            m_Model.TryGetOrganBounds(Organ("diaphragm"), out var diaphragm);
            m_Model.TryGetOrganBounds(Organ("sternum"), out var sternum);
            m_Model.TryGetOrganBounds(Organ("spine"), out var spine);
            Assert.Greater(trachea.center.y, diaphragm.center.y, "trachea must be above the diaphragm");
            Assert.Greater(sternum.center.z, spine.center.z, "anterior side must face +Z");
        }

        [Test]
        public void LeftLung_IsOnPatientsLeft_WhichIsMinusX()
        {
            m_Model.TryGetOrganBounds(Organ("lung_left"), out var left);
            m_Model.TryGetOrganBounds(Organ("lung_right"), out var right);
            // Unity is left-handed: a patient facing +Z has their right hand on +X, their left on -X.
            // A viewer facing the model therefore sees the left lung on the right of the screen.
            Assert.Less(left.center.x, right.center.x);
        }

        [Test]
        public void Selection_PublishesEvent()
        {
            OrganData received = null;
            EventBus<OrganSelectedEvent>.Subscribe(e => received = e.Organ);
            m_Model.Select(Organ("diaphragm"));
            Assert.AreSame(Organ("diaphragm"), received);
            Assert.AreSame(Organ("diaphragm"), m_Model.Selected);
            m_Model.ClearSelection();
            Assert.IsNull(received);
        }

        [Test]
        public void LayerVisibility_HidesOnlyThatLayer()
        {
            m_Model.SetLayerVisible(AnatomyLayer.Skeleton, false);
            foreach (var p in m_Model.Parts)
                Assert.AreEqual(p.Organ.layer != AnatomyLayer.Skeleton, p.Renderer.enabled, p.name);
            m_Model.ShowAll();
            Assert.IsTrue(m_Model.Parts.All(p => p.Renderer.enabled));
        }

        [Test]
        public void Isolation_ShowsOnlyTheIsolatedOrgan()
        {
            var lung = Organ("lung_right");
            m_Model.Isolate(lung);
            foreach (var p in m_Model.Parts) Assert.AreEqual(p.Organ == lung, p.Renderer.enabled, p.name);
            m_Model.Isolate(null);
            Assert.IsTrue(m_Model.Parts.All(p => p.Renderer.enabled));
        }

        [Test]
        public void Transparency_SwitchesToTransparentQueue_AndBack()
        {
            var ribs = Organ("ribs");
            m_Model.SetGhosted(ribs, true);
            var part = m_Model.Parts.First(p => p.Organ == ribs);
            Assert.AreEqual(OrganShader.TransparentQueue, part.Material.renderQueue);
            Assert.Less(m_Model.EffectiveAlpha(ribs), 0.5f);
            m_Model.SetGhosted(ribs, false);
            Assert.AreEqual(OrganShader.OpaqueQueue, part.Material.renderQueue);

            m_Model.SetLayerOpacity(AnatomyLayer.Lungs, 0.5f);
            Assert.AreEqual(0.5f, m_Model.EffectiveAlpha(Organ("lung_left")), 1e-4f);
        }

        [Test]
        public void Picking_HitsTracheaFromTheFront_AndIgnoresHiddenOrgans()
        {
            m_Model.TryGetOrganBounds(Organ("trachea"), out var t);
            var ray = new Ray(new Vector3(t.center.x, t.max.y - 0.01f, 2f), Vector3.back);
            Assert.IsTrue(m_Model.TryPick(ray, out var part), "ray should hit the model");
            Assert.AreEqual("trachea", part.Organ.id);

            m_Model.SetHidden(Organ("trachea"), true);
            Physics.SyncTransforms();
            Assert.IsTrue(!m_Model.TryPick(ray, out part) || part.Organ.id != "trachea");
        }

        [Test]
        public void Breathing_Inspiration_LowersDiaphragm_ExpandsLungs_LiftsRibs_ThenRestores()
        {
            var sim = m_Instance.GetComponent<BreathingSimulation>();
            var diaphragm = m_Model.Parts.First(p => p.Organ.id == "diaphragm").GetComponent<MeshFilter>();
            var lung = m_Model.Parts.First(p => p.name == "Lung_L_Inferior").GetComponent<MeshFilter>();
            var rib = m_Model.Parts.First(p => p.name == "Rib_R_06").transform;
            var ribMesh = rib.GetComponent<MeshFilter>().sharedMesh;

            float TopY(MeshFilter mf) => mf.sharedMesh.vertices.Max(v => mf.transform.TransformPoint(v).y);
            float MinY(MeshFilter mf) => mf.sharedMesh.vertices.Min(v => mf.transform.TransformPoint(v).y);
            // Farthest vertex from the rib head = anterior end of the rib.
            var far = ribMesh.vertices.OrderByDescending(v => v.sqrMagnitude).First();

            sim.SetDepth(1f);
            sim.Scrub(0f);
            float domeRest = TopY(diaphragm), lungBaseRest = MinY(lung), ribEndRest = rib.TransformPoint(far).y;

            sim.Scrub(sim.InspiratoryFraction - 1e-4f); // end of inspiration (peak)
            Assert.AreEqual(1f, sim.Amount, 1e-3f);
            Assert.AreEqual(BreathingPhase.Inspiration, sim.Phase);
            float domeIn = TopY(diaphragm), lungBaseIn = MinY(lung), ribEndIn = rib.TransformPoint(far).y;
            Assert.Less(domeIn, domeRest - 0.03f, "diaphragm dome should descend several cm in deep breathing");
            Assert.Less(lungBaseIn, lungBaseRest - 0.02f, "lung base should follow the diaphragm");
            Assert.Greater(ribEndIn, ribEndRest + 0.003f, "anterior end of the rib should rise");

            sim.ResetCycle();
            Assert.AreEqual(domeRest, TopY(diaphragm), 1e-4f);
            Assert.AreEqual(ribEndRest, rib.TransformPoint(far).y, 1e-4f);
        }
    }

    /// <summary>Project-wide validation (content, prefab, UXML contracts, localization, scene references).</summary>
    public class ProjectValidationTests
    {
        static void AssertNoIssues(System.Collections.Generic.List<string> issues) =>
            Assert.IsEmpty(issues, string.Join("\n", issues));

        [Test] public void Content_IsCompleteAndBilingual() => AssertNoIssues(AnatomiaValidator.ValidateContent());
        [Test] public void ThoraxPrefab_IsFullyWired() => AssertNoIssues(AnatomiaValidator.ValidatePrefab());
        [Test] public void Uxml_ContainsEveryElementTheScreensQuery() => AssertNoIssues(AnatomiaValidator.ValidateUxml());
        [Test] public void Localization_HasEveryKeyInFrenchAndEnglish() => AssertNoIssues(AnatomiaValidator.ValidateLocalization());
        [Test] public void MainScene_HasNoMissingReferences() => AssertNoIssues(AnatomiaValidator.ValidateScene());
    }
}
