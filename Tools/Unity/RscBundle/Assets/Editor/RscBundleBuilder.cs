using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Builds Mod/Resources/rsc.unity3d from the FBX models that Tools/Art/rsc_art.py
// writes to Art/Models. Run headless (Tools/Unity/BuildBundle.ps1 does this):
//
//   Unity.exe -batchmode -quit -projectPath Tools/Unity/RscBundle
//             -executeMethod RscBundleBuilder.Build -rscRoot <repo root>
//
// Each block becomes a prefab named like the block, so blocks.xml can use
//   <property name="Model" value="#@modfolder:Resources/rsc.unity3d?Assets/RSC/Prefabs/rscTerminal.prefab" />
// The game's conventions for model blocks: the prefab name must match the
// asset name; the collider sits on the prefab root with the "T_Block" tag so
// aiming, the E prompt, the wire tool and damage find the block (the game maps
// a hit back to its block through the root); a child named "WireOffset" is where
// wires attach. The prefab pivot is the block centre: the model stands on
// y = -0.5 (the block floor), centred on x/z.
public static class RscBundleBuilder
{
    private const string BundleName = "rsc.unity3d";
    private const string Base = "Assets/RSC";
    private const string ModelDir = Base + "/Models";
    private const string PrefabDir = Base + "/Prefabs";
    private const string MaterialDir = Base + "/Materials";
    private const string TextureDir = Base + "/Textures";
    private const string BlockTag = "T_Block";

    private static readonly string[] Blocks =
    {
        "rscControllerSimple", "rscControllerAdvanced", "rscHub", "rscInterface", "rscTerminal", "rscDriveCabinet", "rscConduit", Dock, BeaconPad, Monitor, Alerter, Panel
    };

    // Models the mod's own code places; not blocks, so no collider or wire point.
    private static readonly string[] Parts = { "rscDockDrone" };
    private const string Dock = "rscDroneDock", BeaconPad = "rscBeaconPad", Monitor = "rscMonitor", Alerter = "rscPowerAlerter", Panel = "rscPowerPanel";
    private const string FontPath = Base + "/Rajdhani-Bold.ttf";

    // Emission is toned down from the Blender renders: the game adds its own
    // bloom, and icons are rendered separately.
    private const float EmissionScale = 0.6f;

    public static void Build()
    {
        try
        {
            string root = Arg("-rscRoot") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
            string fbxSource = Path.Combine(root, "Art", "Models");
            string output = Path.Combine(root, "Mod", "Resources");
            Debug.Log("[RSC] repo root: " + root);

            EnsureTag(BlockTag);
            foreach (var dir in new[] { Base, ModelDir, PrefabDir, MaterialDir, TextureDir })
                Directory.CreateDirectory(dir);

            var models = new List<string>(Blocks);
            models.AddRange(Parts);
            foreach (string name in models)
            {
                string src = Path.Combine(fbxSource, name + ".fbx");
                if (!File.Exists(src))
                    throw new FileNotFoundException("missing model (run Tools/Art/rsc_art.py first)", src);
                File.Copy(src, ModelDir + "/" + name + ".fbx", true);
            }
            foreach (string name in models)
                foreach (string src in Directory.GetFiles(Path.Combine(root, "Art", "Textures"), name + "_*.png"))
                    File.Copy(src, TextureDir + "/" + Path.GetFileName(src), true);
            File.Copy(Path.Combine(root, "Tools", "Art", "fonts", Path.GetFileName(FontPath)), FontPath, true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            foreach (string name in models)
            {
                string path = ModelDir + "/" + name + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.importCameras = false;
                importer.importLights = false;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.isReadable = false;
                // Medium rounds texture coordinates, which shows as smeared edges on a baked model.
                importer.meshCompression = Texture(name, "color") == null
                    ? ModelImporterMeshCompression.Medium : ModelImporterMeshCompression.Low;
                importer.SaveAndReimport();
            }

            var prefabs = new List<string>();
            foreach (string name in Blocks)
                prefabs.Add(MakePrefab(name));
            foreach (string name in Parts)
                prefabs.Add(MakePart(name));
            prefabs.Add(MakeCamera());

            foreach (string p in prefabs)
                AssetImporter.GetAtPath(p).SetAssetBundleNameAndVariant(BundleName, "");
            AssetDatabase.SaveAssets();

            string tmp = Path.GetFullPath("BundleOut");
            Directory.CreateDirectory(tmp);
            var manifest = BuildPipeline.BuildAssetBundles(tmp, BuildAssetBundleOptions.ChunkBasedCompression,
                BuildTarget.StandaloneWindows64);
            if (manifest == null)
                throw new Exception("BuildAssetBundles failed");

            Directory.CreateDirectory(output);
            File.Copy(Path.Combine(tmp, BundleName), Path.Combine(output, BundleName), true);
            Debug.Log("[RSC] bundle written: " + Path.Combine(output, BundleName));
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[RSC] bundle build failed: " + e);
            EditorApplication.Exit(1);
        }
    }

    // A display-only part: the model standing on its own origin.
    private static string MakePart(string name)
    {
        var rootGo = new GameObject(name);
        var model = AddModel(name, rootGo);
        var bounds = Bounds(model);
        model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return SavePrefab(name, rootGo, bounds);
    }

    // Only what the game needs at start: the collider and the wire point of its motion sensor. The mod adds a painted
    // copy of the sensor's model while the game runs, because a mod must not ship the game's own files.
    private static string MakeCamera()
    {
        var rootGo = new GameObject("rscCamera") { tag = BlockTag, layer = 0 };
        var box = rootGo.AddComponent<BoxCollider>();
        box.center = new Vector3(0, 0.273f, -0.241f);
        box.size = new Vector3(0.214f, 0.33f, 0.517f);
        var wire = new GameObject("WireOffset");
        wire.transform.SetParent(rootGo.transform, false);
        wire.transform.localPosition = new Vector3(0, 0.16f, -0.495f);
        return SavePrefab(rootGo.name, rootGo, new Bounds(box.center, box.size));
    }

    private static string SavePrefab(string name, GameObject rootGo, Bounds bounds)
    {
        string path = PrefabDir + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(rootGo, path);
        UnityEngine.Object.DestroyImmediate(rootGo);
        Debug.Log("[RSC] prefab " + path + " size " + bounds.size.ToString("F2"));
        return path;
    }

    private static GameObject AddModel(string name, GameObject rootGo)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + name + ".fbx");
        var model = UnityEngine.Object.Instantiate(fbx);
        model.name = "model";
        model.transform.SetParent(rootGo.transform, false);

        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                mats[i] = MaterialFor(mats[i] != null ? mats[i].name : "rsc_body");
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }
        return model;
    }

    private static string MakePrefab(string name)
    {
        var rootGo = new GameObject(name);
        var model = AddModel(name, rootGo);

        // The game puts a model block's pivot at the block centre for every
        // rotation (BlockShapeModelEntity.GetRotatedOffset with the default
        // ModelOffset), so the model stands on the block floor at y = -0.5,
        // centred on x/z, whatever the exporter's pivot. Taller parts stick
        // out at the top only.
        var bounds = Bounds(model);
        if (name == Monitor)
        {
            FitMonitor(rootGo, model);
            return SavePrefab(name, rootGo, bounds);
        }
        if (name == Alerter)
        {
            FitAlerter(rootGo, model);
            return SavePrefab(name, rootGo, bounds);
        }
        if (name == Panel)
        {
            bounds = FitPanel(rootGo, model);
            AddWirePoint(rootGo, new Vector3(0, bounds.max.y - 0.02f, bounds.center.z));
            return SavePrefab(name, rootGo, bounds);
        }
        bool voxelModel = name != "rscHub" && name != BeaconPad;
        model.transform.localPosition -= voxelModel ? bounds.center
            : new Vector3(bounds.center.x, bounds.min.y + 0.5f, bounds.center.z);
        bounds = Bounds(model);
        if (voxelModel && (bounds.size - Vector3.one).sqrMagnitude > 0.000001f)
            throw new Exception(name + " must have a 1x1x1 voxel envelope; got " + bounds.size.ToString("F6"));

        // The collider must sit on the prefab root: a hit is traced back to its
        // block by comparing the hit transform (or its RootTransformRefParent
        // target) with the block entity's transform, which is this root.
        rootGo.tag = BlockTag;
        rootGo.layer = 0;
        if (name == BeaconPad)
        {
            FitBeaconPad(rootGo, model);
            return SavePrefab(name, rootGo, bounds);
        }
        var box = rootGo.AddComponent<BoxCollider>();
        // Use voxel targeting/placement faces, not the inset decorative mesh.
        // A short collider's upper face caused vertical adjacency failures.
        box.size = Vector3.one;
        box.center = Vector3.zero;
        ValidateConnectionFaces(name, rootGo, model);

        var wire = new GameObject("WireOffset");
        wire.transform.SetParent(rootGo.transform, false);
        wire.transform.localPosition = new Vector3(0f, Mathf.Min(bounds.max.y, 0.5f) - 0.03f, 0f);

        return SavePrefab(name, rootGo, bounds);
    }

    // A pad joins no conduits. Its colliders follow the low case, so that players can step on it and no
    // invisible block surrounds it. DockCourier puts the drone at "DroneStand".
    private static void FitBeaconPad(GameObject rootGo, GameObject model)
    {
        foreach (string part in new[] { "case_base", "case_lid" })
        {
            var bounds = Part(model, part).bounds;
            var box = rootGo.AddComponent<BoxCollider>();
            box.center = bounds.center - rootGo.transform.position;
            box.size = bounds.size;
        }
        var stand = new GameObject("DroneStand");
        stand.transform.SetParent(rootGo.transform, false);
        var ring = Part(model, "landing_ring").bounds;
        stand.transform.localPosition = new Vector3(ring.center.x, ring.max.y, ring.center.z) - rootGo.transform.position;
        Debug.Log("[RSC] beacon pad: drone stands at " + stand.transform.localPosition.ToString("F3"));
    }

    // The game lights its lamps and bars by name (PowerLamp), so a missing one must fail here and not go unnoticed.
    private static void FitAlerter(GameObject rootGo, GameObject model)
    {
        var bounds = FitPanel(rootGo, model);
        foreach (string part in new[] { "lamp_good", "lamp_low", "lamp_out", "level1", "level2", "level3", "level4", "level5" })
            Part(model, part);
        // Beside the signal light, on top of the case.
        AddWirePoint(rootGo, new Vector3(0.2f, 0.2f, bounds.center.z));
    }

    // A flat block at the back of its voxel, with a collider of its own size.
    private static Bounds FitPanel(GameObject rootGo, GameObject model)
    {
        model.transform.localPosition = new Vector3(0, -0.5f, 0);
        rootGo.tag = BlockTag;
        rootGo.layer = 0;
        var bounds = Bounds(model);
        if (Mathf.Abs(Mathf.Abs(bounds.center.z) + bounds.extents.z - 0.5f) > 0.0001f)
            throw new Exception(rootGo.name + " does not touch what is behind it: " + bounds);
        var box = rootGo.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size;
        return bounds;
    }

    private static void AddWirePoint(GameObject rootGo, Vector3 position)
    {
        var wire = new GameObject("WireOffset");
        wire.transform.SetParent(rootGo.transform, false);
        wire.transform.localPosition = position;
    }

    // The panel hangs at the back of its voxel, so it is not centred like the others and has a thin collider.
    // MonitorScreen draws on "Screen": 100 units wide, from the top left corner of the glass, y up.
    private static void FitMonitor(GameObject rootGo, GameObject model)
    {
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            if (renderer.name.StartsWith("sample", StringComparison.Ordinal)) // only for the icon
                UnityEngine.Object.DestroyImmediate(renderer.gameObject);
        var bounds = FitPanel(rootGo, model);
        AddWirePoint(rootGo, new Vector3(0, bounds.max.y - 0.03f, bounds.center.z));

        float outward = -Mathf.Sign(bounds.center.z);
        var glass = Part(model, "screen").bounds;
        var screen = new GameObject("Screen").transform;
        screen.SetParent(rootGo.transform, false);
        screen.localRotation = Quaternion.LookRotation(new Vector3(0, 0, -outward)); // forward is into the wall, as the viewer looks
        screen.localPosition = new Vector3(glass.center.x, glass.max.y, glass.center.z + outward * (glass.extents.z + 0.002f))
            - screen.localRotation * Vector3.right * glass.extents.x;
        screen.localScale = Vector3.one * (glass.size.x / 100);

        var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(FontPath);
        importer.fontTextureCase = FontTextureCase.Dynamic;
        importer.includeFontData = true;
        importer.SaveAndReimport();
        AddLayer(screen, "Fill", 3000, false);
        AddLayer(screen, "Icons", 3001, false);
        AddLayer(screen, "Text", 3002, true);
        // The only component that can carry a font into the game without drawing anything.
        var carrier = new GameObject("Font", typeof(TextMesh));
        carrier.transform.SetParent(screen, false);
        carrier.GetComponent<TextMesh>().font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        carrier.SetActive(false);
        Debug.Log("[RSC] monitor: screen at " + screen.localPosition.ToString("F3") + ", faces z " + outward + ", height "
            + (glass.size.y / glass.size.x * 100).ToString("F1"));
    }

    private static void AddLayer(Transform screen, string name, int queue, bool letters)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(screen, false);
        var shader = Shader.Find("RSC/Screen");
        if (shader == null)
            throw new Exception("the shader RSC/Screen is missing or does not compile");
        var material = new Material(shader) { name = "rsc_screen_" + name, renderQueue = queue };
        material.SetFloat("_Letters", letters ? 1 : 0);
        AssetDatabase.CreateAsset(material, MaterialDir + "/" + material.name + ".mat");
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Renderer Part(GameObject model, string name)
    {
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            if (renderer.name.StartsWith(name, StringComparison.Ordinal))
                return renderer;
        throw new Exception("the model has no part " + name);
    }

    private static Bounds Bounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        var b = renderers[0].bounds;
        foreach (var r in renderers)
            b.Encapsulate(r.bounds);
        b.center -= go.transform.parent != null ? go.transform.parent.position : Vector3.zero;
        return b;
    }

    private static void ValidateConnectionFaces(string name, GameObject root, GameObject model)
    {
        var collider = root.GetComponent<BoxCollider>();
        if (collider.center != Vector3.zero || collider.size != Vector3.one)
            throw new Exception(name + " needs centered six-face voxel collision");
        if (name == "rscHub") return; // compact decorative mesh; full voxel targeting
        int faces = 0;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            if (renderer.name.Contains("_glow")) continue; // a part's lights
            bool port = renderer.name.StartsWith("receiver_face", StringComparison.Ordinal);
            bool end = renderer.name.StartsWith("conduit_arm", StringComparison.Ordinal)
                && renderer.name.Contains("_tray");
            if (!port && !end) continue;
            var center = renderer.bounds.center - root.transform.position;
            int axis = Mathf.Abs(center.x) >= Mathf.Abs(center.y)
                ? (Mathf.Abs(center.x) >= Mathf.Abs(center.z) ? 0 : 2)
                : (Mathf.Abs(center.y) >= Mathf.Abs(center.z) ? 1 : 2);
            float boundary = Mathf.Abs(center[axis]) + renderer.bounds.extents[axis];
            var tangent = center;
            tangent[axis] = 0;
            if (Mathf.Abs(boundary - 0.5f) > 0.0001f || tangent.sqrMagnitude > 0.00000001f)
                throw new Exception(name + ": connection face does not meet voxel plane: " + renderer.name);
            faces |= 1 << (axis * 2 + (center[axis] > 0 ? 0 : 1));
        }
        // The dock's top is its landing deck, so it has no pad on +Y (bit 2).
        int expected = name == Dock ? 63 & ~(1 << 2) : 63;
        if (faces != expected) throw new Exception(name + " is missing a flush connection face; mask=" + faces);
        Debug.Log("[RSC] verified flush voxel faces and centered collider: " + name);
    }

    // Materials are rebuilt from the Blender material names, so the look is
    // defined in one place (rsc_art.py) and survives the FBX round trip.
    private static readonly Dictionary<string, Material> Made = new Dictionary<string, Material>();

    private static Material MaterialFor(string sourceName)
    {
        // Blender duplicate suffixes are .001, .002, etc. Do not strip the
        // decimal roughness/emission values encoded in material names.
        string name = Regex.Replace(sourceName, @"(\.\d{3})?( \(Instance\))?$", "");
        if (Made.TryGetValue(name, out var m))
            return m;

        if (name.StartsWith(Textured, StringComparison.Ordinal))
            return Made[name] = TexturedMaterial(name);

        Color color = Hex("23272E");
        float metallic = 0.75f, smoothness = 0.58f;
        Color? emission = null;
        var glow = Regex.Match(name, @"^rsc_glow_([0-9A-Fa-f]{6})_([0-9.]+)$");
        var accent = Regex.Match(name, @"^rsc_accent_([0-9A-Fa-f]{6})$");
        var worn = Regex.Match(name, @"^rsc_worn_([0-9A-Fa-f]{6})_([0-9.]+)_([0-9.]+)$");
        if (worn.Success)
        {
            color = Hex(worn.Groups[1].Value);
            metallic = float.Parse(worn.Groups[2].Value, CultureInfo.InvariantCulture);
            smoothness = 1f - float.Parse(worn.Groups[3].Value, CultureInfo.InvariantCulture);
        }
        else if (glow.Success)
        {
            color = Hex(glow.Groups[1].Value);
            metallic = 0f;
            smoothness = 0.7f;
            float strength = float.Parse(glow.Groups[2].Value, CultureInfo.InvariantCulture);
            emission = color * (strength * EmissionScale);
        }
        else if (accent.Success)
        {
            color = Hex(accent.Groups[1].Value);
            metallic = 0.4f;
            smoothness = 0.65f;
        }
        else
            switch (name)
            {
                case "rsc_panel": color = Hex("3A4049"); metallic = 0.7f; smoothness = 0.5f; break;
                case "rsc_trim": color = Hex("9AA3AD"); metallic = 0.95f; smoothness = 0.75f; break;
                case "rsc_recess": color = Hex("0C0E11"); metallic = 0.3f; smoothness = 0.4f; break;
                case "rsc_gold": color = Hex("D6A53A"); metallic = 1f; smoothness = 0.75f; break;
                case "rsc_labeltext": color = Hex("101214"); metallic = 0f; smoothness = 0.5f; break;
                case "rsc_screencell": color = Hex("0F2A12"); metallic = 0f; smoothness = 0.5f; emission = Hex("1E6B24"); break;
            }

        m = new Material(Shader.Find("Standard")) { name = name };
        m.SetColor("_Color", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smoothness);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        AssetDatabase.CreateAsset(m, MaterialDir + "/" + name + ".mat");
        Made[name] = m;
        return m;
    }

    // A model whose surfaces were painted into images by rsc_surfaces.py.
    private const string Textured = "rsc_tex_";

    private static Material TexturedMaterial(string name)
    {
        string model = name.Substring(Textured.Length);
        var m = new Material(Shader.Find("Standard")) { name = name };
        m.SetTexture("_MainTex", ImportTexture(model, "color", true));
        m.SetTexture("_MetallicGlossMap", ImportTexture(model, "metal", false)); // red: metallic, alpha: smoothness
        m.EnableKeyword("_METALLICGLOSSMAP");
        m.SetFloat("_GlossMapScale", 1f);
        AssetDatabase.CreateAsset(m, MaterialDir + "/" + name + ".mat");
        return m;
    }

    private static Texture2D Texture(string model, string kind)
        => AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/" + model + "_" + kind + ".png");

    private static Texture2D ImportTexture(string model, string kind, bool isColor)
    {
        var importer = AssetImporter.GetAtPath(TextureDir + "/" + model + "_" + kind + ".png") as TextureImporter;
        if (importer == null) throw new Exception(model + " has no " + kind + " texture; run Tools/Art/rsc_art.py");
        importer.sRGBTexture = isColor;
        importer.alphaSource = isColor ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = false;
        importer.anisoLevel = 4;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
        return Texture(model, kind);
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    private static void EnsureTag(string tag)
    {
        var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = manager.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == tag)
                return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        manager.ApplyModifiedProperties();
    }

    private static string Arg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name)
                return args[i + 1];
        return null;
    }
}
