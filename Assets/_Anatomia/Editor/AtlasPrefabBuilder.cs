using System.Collections.Generic;
using System.IO;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Builds the full-body atlas prefab from the 12 per-system FBX files exported by
    /// Tools/Blender/export_atlas.py. Mesh names follow "organId__partKey"; the organ id maps to
    /// an OrganData of the catalog, the FBX file gives the system. The respiratory structures and
    /// ribs get the same breathing rig as the thorax module.
    /// </summary>
    public static class AtlasPrefabBuilder
    {
        public const string AtlasDir = AnatomiaSceneBuilder.Root + "/Art/Models/Atlas";
        public const string ManifestPath = AtlasDir + "/atlas_manifest.json";
        public const string AtlasPrefabPath = AnatomiaSceneBuilder.Root + "/Prefabs/Body_Atlas.prefab";
        public const string ParticleMaterialPath = AnatomiaSceneBuilder.Root + "/Art/Materials/M_AnimParticle.mat";

        public static string FbxPath(AnatomySystemId id) => $"{AtlasDir}/Atlas_{id}.fbx";

        /// <summary>Systems whose meshes must stay CPU-readable (breathing deformation / rib axis estimation).</summary>
        static bool NeedsReadable(AnatomySystemId id) => id == AnatomySystemId.Respiratory || id == AnatomySystemId.Skeletal;

        public static void ConfigureImporters()
        {
            foreach (var id in AnatomySystems.All)
            {
                var path = FbxPath(id);
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) { Debug.LogWarning("[Anatomia] Atlas model missing: " + path); continue; }
                bool readable = NeedsReadable(id);
                bool changed = imp.isReadable != readable || imp.materialImportMode != ModelImporterMaterialImportMode.None
                               || imp.importAnimation || imp.importBlendShapes || imp.meshCompression != ModelImporterMeshCompression.Low
                               || imp.indexFormat != ModelImporterIndexFormat.Auto;
                imp.isReadable = readable;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importBlendShapes = false;
                imp.addCollider = false;
                imp.meshCompression = ModelImporterMeshCompression.Low;
                imp.indexFormat = ModelImporterIndexFormat.Auto;
                imp.importNormals = ModelImporterNormals.Import;
                imp.globalScale = 1f;
                imp.useFileScale = true;
                if (changed) imp.SaveAndReimport();
            }
        }

        public static Material GetParticleMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Anatomia/UnlitTransparent"));
                AssetDatabase.CreateAsset(m, ParticleMaterialPath);
            }
            m.SetColor("_BaseColor", new Color(1f, 0.3f, 0.3f, 0.95f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ part names
        static string Ordinal(int n, bool fr) => fr ? (n == 1 ? "1re" : n + "e") : n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");

        public static LocalizedText PartName(string organId, string part)
        {
            switch (part)
            {
                case "C": return default;
                case "L": return new LocalizedText("Côté gauche", "Left side");
                case "R": return new LocalizedText("Côté droit", "Right side");
                case "superior": return new LocalizedText("Lobe supérieur", "Superior lobe");
                case "middle": return new LocalizedText("Lobe moyen", "Middle lobe");
                case "inferior": return new LocalizedText("Lobe inférieur", "Inferior lobe");
                case "cervical": return new LocalizedText("Vertèbres cervicales", "Cervical vertebrae");
                case "thoracic": return new LocalizedText("Vertèbres thoraciques", "Thoracic vertebrae");
                case "lumbar": return new LocalizedText("Vertèbres lombaires", "Lumbar vertebrae");
                case "RA": return new LocalizedText("Atrium droit", "Right atrium");
                case "RV": return new LocalizedText("Ventricule droit", "Right ventricle");
                case "LA": return new LocalizedText("Atrium gauche", "Left atrium");
                case "LV": return new LocalizedText("Ventricule gauche", "Left ventricle");
            }
            if (part.Length == 3 && (part[0] == 'L' || part[0] == 'R') && int.TryParse(part.Substring(1), out int n))
            {
                bool left = part[0] == 'L';
                if (organId == "costal_cartilage")
                    return new LocalizedText($"Cartilage de la {Ordinal(n, true)} côte {(left ? "gauche" : "droite")}", $"Cartilage of the {(left ? "left" : "right")} {Ordinal(n, false)} rib");
                return new LocalizedText($"{Ordinal(n, true)} côte {(left ? "gauche" : "droite")}", $"{(left ? "Left" : "Right")} {Ordinal(n, false)} rib");
            }
            return new LocalizedText(part, part);
        }

        static bool IsAnchor(string organId, string part, HashSet<string> anchored)
        {
            if (organId == "lung_right") return part == "middle";
            if (organId == "lung_left") return part == "superior";
            if (organId == "ribs") return part == "L08";
            if (organId == "costal_cartilage") return part == "R07";
            if (organId == "heart") return part == "LV";
            if (organId == "spine") return part == "thoracic";
            if (anchored.Contains(organId)) return false;
            if (part == "C" || part == "L") { anchored.Add(organId); return true; }
            return false;
        }

        static Vector3 SnapToAxis(Vector3 v)
        {
            Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            Vector3 best = Vector3.up; float bestDot = float.MinValue;
            foreach (var a in axes) { float d = Vector3.Dot(v.normalized, a); if (d > bestDot) { bestDot = d; best = a; } }
            return best;
        }

        // ------------------------------------------------------------------ prefab
        public static GameObject Build(AnatomyCatalog catalog)
        {
            var organMat = AssetDatabase.LoadAssetAtPath<Material>(AnatomiaSceneBuilder.OrganMaterialPath);
            var organs = new Dictionary<string, OrganData>();
            foreach (var o in catalog.AllOrgans()) organs[o.id] = o;

            var root = new GameObject("Body_Atlas");
            var geometry = new GameObject("Geometry");
            geometry.transform.SetParent(root.transform, false);

            var byName = new Dictionary<string, MeshRenderer>();
            var systemOf = new Dictionary<MeshRenderer, AnatomySystemId>();
            foreach (var id in AnatomySystems.All)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath(id));
                if (asset == null) { Debug.LogWarning("[Anatomia] Atlas FBX missing for " + id); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = id.ToString();
                go.transform.SetParent(geometry.transform, false);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.name = AnatomiaSceneBuilder.CleanName(r.name);
                    byName[r.name] = r;
                    systemOf[r] = id;
                }
            }
            foreach (var req in new[] { "skull__C", "sternum__C", "spine__thoracic", "foot_bones__L" })
                if (!byName.ContainsKey(req)) throw new System.Exception($"Atlas is missing mesh '{req}'. Re-run Tools/Blender/export_atlas.py.");

            // Orientation: upright (+Y), anterior towards +Z, feet on y = 0 (same convention as the thorax).
            Vector3 C(string n) => byName[n].bounds.center;
            var up = SnapToAxis(C("skull__C") - C("foot_bones__L"));
            var ant = SnapToAxis(Vector3.ProjectOnPlane(C("sternum__C") - C("spine__thoracic"), up));
            geometry.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(ant, up)) * geometry.transform.rotation;
            var bounds = new Bounds(C("sternum__C"), Vector3.zero);
            foreach (var r in byName.Values) bounds.Encapsulate(r.bounds);
            geometry.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            var views = new List<OrganView>();
            var deformers = new List<BreathingDeformer>();
            var unmapped = new List<string>();
            var anchored = new HashSet<string>();
            var names = new List<string>(byName.Keys);
            names.Sort(System.StringComparer.Ordinal);
            foreach (var meshName in names)
            {
                var r = byName[meshName];
                int sep = meshName.IndexOf("__", System.StringComparison.Ordinal);
                if (sep <= 0) { unmapped.Add(meshName); continue; }
                string organId = meshName.Substring(0, sep), part = meshName.Substring(sep + 2);
                if (!organs.TryGetValue(organId, out var organ)) { unmapped.Add(meshName); continue; }
                r.sharedMaterial = organMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var mf = r.GetComponent<MeshFilter>();
                var col = r.gameObject.AddComponent<MeshCollider>();
                col.sharedMesh = mf.sharedMesh;
                var view = r.gameObject.AddComponent<OrganView>();
                view.Configure(organ, r, col, PartName(organId, part), IsAnchor(organId, part, anchored));
                view.SetAtlasInfo(systemOf[r], part);
                views.Add(view);

                if (organId == "lung_left" || organId == "lung_right")
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Lung, organId == "lung_left" ? BodySide.Left : BodySide.Right);
                    deformers.Add(d);
                }
                else if (organId == "diaphragm")
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Diaphragm, BodySide.Center);
                    deformers.Add(d);
                }
                else if (organId == "bronchi")
                {
                    var d = r.gameObject.AddComponent<BreathingDeformer>();
                    d.Configure(DeformMode.Airway, BodySide.Center);
                    deformers.Add(d);
                }
            }
            if (unmapped.Count > 0) Debug.LogWarning("[Anatomia] Atlas meshes without organ content: " + string.Join(", ", unmapped));

            // Breathing rig (same components as the thorax module).
            var ribs = new List<RibEntry>();
            for (int i = 1; i <= 12; i++)
                foreach (var side in new[] { 'L', 'R' })
                {
                    byName.TryGetValue($"ribs__{side}{i:00}", out var rib);
                    byName.TryGetValue($"costal_cartilage__{side}{i:00}", out var cart);
                    if (rib == null) continue;
                    ribs.Add(new RibEntry { index = i, side = side == 'L' ? BodySide.Left : BodySide.Right, rib = rib.transform, cartilage = cart != null ? cart.transform : null });
                }
            BreathingSimulation breathing = null;
            if (ribs.Count == 24 && deformers.Count > 0)
            {
                var ribCage = root.AddComponent<RibCageMotion>();
                ribCage.Configure(ribs, byName["sternum__C"].transform);
                breathing = root.AddComponent<BreathingSimulation>();
                breathing.Configure(root.transform, byName["spine__thoracic"].GetComponent<MeshFilter>(), byName["sternum__C"].GetComponent<MeshFilter>(), deformers, ribCage);
            }
            else Debug.LogWarning($"[Anatomia] Atlas breathing rig incomplete ({ribs.Count} ribs, {deformers.Count} deformers).");

            var model = root.AddComponent<AnatomyModel>();
            model.Configure(null, organMat, views);
            var player = root.AddComponent<AnatomyAnimationPlayer>();
            player.Configure(model, breathing, GetParticleMaterial());

            AnatomiaContentSeeder.EnsureFolder(AnatomiaSceneBuilder.Root + "/Prefabs");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, AtlasPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Anatomia] Atlas prefab built: {views.Count} parts, {deformers.Count} deformers, {ribs.Count} ribs, height {bounds.size.y:0.00} m.");
            return prefab;
        }

        /// <summary>Organ ids present in the exported manifest, per system (used by the validator).</summary>
        public static Dictionary<string, HashSet<string>> ReadManifestOrgans()
        {
            var result = new Dictionary<string, HashSet<string>>();
            if (!File.Exists(ManifestPath)) return result;
            var text = File.ReadAllText(ManifestPath);
            // Minimal parse: the manifest lists "organ": "<id>" entries inside each system block.
            string currentSystem = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                foreach (var id in AnatomySystems.All)
                    if (line.StartsWith("\"" + AnatomySystems.Key(id) + "\": {")) currentSystem = AnatomySystems.Key(id);
                if (currentSystem != null && line.StartsWith("\"organ\":"))
                {
                    var v = line.Substring(8).Trim().Trim(',').Trim('"');
                    if (!result.TryGetValue(currentSystem, out var set)) result[currentSystem] = set = new HashSet<string>();
                    set.Add(v);
                }
            }
            return result;
        }
    }
}
