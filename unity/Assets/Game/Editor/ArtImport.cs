using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotMyBag.Editor
{
    /// <summary>Import settings for everything under Assets/Game/Art. Models come from art/*.py through tools/art.ps1.</summary>
    public sealed class ArtImport : AssetPostprocessor
    {
        internal const string Root = "Assets/Game/Art/", Materials = Root + "Materials/", Textures = Root + "Textures/";

        // Raise it when a setting below changes, so that every model and texture is imported again.
        public override uint GetVersion() => 3;

        internal static bool IsRoomPiece(string path) => path.Contains("/Train/") || path.Contains("/Furniture/") || path.Contains("/Outside/");

        internal static string MaterialPath(string name) => $"{Materials}{name}.mat";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            var animated = assetPath.Contains("/People/") || assetPath.Contains("/Hands/") || assetPath.Contains("/Clips/");
            importer.globalScale = 1;
            importer.addCollider = false;
            importer.importCameras = importer.importLights = importer.importVisibility = importer.importConstraints = false;
            importer.importBlendShapes = importer.importAnimation = animated;
            importer.preserveHierarchy = animated; // Or a puppet and its clips, which come in two files, would not agree on the names of the way to a bone.
            importer.animationType = animated ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            // TrainModels and Scenery join these in the game.
            importer.isReadable = assetPath.Contains("/Train/") || assetPath.Contains("/Outside/");
            // These have few triangles already, and simplifying them breaks their shapes: a clock lost its face. Cloth has no thickness to spare either.
            importer.generateMeshLods = !IsRoomPiece(assetPath) && !assetPath.Contains("/sheet_");
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            // The links are kept in the .meta by GUID, so a fresh copy of the project needs neither the palette nor any import order.
            var used = UsedMaterials(assetPath);
            foreach (var old in importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material) && !used.Contains(k.name)).ToArray())
                importer.RemoveRemap(old);
            foreach (var name in used)
            {
                if (!File.Exists(MaterialPath(name)))
                    context.LogImportError($"{assetPath}: material '{name}' is not in art/palette.json. Add it there and run tools/art.ps1.");
                else if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name)) is { } material)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            }
        }

        /// <summary>
        /// A puppet has a mesh called shadow, which only casts, and the others leave it to that one. Items have one called fine, of strings and
        /// wires: the shadow of a lamp pulls them in by more than their thickness, and they would lie in their own.
        /// </summary>
        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(Root)) return;
            if (model.transform.Find("fine") is { } fine) fine.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (!model.transform.Find("shadow")) return;
            foreach (var part in model.GetComponentsInChildren<Renderer>(true)) part.shadowCastingMode = part.name == "shadow" ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
        }

        /// <summary>Blender calls a clip Puppet|walk. The feet slide if the importer rounds the turns of long legs, so it may round very little.</summary>
        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            (importer.animationCompression, importer.animationRotationError, importer.animationPositionError) = (ModelImporterAnimationCompression.KeyframeReduction, .05f, .05f);
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips) clip.name = clip.name.Substring(clip.name.IndexOf('|') + 1);
            importer.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Textures)) return;
            var importer = (TextureImporter)assetImporter;
            var normal = Path.GetFileNameWithoutExtension(assetPath).EndsWith("_n");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.wrapMode = TextureWrapMode.Repeat;
            (importer.anisoLevel, importer.maxTextureSize) = (4, 1024);
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        /// <summary>The importer does not say which materials a file has before importing it, but the FBX keeps their names as plain text.</summary>
        internal static HashSet<string> UsedMaterials(string path) =>
            Regex.Matches(Encoding.GetEncoding("iso-8859-1").GetString(File.ReadAllBytes(path)), "(\\w+)\0\u0001Material")
                .Select(m => m.Groups[1].Value).ToHashSet();
    }

    /// <summary>Opened by tools/art.ps1 in a copy of the project: writes the materials, checks every model and takes its picture.</summary>
    public static class ArtLine
    {
        [Serializable] internal class Palette { public Entry[] materials; }

        [Serializable] internal class Entry
        {
            public string name, colour, texture;
            public float rough = .5f, metal, emit, alpha = 1, size = 1, bump = 1;
        }

        // Average brightness of every colour texture, the same number as MEAN in art/texturas.py.
        const float TextureMean = .6f;

        internal static readonly List<string> Problems = new();

        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                string Arg(string key) => args[Array.IndexOf(args, key) + 1];
                WriteMaterials(JsonUtility.FromJson<Palette>(File.ReadAllText(Arg("-artPalette"))).materials);
                var models = AssetDatabase.FindAssets("t:Model", new[] { ArtImport.Root.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                foreach (var path in models)
                {
                    if (Parts(path).SelectMany(r => r.sharedMaterials).Any(m => !FromPalette(m))) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    Check(path);
                }
                RigLine.Check(models, Expect);
                CheckProof();
                AssetDatabase.SaveAssets();
                foreach (var path in models.Where(p => Parts(p).Length > 0)) ArtPhoto.Take(AssetDatabase.LoadAssetAtPath<GameObject>(path), Path.Combine(Arg("-artPhotos"), Path.GetFileNameWithoutExtension(path) + ".png"));
            }
            catch (Exception e) { Problems.Add(e.ToString()); }
            foreach (var problem in Problems) Debug.LogError($"[art] ERROR {problem}");
            Debug.Log($"[art] {Problems.Count} problems");
            EditorApplication.Exit(Problems.Count == 0 ? 0 : 1);
        }

        internal static void WriteMaterials(Entry[] palette)
        {
            Directory.CreateDirectory(ArtImport.Materials);
            AssetDatabase.Refresh();
            foreach (var file in Directory.GetFiles(ArtImport.Materials, "*.mat").Where(f => palette.All(p => p.name != Path.GetFileNameWithoutExtension(f))))
                AssetDatabase.DeleteAsset(ArtImport.MaterialPath(Path.GetFileNameWithoutExtension(file)));
            foreach (var entry in palette)
            {
                var path = ArtImport.MaterialPath(entry.name);
                if (!File.Exists(path)) AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
                Fill(AssetDatabase.LoadAssetAtPath<Material>(path), entry);
            }
            AssetDatabase.SaveAssets();
        }

        static void Fill(Material m, Entry e)
        {
            if (!ColorUtility.TryParseHtmlString("#" + e.colour, out var colour)) throw new Exception($"palette.json: '{e.name}' has the colour '{e.colour}'");
            var (textured, clear) = (!string.IsNullOrEmpty(e.texture), e.alpha < 1);
            Texture2D Load(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArtImport.Textures}{file}.png") ?? throw new Exception($"palette.json: '{e.name}' needs {file}.png, which art/texturas.py does not draw");

            var tint = textured ? (colour.linear / TextureMean).gamma : colour;
            tint.a = e.alpha;
            // URP copies the first of each pair into the second when it likes, and the file would change by itself later.
            foreach (var name in new[] { "_BaseColor", "_Color" }) m.SetColor(name, tint);
            foreach (var name in new[] { "_BaseMap", "_MainTex" })
            {
                m.SetTexture(name, textured ? Load(e.texture) : null);
                m.SetTextureScale(name, Vector2.one / e.size); // One unit of UV is one metre.
            }
            m.SetTexture("_BumpMap", textured ? Load(e.texture + "_n") : null);
            m.SetFloat("_BumpScale", e.bump);
            m.SetFloat("_Metallic", e.metal);
            m.SetFloat("_Smoothness", 1 - e.rough);
            // In a window, the small bright spot of a lamp looks like a second moon.
            var isWindow = e.alpha < 0.5f;
            m.SetFloat("_SpecularHighlights", isWindow ? 0 : 1);
            if (isWindow) m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); else m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_SmoothnessTextureChannel", textured ? 1 : 0);
            m.SetColor("_EmissionColor", colour.linear * e.emit);
            m.globalIlluminationFlags = e.emit > 0 ? MaterialGlobalIlluminationFlags.RealtimeDirectEmission : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            m.SetFloat("_Surface", clear ? 1 : 0);
            foreach (var blend in new[] { "_DstBlend", "_DstBlendAlpha" }) m.SetFloat(blend, (float)(clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            m.SetFloat("_ZWrite", clear ? 0 : 1);
            m.SetOverrideTag("RenderType", clear ? "Transparent" : "Opaque");
            m.renderQueue = (int)(clear ? RenderQueue.Transparent : RenderQueue.Geometry);
            foreach (var pass in new[] { "ShadowCaster", "DepthOnly" }) m.SetShaderPassEnabled(pass, !clear);

            // The shader's own inspector would set these, but it does not run from a script.
            void Keyword(string name, bool on) { if (on) m.EnableKeyword(name); else m.DisableKeyword(name); }
            Keyword("_NORMALMAP", textured);
            Keyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A", textured && !clear);
            Keyword("_EMISSION", e.emit > 0);
            Keyword("_SURFACE_TYPE_TRANSPARENT", clear);
            Keyword("_ALPHAPREMULTIPLY_ON", clear);
            EditorUtility.SetDirty(m);
        }

        static void Expect(bool good, string what) { if (!good) Problems.Add(what); }

        static Renderer[] Parts(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Renderer>(true);

        static bool FromPalette(Material m) => m && AssetDatabase.GetAssetPath(m) == ArtImport.MaterialPath(m.name);

        static bool Near(Vector3 a, Vector3 b, float slack = .001f) => (a - b).magnitude < slack;

        internal static void Check(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var name in ArtImport.UsedMaterials(path)) Expect(File.Exists(ArtImport.MaterialPath(name)), $"{path}: material '{name}' is not in art/palette.json");
            Expect(!model.GetComponentsInChildren<Component>(true).Any(c => c is Collider or Camera or Light), $"{path}: has a collider, a camera or a light");
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) Expect(Near(t.localScale, Vector3.one), $"{path}: '{t.name}' has scale {t.localScale}");
            Expect(model.transform.localRotation == Quaternion.identity && Near(model.transform.localPosition, Vector3.zero), $"{path}: the root is moved or turned");
            foreach (var part in Parts(path))
            {
                var mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.GetComponent<MeshFilter>().sharedMesh;
                var triangles = Enumerable.Range(0, mesh.lodCount).Select(l => Enumerable.Range(0, mesh.subMeshCount).Sum(s => mesh.GetLod(s, l).indexCount) / 3).ToArray();
                Expect(part.sharedMaterials.All(FromPalette), $"{path}: '{part.name}' has a material from outside the palette");
                Expect(mesh.lodCount > 1 || triangles[0] < 200 || ArtImport.IsRoomPiece(path) || path.Contains("/Items/") || path.Contains("/Service/"), $"{path}: '{part.name}' has {triangles[0]} triangles and no mesh LOD");
                Debug.Log($"[art] {path} '{part.name}': size {mesh.bounds.size:F3} m, origin {part.transform.localPosition:F3}, triangles by LOD {string.Join("/", triangles)}, {string.Join(" ", part.sharedMaterials.Select(m => m ? m.name : "none"))}");
            }
        }

        /// <summary>The models of art/prova.py have known measures, so they also prove scale, axes and hinges.</summary>
        static void CheckProof()
        {
            var (cube, suitcase) = (Resources.Load<GameObject>("Art/prova"), Resources.Load<GameObject>("Art/suitcase"));
            if (!cube || !suitcase) { Problems.Add("art/prova.py did not reach Resources"); return; }
            var bounds = cube.GetComponent<MeshFilter>().sharedMesh.bounds;
            Expect(Near(bounds.size, Vector3.one) && Near(bounds.center, Vector3.up * .5f), $"the cube of 1 m measures {bounds}");
            Expect(Near(cube.transform.Find("marker").localPosition, new Vector3(-.3f, .8f, .5f)), "the marker of the cube is not at the front, so an axis is wrong");

            var copy = UnityEngine.Object.Instantiate(suitcase);
            var lid = copy.transform.Find("lid");
            var renderer = lid.GetComponent<MeshRenderer>();
            var shut = renderer.bounds;
            lid.localRotation = Quaternion.Euler(-90, 0, 0);
            var open = renderer.bounds;
            UnityEngine.Object.DestroyImmediate(copy);
            Expect(Near(suitcase.transform.Find("lid").localPosition, new Vector3(0, .255f, -.23f)), "the lid does not turn around its hinge");
            Expect(shut.max.y < .36f && open.max.y > .70f && open.max.z < -.13f, $"the lid opens to the wrong side: {shut} to {open}");
            Debug.Log($"[art] cube {bounds.size:F4} m; lid top {shut.max.y:F3} m shut and {open.max.y:F3} m open");
        }
    }

    /// <summary>A small studio with a warm lamp and cold night light, to judge materials as the game will draw them.</summary>
    static class ArtPhoto
    {
        const int Width = 1600, Height = 1000;

        internal static void Take(GameObject model, string file)
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            // Finer shadows than the game's, only in memory: a strap's own shadow has to touch the strap.
            var pipeline = new SerializedObject(GraphicsSettings.currentRenderPipeline);
            pipeline.FindProperty("m_AdditionalLightsShadowResolutionTierHigh").intValue = 2048;
            pipeline.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            var subject = new GameObject("subject");
            UnityEngine.Object.Instantiate(model, Vector3.zero, Quaternion.Euler(0, -24, 0), subject.transform);
            if (model.transform.Find("lid"))
                UnityEngine.Object.Instantiate(model, new Vector3(-.95f, 0, -.1f), Quaternion.Euler(0, 22, 0), subject.transform).transform.Find("lid").localRotation = Quaternion.Euler(-80, 0, 0);
            var bounds = subject.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            var (reach, at) = (bounds.extents.magnitude, bounds.center);

            Slab(new Vector3(0, -.05f, 0), new Vector3(12, .1f, 12), "wood_dark");
            Slab(new Vector3(0, 3, -reach * 2.4f), new Vector3(12, 6, .1f), "paint_green");
            // Metal shows only what it reflects: two bright panels stand in for the lamps and windows of a carriage.
            Panel(at + new Vector3(-3, 2.2f, 1.5f) * reach, at, reach * 1.6f, new Color(1, .72f, .42f) * 7);
            Panel(at + new Vector3(3, 1.2f, 2) * reach, at, reach * 1.2f, new Color(.45f, .6f, 1) * 2);
            Spot(at + new Vector3(-1.4f, 2.6f, 2.8f) * reach, at, new Color(1, .88f, .74f), 46 * reach * reach);
            Spot(at + new Vector3(2.4f, 1.8f, -1.2f) * reach, at, new Color(.55f, .7f, 1), 11 * reach * reach);
            (RenderSettings.ambientMode, RenderSettings.ambientSkyColor) = (AmbientMode.Trilight, new Color(.42f, .38f, .35f));
            (RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (new Color(.30f, .26f, .23f), new Color(.16f, .12f, .10f));

            var probe = new GameObject("probe").AddComponent<ReflectionProbe>();
            probe.transform.position = at + Vector3.up * reach;
            probe.size = Vector3.one * 30;
            (probe.resolution, probe.hdr) = (256, true);
            (probe.mode, probe.refreshMode) = (ReflectionProbeMode.Realtime, ReflectionProbeRefreshMode.ViaScripting);
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            subject.SetActive(false);
            probe.RenderProbe();
            subject.SetActive(true);

            var camera = new GameObject("camera").AddComponent<Camera>();
            (camera.fieldOfView, camera.nearClipPlane) = (28, .05f);
            var wide = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
            camera.transform.position = at + new Vector3(.1f, 1, 2).normalized * Mathf.Max(bounds.extents.y + wide * .35f, wide * Height / Width) * 4.5f;
            camera.transform.LookAt(at);
            var big = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var small = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = big;
            camera.Render();
            Graphics.Blit(big, small);
            var picture = new Texture2D(Width, Height);
            RenderTexture.active = small;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, picture.EncodeToPNG());
            Debug.Log($"[art] photo {file}");
        }

        internal static void Slab(Vector3 at, Vector3 size, string material)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            (slab.transform.position, slab.transform.localScale) = (at, size);
            var look = new Material(AssetDatabase.LoadAssetAtPath<Material>(ArtImport.MaterialPath(material)));
            look.SetTextureScale("_BaseMap", look.GetTextureScale("_BaseMap") * size.x);
            slab.GetComponent<Renderer>().sharedMaterial = look;
        }

        internal static void Panel(Vector3 at, Vector3 look, float size, Color light)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
            panel.transform.localScale = new Vector3(size, size, .01f);
            var renderer = panel.GetComponent<Renderer>();
            renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = light };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal static void Spot(Vector3 at, Vector3 look, Color colour, float power)
        {
            var light = new GameObject("light").AddComponent<Light>();
            light.type = LightType.Spot;
            light.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
            (light.color, light.intensity, light.range) = (colour, power, 40);
            (light.innerSpotAngle, light.spotAngle) = (30, 55);
            light.shadows = LightShadows.Soft;
        }
    }
}
