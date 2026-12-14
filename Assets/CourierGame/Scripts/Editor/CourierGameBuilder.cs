using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Menu: Tools > Courier Game > Build Full 3D Scene
// Builds the whole city, houses, depot, fuel station, traffic, courier, UI and wires everything.
public static class CourierGameBuilder
{
    const string Root = "Assets/CourierGame";
    static readonly float[] Roads = { -30f, 0f, 30f };
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static Sprite knob;

    static readonly Color[] Palette =
    {
        new Color(1f, 0.6f, 0.2f), new Color(0.2f, 0.7f, 0.7f), new Color(0.95f, 0.45f, 0.65f),
        new Color(0.95f, 0.9f, 0.75f), new Color(0.5f, 0.75f, 0.95f), new Color(0.6f, 0.9f, 0.7f),
        new Color(0.7f, 0.6f, 0.9f), new Color(0.8f, 0.45f, 0.3f)
    };

    [MenuItem("Tools/Courier Game/Reset Save Data")]
    public static void ResetSave() { PlayerPrefs.DeleteAll(); Debug.Log("Courier Game save data cleared."); }

    [MenuItem("Tools/Courier Game/Apply Android Settings")]
    public static void ApplyAndroidSettings()
    {
        try
        {
            PlayerSettings.productName = "Courier Delivery 3D";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            Debug.Log("Courier Game: Android settings applied (landscape, IL2CPP, ARM64, min API 24).");
        }
        catch (System.Exception e) { Debug.LogWarning("Could not apply all Android settings: " + e.Message); }
    }

    [MenuItem("Tools/Courier Game/Build Full 3D Scene")]
    public static void Build()
    {
        if (TMP_Settings.instance == null)
        {
            EditorUtility.DisplayDialog("TextMeshPro needed",
                "Import 'TMP Essential Resources' in the window that opens, then run Tools > Courier Game > Build Full 3D Scene again.", "OK");
            EditorApplication.ExecuteMenuItem("Window/TextMeshPro/Import TMP Essential Resources");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        EnsureFolder(Root + "/Materials");
        EnsureFolder(Root + "/Scenes");
        mats.Clear();
        knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        TryEnableLegacyInput();
        ApplyAndroidSettings();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.65f);

        var env = new GameObject("Environment").transform;
        var housesRoot = new GameObject("Houses").transform;
        var trafficRoot = new GameObject("Traffic").transform;

        BuildGround(env);
        BuildHouses(housesRoot);
        BuildTrees(env);
        BuildLamps(env);
        Transform depot = BuildDepot(env);
        Transform fuel = BuildFuelStation(env);
        BuildTraffic(trafficRoot);

        var spawn = new GameObject("CourierSpawn").transform;
        spawn.position = new Vector3(10f, 0.1f, 0f);
        CourierController courier = BuildCourier(spawn.position);

        // camera
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 400f;
        camGo.transform.position = spawn.position + new Vector3(0f, 14f, -10f);
        var follow = camGo.AddComponent<CameraFollow>();
        follow.target = courier.transform;

        // sun + day/night
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        sunGo.AddComponent<DayNight>().sun = sun;

        // minimap camera (top-down)
        var mmGo = new GameObject("MinimapCamera", typeof(Camera));
        var mmCam = mmGo.GetComponent<Camera>();
        mmCam.orthographic = true;
        mmCam.orthographicSize = 55f;
        mmCam.clearFlags = CameraClearFlags.SolidColor;
        mmCam.backgroundColor = new Color(0.2f, 0.45f, 0.2f);
        mmCam.depth = -5f;
        mmGo.transform.position = new Vector3(0f, 100f, 0f);
        mmGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        mmCam.enabled = false; // Minimap.cs enables it after assigning its texture

        // game manager
        var gmGo = new GameObject("GameManager");
        var gm = gmGo.AddComponent<GameManager>();
        gm.courier = courier;
        gm.depot = depot;
        gm.courierSpawn = spawn;

        // guide arrow
        var arrowGo = new GameObject("GuideArrow");
        var visual = new GameObject("Visual");
        visual.transform.SetParent(arrowGo.transform, false);
        var yellow = new Color(1f, 0.9f, 0.1f);
        Prim(PrimitiveType.Cube, "Shaft", visual.transform, new Vector3(0f, 0f, 0.4f), new Vector3(0.35f, 0.15f, 1.5f), yellow, false);
        var head = Prim(PrimitiveType.Cube, "Head", visual.transform, new Vector3(0f, 0f, 1.5f), new Vector3(0.9f, 0.15f, 0.9f), yellow, false);
        head.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        var arrow = arrowGo.AddComponent<GuideArrow>();
        arrow.courier = courier;
        arrow.depot = depot;
        arrow.visual = visual;

        BuildUI(courier, mmCam, depot, fuel);
        if (Object.FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        string path = Root + "/Scenes/CourierCity.unity";
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = courier.gameObject;
        EditorUtility.DisplayDialog("Courier Game", "Scene built and saved:\n" + path + "\n\nPress Play!\nPC: W/S = gas/brake, A/D = steer, SHIFT = boost, ESC = pause.\nPhone: joystick + ACCELERATE / BRAKE / BOOST buttons.", "Play now");
        // Scene is saved; enter Play mode manually after setup or use the APK build menu.
    }

    // ---------------------------------------------------------------- helpers
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void TryEnableLegacyInput()
    {
        try
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p != null && p.intValue == 1)
            {
                p.intValue = 2; // Both
                so.ApplyModifiedProperties();
                EditorUtility.DisplayDialog("Input setting changed",
                    "Active Input Handling was set to 'Both' so keyboard controls work.\nIf controls don't respond, restart Unity once.", "OK");
            }
        }
        catch { }
    }

    static Material Mat(Color c)
    {
        string key = ColorUtility.ToHtmlStringRGB(c);
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        string assetPath = Root + "/Materials/M_" + key + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (m == null)
        {
            bool urp = GraphicsSettings.currentRenderPipeline != null;
            Shader sh = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, assetPath);
        }
        m.color = c;
        EditorUtility.SetDirty(m);
        mats[key] = m;
        return m;
    }

    static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Color col, bool keepCollider)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = Mat(col);
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void Label(Transform parent, string text, Vector3 localPos, float size)
    {
        var go = new GameObject("Sign_" + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var t = go.AddComponent<TextMeshPro>();
        t.text = text;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.rectTransform.sizeDelta = new Vector2(10f, 2f);
    }

    // ---------------------------------------------------------------- world
    static void BuildGround(Transform parent)
    {
        Prim(PrimitiveType.Cube, "Ground", parent, new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 120f), new Color(0.3f, 0.65f, 0.3f), true);
        Color asphalt = new Color(0.22f, 0.22f, 0.25f);
        foreach (float r in Roads)
        {
            Prim(PrimitiveType.Cube, "RoadH", parent, new Vector3(0f, 0.02f, r), new Vector3(110f, 0.04f, 8f), asphalt, false);
            Prim(PrimitiveType.Cube, "RoadV", parent, new Vector3(r, 0.03f, 0f), new Vector3(8f, 0.04f, 110f), asphalt, false);
            Prim(PrimitiveType.Cube, "LineH", parent, new Vector3(0f, 0.07f, r), new Vector3(110f, 0.02f, 0.2f), Color.white, false);
            Prim(PrimitiveType.Cube, "LineV", parent, new Vector3(r, 0.08f, 0f), new Vector3(0.2f, 0.02f, 110f), Color.white, false);
        }
        // invisible walls at map edge
        float e = 57f;
        Wall(parent, new Vector3(0f, 2.5f, e), new Vector3(120f, 5f, 2f));
        Wall(parent, new Vector3(0f, 2.5f, -e), new Vector3(120f, 5f, 2f));
        Wall(parent, new Vector3(e, 2.5f, 0f), new Vector3(2f, 5f, 120f));
        Wall(parent, new Vector3(-e, 2.5f, 0f), new Vector3(2f, 5f, 120f));
    }

    static void Wall(Transform parent, Vector3 pos, Vector3 size)
    {
        var go = new GameObject("Wall");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.AddComponent<BoxCollider>().size = size;
    }

    static void BuildHouses(Transform parent)
    {
        int n = 1;
        Color roofCol = new Color(0.55f, 0.18f, 0.15f);
        foreach (float rz in Roads)
        {
            for (float x = -40f; x <= 40f; x += 8f)
            {
                bool skip = false;
                foreach (float rx in Roads) if (Mathf.Abs(x - rx) < 7f) skip = true;
                if (skip) continue;

                for (int side = -1; side <= 1; side += 2)
                {
                    float dir = -side; // door faces the road
                    var house = new GameObject("House_" + n);
                    house.transform.SetParent(parent, false);
                    house.transform.position = new Vector3(x, 0f, rz + side * 7f);

                    Color wall = Palette[Random.Range(0, Palette.Length)];
                    Prim(PrimitiveType.Cube, "Walls", house.transform, new Vector3(0f, 2f, 0f), new Vector3(5f, 4f, 5f), wall, true);
                    Prim(PrimitiveType.Cube, "Roof", house.transform, new Vector3(0f, 4.25f, 0f), new Vector3(5.6f, 0.5f, 5.6f), roofCol, false);
                    Prim(PrimitiveType.Cube, "Door", house.transform, new Vector3(0f, 1f, 2.55f * dir), new Vector3(1.4f, 2f, 0.2f), new Color(0.35f, 0.2f, 0.1f), false);
                    Prim(PrimitiveType.Cube, "Window", house.transform, new Vector3(1.6f, 2.4f, 2.52f * dir), new Vector3(1f, 1f, 0.2f), new Color(0.7f, 0.9f, 1f), false);

                    var zone = new GameObject("DropZone");
                    zone.transform.SetParent(house.transform, false);
                    zone.transform.localPosition = new Vector3(0f, 1.5f, 3.5f * dir);
                    var bc = zone.AddComponent<BoxCollider>();
                    bc.isTrigger = true;
                    bc.size = new Vector3(5f, 3f, 4f);

                    var marker = Prim(PrimitiveType.Sphere, "Marker", zone.transform, new Vector3(0f, 5.5f, -3.5f * dir), new Vector3(1.2f, 1.2f, 1.2f), Color.yellow, false);
                    var h = zone.AddComponent<House>();
                    h.houseName = "House " + n;
                    h.marker = marker;
                    h.markerRenderer = marker.GetComponent<Renderer>();
                    n++;
                }
            }
        }
    }

    static void BuildTrees(Transform parent)
    {
        float[] cxs = { -45f, -15f, 15f, 45f };
        float[] czs = { -45f, -15f, 15f, 45f };
        foreach (float cx in cxs)
            foreach (float cz in czs)
            {
                if (Mathf.Approximately(cz, 15f) && Mathf.Abs(cx) == 15f) continue; // depot + fuel spots
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 p = new Vector3(cx + i * 5f, 0f, cz);
                    Prim(PrimitiveType.Cylinder, "Trunk", parent, p + new Vector3(0f, 1f, 0f), new Vector3(0.5f, 1f, 0.5f), new Color(0.4f, 0.25f, 0.1f), false);
                    Prim(PrimitiveType.Sphere, "Leaves", parent, p + new Vector3(0f, 3f, 0f), new Vector3(3f, 3f, 3f), new Color(0.1f, 0.5f, 0.15f), false);
                }
            }
    }

    static Transform BuildDepot(Transform parent)
    {
        var root = new GameObject("Depot");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(15f, 0f, 15f);
        Prim(PrimitiveType.Cube, "Building", root.transform, new Vector3(0f, 2f, 0f), new Vector3(8f, 4f, 6f), new Color(0.2f, 0.4f, 0.8f), true);
        Prim(PrimitiveType.Cube, "Roof", root.transform, new Vector3(0f, 4.2f, 0f), new Vector3(8.6f, 0.4f, 6.6f), new Color(0.15f, 0.2f, 0.4f), false);
        Prim(PrimitiveType.Cube, "Crates", root.transform, new Vector3(-2.5f, 0.6f, -4f), new Vector3(1.2f, 1.2f, 1.2f), new Color(0.7f, 0.5f, 0.25f), false);
        Prim(PrimitiveType.Cube, "Crates2", root.transform, new Vector3(2.5f, 0.6f, -4f), new Vector3(1.2f, 1.2f, 1.2f), new Color(0.7f, 0.5f, 0.25f), false);
        Label(root.transform, "DEPOT", new Vector3(0f, 3f, -3.1f), 14f);

        var zone = new GameObject("DepotZone");
        zone.transform.SetParent(root.transform, false);
        zone.transform.localPosition = new Vector3(0f, 1.5f, 0f);
        var bc = zone.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(18f, 3f, 16f);
        zone.AddComponent<Depot>();
        return root.transform;
    }

    static Transform BuildFuelStation(Transform parent)
    {
        var root = new GameObject("FuelStation");
        root.transform.SetParent(parent, false);
        root.transform.position = new Vector3(-15f, 0f, 15f);
        Prim(PrimitiveType.Cube, "Shop", root.transform, new Vector3(0f, 1.5f, 3f), new Vector3(5f, 3f, 3f), new Color(0.95f, 0.55f, 0.1f), true);
        Prim(PrimitiveType.Cube, "Canopy", root.transform, new Vector3(0f, 4f, -1f), new Vector3(8f, 0.4f, 4f), new Color(0.9f, 0.9f, 0.9f), false);
        Prim(PrimitiveType.Cylinder, "Pillar1", root.transform, new Vector3(-3.5f, 2f, -1f), new Vector3(0.4f, 2f, 0.4f), Color.gray, false);
        Prim(PrimitiveType.Cylinder, "Pillar2", root.transform, new Vector3(3.5f, 2f, -1f), new Vector3(0.4f, 2f, 0.4f), Color.gray, false);
        Prim(PrimitiveType.Cube, "Pump1", root.transform, new Vector3(-1.5f, 0.8f, -1f), new Vector3(0.8f, 1.6f, 0.6f), new Color(0.85f, 0.15f, 0.15f), false);
        Prim(PrimitiveType.Cube, "Pump2", root.transform, new Vector3(1.5f, 0.8f, -1f), new Vector3(0.8f, 1.6f, 0.6f), new Color(0.85f, 0.15f, 0.15f), false);
        Label(root.transform, "FUEL", new Vector3(0f, 5.2f, -3.1f), 14f);

        var zone = new GameObject("FuelZone");
        zone.transform.SetParent(root.transform, false);
        zone.transform.localPosition = new Vector3(0f, 1.5f, -2f);
        var bc = zone.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(14f, 3f, 10f);
        zone.AddComponent<FuelStation>();
        return root.transform;
    }

    static void BuildTraffic(Transform parent)
    {
        foreach (float r in Roads)
        {
            MakeCar(parent, new Vector3(Random.Range(-45f, 45f), 0.05f, r - 2f), Vector3.right, Random.Range(5f, 8f));
            MakeCar(parent, new Vector3(Random.Range(-45f, 45f), 0.05f, r + 2f), Vector3.left, Random.Range(5f, 8f));
            MakeCar(parent, new Vector3(r + 2f, 0.05f, Random.Range(-45f, 45f)), Vector3.forward, Random.Range(5f, 8f));
            MakeCar(parent, new Vector3(r - 2f, 0.05f, Random.Range(-45f, 45f)), Vector3.back, Random.Range(5f, 8f));
        }
    }

    static void MakeCar(Transform parent, Vector3 pos, Vector3 dir, float speed)
    {
        var car = new GameObject("TrafficCar");
        car.transform.SetParent(parent, false);
        car.transform.position = pos;
        car.transform.rotation = Quaternion.LookRotation(dir);
        var rb = car.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var bc = car.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.7f, 0f);
        bc.size = new Vector3(1.9f, 1.4f, 3.8f);
        Prim(PrimitiveType.Cube, "Body", car.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.8f, 0.8f, 3.6f), Palette[Random.Range(0, Palette.Length)], false);
        Prim(PrimitiveType.Cube, "Cabin", car.transform, new Vector3(0f, 1.1f, -0.2f), new Vector3(1.5f, 0.6f, 1.8f), new Color(0.8f, 0.9f, 1f), false);
        for (int wx = -1; wx <= 1; wx += 2)
            for (int wz = -1; wz <= 1; wz += 2)
            {
                var w = Prim(PrimitiveType.Cylinder, "Wheel", car.transform, new Vector3(wx * 0.95f, 0.3f, wz * 1.2f), new Vector3(0.6f, 0.12f, 0.6f), Color.black, false);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        Prim(PrimitiveType.Sphere, "LightL", car.transform, new Vector3(-0.6f, 0.55f, 1.8f), new Vector3(0.3f, 0.3f, 0.2f), new Color(1f, 0.95f, 0.6f), false);
        Prim(PrimitiveType.Sphere, "LightR", car.transform, new Vector3(0.6f, 0.55f, 1.8f), new Vector3(0.3f, 0.3f, 0.2f), new Color(1f, 0.95f, 0.6f), false);
        var tc = car.AddComponent<TrafficCar>();
        tc.direction = dir;
        tc.speed = speed;
    }

    static CourierController BuildCourier(Vector3 pos)
    {
        var go = new GameObject("Courier");
        go.transform.position = pos;
        var rb = go.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        var bc = go.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.6f, 0f);
        bc.size = new Vector3(1.1f, 1.2f, 2.2f);

        // all primitive shapes live under "Visual" so CourierController can hide them when a model prefab is assigned
        var vis = new GameObject("Visual").transform;
        vis.SetParent(go.transform, false);
        Color red = new Color(0.85f, 0.12f, 0.12f);
        var body = Prim(PrimitiveType.Cube, "Body", vis, new Vector3(0f, 0.5f, 0f), new Vector3(0.7f, 0.5f, 2f), new Color(0.9f, 0.2f, 0.2f), false);
        Prim(PrimitiveType.Capsule, "Rider", vis, new Vector3(0f, 1.1f, -0.1f), new Vector3(0.55f, 0.5f, 0.55f), red, false);
        Prim(PrimitiveType.Sphere, "Helmet", vis, new Vector3(0f, 1.8f, -0.1f), new Vector3(0.55f, 0.55f, 0.55f), new Color(0.75f, 0.08f, 0.08f), false);
        var box = Prim(PrimitiveType.Cube, "ParcelBox", vis, new Vector3(0f, 1.0f, -0.9f), new Vector3(0.8f, 0.7f, 0.6f), red, false);
        Label(vis, "Sanju Delivery", new Vector3(0f, 1.0f, -1.22f), 1.1f);
        Prim(PrimitiveType.Sphere, "Headlight", vis, new Vector3(0f, 0.75f, 1.05f), new Vector3(0.25f, 0.25f, 0.2f), new Color(1f, 0.96f, 0.7f), false);
        Prim(PrimitiveType.Cube, "Handlebar", vis, new Vector3(0f, 0.95f, 0.7f), new Vector3(0.8f, 0.07f, 0.07f), Color.gray, false);
        var w1 = Prim(PrimitiveType.Cylinder, "WheelFront", vis, new Vector3(0f, 0.3f, 0.8f), new Vector3(0.6f, 0.1f, 0.6f), Color.black, false);
        var w2 = Prim(PrimitiveType.Cylinder, "WheelBack", vis, new Vector3(0f, 0.3f, -0.8f), new Vector3(0.6f, 0.1f, 0.6f), Color.black, false);
        w1.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        w2.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        var cc = go.AddComponent<CourierController>();
        cc.primitiveVisual = vis.gameObject;
        cc.bodyRenderer = body.GetComponent<Renderer>();
        cc.bodyVisual = body.transform;
        return cc;
    }

    static void BuildLamps(Transform parent)
    {
        foreach (float rx in Roads)
            foreach (float rz in Roads)
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = new Vector3(rx + sx * 5f, 0f, rz + sz * 5f);
                        if (Mathf.Abs(p.x) > 52f || Mathf.Abs(p.z) > 52f) continue;
                        Prim(PrimitiveType.Cylinder, "LampPole", parent, p + new Vector3(0f, 2.2f, 0f), new Vector3(0.18f, 2.2f, 0.18f), new Color(0.25f, 0.25f, 0.28f), false);
                        Prim(PrimitiveType.Sphere, "LampLight", parent, p + new Vector3(0f, 4.5f, 0f), new Vector3(0.6f, 0.6f, 0.6f), new Color(1f, 0.95f, 0.7f), false);
                    }
    }

    // ---------------------------------------------------------------- UI
    static readonly Color Gold = new Color(1f, 0.85f, 0.2f);
    static readonly Vector2 C5 = new Vector2(0.5f, 0.5f);
    static readonly Vector2 TL = new Vector2(0f, 1f), TC = new Vector2(0.5f, 1f), TR = new Vector2(1f, 1f);
    static readonly Vector2 BL = new Vector2(0f, 0f), BC = new Vector2(0.5f, 0f), BR = new Vector2(1f, 0f);

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Group(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        return rt;
    }

    static TextMeshProUGUI Txt(Transform parent, string name, string text, int size, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, TextAlignmentOptions al)
    {
        var rt = Rect(name, parent, anchor, pivot, pos, sz);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = al; t.color = Color.white; t.raycastTarget = false;
        return t;
    }

    static Image Img(Transform parent, string name, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, Sprite sprite)
    {
        var rt = Rect(name, parent, anchor, pivot, pos, sz);
        var im = rt.gameObject.AddComponent<Image>();
        im.color = c; im.sprite = sprite;
        return im;
    }

    static Button Btn(Transform parent, string name, string label, Color c, Vector2 pos, Vector2 sz, int fs, out TextMeshProUGUI txt)
    {
        var im = Img(parent, name, c, C5, C5, pos, sz, null);
        var b = im.gameObject.AddComponent<Button>();
        b.targetGraphic = im;
        txt = Txt(im.transform, "Label", label, fs, C5, C5, Vector2.zero, sz - new Vector2(20f, 10f), TextAlignmentOptions.Center);
        return b;
    }

    static Image Panel(Transform parent, string name, Vector2 size, string title)
    {
        var p = Img(parent, name, new Color(0.04f, 0.07f, 0.15f, 0.96f), C5, C5, Vector2.zero, size, null);
        var t = Txt(p.transform, "Title", title, 64, TC, TC, new Vector2(0f, -28f), new Vector2(size.x - 60f, 90f), TextAlignmentOptions.Top);
        t.color = Gold; t.fontStyle = FontStyles.Bold;
        p.gameObject.SetActive(false);
        return p;
    }

    static Image Bar(Transform parent, string name, Vector2 pos, Vector2 size, out Image fill)
    {
        var bg = Img(parent, name, new Color(0f, 0f, 0f, 0.55f), TL, TL, pos, size, null);
        bg.raycastTarget = false;
        fill = Img(bg.transform, "Fill", Color.green, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, size, null);
        fill.raycastTarget = false;
        return bg;
    }

    static Image HoldBtn(Transform parent, string name, string label, HoldButton.Kind kind, Color c, Vector2 pos, float size, int fs)
    {
        var im = Img(parent, name, c, BR, C5, pos, new Vector2(size, size), knob);
        var hb = im.gameObject.AddComponent<HoldButton>();
        hb.kind = kind;
        Txt(im.transform, "Label", label, fs, C5, C5, Vector2.zero, new Vector2(size, 60f), TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        return im;
    }

    static void BuildUI(CourierController courier, Camera mmCam, Transform depot, Transform fuel)
    {
        var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;           // landscape: UI height is fixed, wide phones just get more width

        // everything lives inside the safe area (notches, rounded corners)
        var safe = Group("SafeArea", cgo.transform);
        safe.gameObject.AddComponent<SafeArea>();
        Transform cv = safe;

        var ui = new GameObject("UIManager").AddComponent<UIManager>();
        ui.courier = courier;

        var hud = Group("HUD", cv);
        var controls = Group("Controls", cv);
        ui.hudRoot = hud.gameObject;
        ui.controlsRoot = controls.gameObject;

        // ---------------- HUD ----------------
        ui.coinsText = Txt(hud, "Coins", "Coins: 0", 44, TL, TL, new Vector2(20f, -15f), new Vector2(520f, 60f), TextAlignmentOptions.TopLeft);
        ui.dayText = Txt(hud, "Day", "Day 1", 30, TL, TL, new Vector2(20f, -70f), new Vector2(700f, 45f), TextAlignmentOptions.TopLeft);
        Bar(hud, "FuelBar", new Vector2(20f, -120f), new Vector2(420f, 26f), out ui.fuelFill);
        ui.fuelText = Txt(hud, "FuelText", "Fuel", 26, TL, TL, new Vector2(20f, -148f), new Vector2(700f, 36f), TextAlignmentOptions.TopLeft);
        Bar(hud, "HealthBar", new Vector2(20f, -186f), new Vector2(420f, 20f), out ui.healthFill);
        ui.healthText = Txt(hud, "HealthText", "Vehicle 100%", 24, TL, TL, new Vector2(20f, -210f), new Vector2(700f, 34f), TextAlignmentOptions.TopLeft);
        ui.cargoText = Txt(hud, "Cargo", "Bag: 0/3", 32, TL, TL, new Vector2(20f, -244f), new Vector2(500f, 45f), TextAlignmentOptions.TopLeft);
        ui.timerText = Txt(hud, "Timer", "3:00", 64, TC, TC, new Vector2(0f, -15f), new Vector2(300f, 80f), TextAlignmentOptions.Top);
        ui.ratingText = Txt(hud, "Rating", "Rating 5.0 / 5", 36, TR, TR, new Vector2(-150f, -28f), new Vector2(500f, 50f), TextAlignmentOptions.TopRight);
        ui.ordersText = Txt(hud, "Orders", "", 26, TR, TR, new Vector2(-20f, -140f), new Vector2(700f, 380f), TextAlignmentOptions.TopRight);
        ui.speedText = Txt(hud, "Speed", "0 km/h", 44, BC, BC, new Vector2(0f, 60f), new Vector2(400f, 60f), TextAlignmentOptions.Center);
        ui.hintText = Txt(hud, "Hint", "", 24, BC, BC, new Vector2(0f, 12f), new Vector2(1500f, 40f), TextAlignmentOptions.Bottom);
        ui.hintText.color = new Color(1f, 1f, 1f, 0.8f);

        // minimap (left side, under the status block)
        var border = Img(hud, "MinimapBorder", Color.black, TL, TL, new Vector2(15f, -300f), new Vector2(290f, 290f), null);
        border.raycastTarget = false;
        var mapRt = Rect("Minimap", hud, TL, TL, new Vector2(20f, -305f), new Vector2(280f, 280f));
        mapRt.gameObject.AddComponent<RawImage>().raycastTarget = false;
        var mm = new GameObject("MinimapController").AddComponent<Minimap>();
        mm.cam = mmCam; mm.mapRect = mapRt; mm.courier = courier.transform; mm.depot = depot; mm.fuel = fuel; mm.dotSprite = knob;

        // ---------------- touch controls ----------------
        var joyBg = Img(controls, "Joystick", new Color(1f, 1f, 1f, 0.25f), BL, C5, new Vector2(240f, 240f), new Vector2(300f, 300f), knob);
        var handle = Img(joyBg.transform, "Handle", new Color(1f, 1f, 1f, 0.6f), C5, C5, Vector2.zero, new Vector2(120f, 120f), knob);
        handle.raycastTarget = false;
        var joy = joyBg.gameObject.AddComponent<VirtualJoystick>();
        joy.handle = (RectTransform)handle.transform;
        joy.radius = 105f;

        HoldBtn(controls, "AccelerateButton", "GAS", HoldButton.Kind.Accelerate, new Color(0.15f, 0.7f, 0.25f, 0.7f), new Vector2(-170f, 170f), 250f, 46);
        HoldBtn(controls, "BrakeButton", "BRAKE", HoldButton.Kind.Brake, new Color(0.85f, 0.15f, 0.15f, 0.7f), new Vector2(-440f, 140f), 200f, 38);
        HoldBtn(controls, "BoostButton", "BOOST", HoldButton.Kind.Boost, new Color(1f, 0.55f, 0f, 0.7f), new Vector2(-170f, 410f), 190f, 36);

        TextMeshProUGUI tx;
        var pauseRect = Btn(controls, "PauseButton", "II", new Color(0.05f, 0.1f, 0.2f, 0.85f), Vector2.zero, new Vector2(110f, 110f), 56, out tx);
        var prt = (RectTransform)pauseRect.transform;
        prt.anchorMin = TR; prt.anchorMax = TR; prt.pivot = TR; prt.anchoredPosition = new Vector2(-20f, -20f);
        ui.pauseButton = pauseRect;

        // ---------------- main menu ----------------
        var menu = Panel(cv, "MainMenuPanel", new Vector2(900f, 1000f), "COURIER DELIVERY 3D");
        ui.mainMenuPanel = menu.gameObject;
        var sub = Txt(menu.transform, "Tagline", "Deliver  -  Earn  -  Grow", 38, TC, TC, new Vector2(0f, -130f), new Vector2(800f, 50f), TextAlignmentOptions.Top);
        sub.color = new Color(0.8f, 0.9f, 1f);
        ui.mainInfoText = Txt(menu.transform, "Info", "", 32, TC, TC, new Vector2(0f, -195f), new Vector2(840f, 110f), TextAlignmentOptions.Top);
        ui.playButton = Btn(menu.transform, "PlayBtn", "PLAY", new Color(0.15f, 0.65f, 0.25f), new Vector2(0f, 60f), new Vector2(640f, 130f), 54, out tx); ui.playLabel = tx;
        ui.menuShopButton = Btn(menu.transform, "ShopBtn", "GARAGE & SHOP", new Color(0.5f, 0.3f, 0.7f), new Vector2(0f, -100f), new Vector2(640f, 115f), 42, out tx);
        ui.menuSettingsButton = Btn(menu.transform, "SettingsBtn", "SETTINGS", new Color(0.15f, 0.45f, 0.8f), new Vector2(0f, -235f), new Vector2(640f, 115f), 42, out tx);
        ui.menuExitButton = Btn(menu.transform, "ExitBtn", "EXIT", new Color(0.55f, 0.2f, 0.2f), new Vector2(0f, -370f), new Vector2(640f, 105f), 40, out tx);

        // ---------------- pause ----------------
        var pause = Panel(cv, "PausePanel", new Vector2(760f, 860f), "PAUSED");
        ui.pausePanel = pause.gameObject;
        ui.resumeButton = Btn(pause.transform, "ResumeBtn", "RESUME", new Color(0.15f, 0.65f, 0.25f), new Vector2(0f, 150f), new Vector2(560f, 120f), 48, out tx);
        ui.pauseRestartButton = Btn(pause.transform, "RestartBtn", "RESTART DAY", new Color(0.8f, 0.5f, 0.1f), new Vector2(0f, 10f), new Vector2(560f, 110f), 42, out tx);
        ui.pauseSettingsButton = Btn(pause.transform, "PauseSettingsBtn", "SETTINGS", new Color(0.15f, 0.45f, 0.8f), new Vector2(0f, -125f), new Vector2(560f, 110f), 42, out tx);
        ui.pauseMenuButton = Btn(pause.transform, "MenuBtn", "MAIN MENU", new Color(0.55f, 0.2f, 0.2f), new Vector2(0f, -260f), new Vector2(560f, 110f), 42, out tx);

        // ---------------- day summary ----------------
        var sum = Panel(cv, "SummaryPanel", new Vector2(1200f, 900f), "");
        ui.summaryPanel = sum.gameObject;
        ui.summaryText = Txt(sum.transform, "SummaryText", "", 46, TC, TC, new Vector2(0f, -40f), new Vector2(1100f, 400f), TextAlignmentOptions.Top);
        ui.nextDayButton = Btn(sum.transform, "NextDayBtn", "NEXT DAY  >", new Color(0.15f, 0.65f, 0.25f), new Vector2(0f, -130f), new Vector2(760f, 125f), 48, out tx);
        ui.summaryShopButton = Btn(sum.transform, "SummaryShopBtn", "GARAGE & SHOP", new Color(0.5f, 0.3f, 0.7f), new Vector2(-300f, -290f), new Vector2(540f, 110f), 38, out tx);
        ui.summaryMenuButton = Btn(sum.transform, "SummaryMenuBtn", "MAIN MENU", new Color(0.55f, 0.2f, 0.2f), new Vector2(300f, -290f), new Vector2(540f, 110f), 38, out tx);

        // ---------------- garage & shop ----------------
        var shop = Panel(cv, "ShopPanel", new Vector2(1500f, 950f), "GARAGE & SHOP");
        ui.shopPanel = shop.gameObject;
        ui.shopCoinsText = Txt(shop.transform, "ShopCoins", "Coins: 0", 46, C5, C5, new Vector2(0f, 320f), new Vector2(700f, 60f), TextAlignmentOptions.Center);
        ui.shopCoinsText.color = Gold;
        Txt(shop.transform, "UpgradesTitle", "UPGRADES", 34, C5, C5, new Vector2(0f, 235f), new Vector2(600f, 50f), TextAlignmentOptions.Center);
        Color upCol = new Color(0.15f, 0.45f, 0.8f), vehCol = new Color(0.5f, 0.3f, 0.7f);
        ui.speedButton = Btn(shop.transform, "SpeedBtn", "Speed", upCol, new Vector2(-480f, 130f), new Vector2(440f, 150f), 34, out tx); ui.speedLabel = tx;
        ui.bagButton   = Btn(shop.transform, "BagBtn",   "Bag",   upCol, new Vector2(0f, 130f),    new Vector2(440f, 150f), 34, out tx); ui.bagLabel = tx;
        ui.tankButton  = Btn(shop.transform, "TankBtn",  "Tank",  upCol, new Vector2(480f, 130f),  new Vector2(440f, 150f), 34, out tx); ui.tankLabel = tx;
        Txt(shop.transform, "VehiclesTitle", "VEHICLES", 34, C5, C5, new Vector2(0f, -10f), new Vector2(600f, 50f), TextAlignmentOptions.Center);
        ui.vehicleButtons = new Button[3];
        ui.vehicleTexts = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            ui.vehicleButtons[i] = Btn(shop.transform, "VehicleBtn" + i, "Vehicle", vehCol, new Vector2(-480f + 480f * i, -135f), new Vector2(440f, 180f), 30, out tx);
            ui.vehicleTexts[i] = tx;
        }
        ui.shopBackButton = Btn(shop.transform, "ShopBackBtn", "BACK", new Color(0.35f, 0.35f, 0.4f), new Vector2(0f, -370f), new Vector2(500f, 105f), 42, out tx);

        // ---------------- settings ----------------
        var set = Panel(cv, "SettingsPanel", new Vector2(900f, 1040f), "SETTINGS");
        ui.settingsPanel = set.gameObject;
        Color sCol = new Color(0.15f, 0.35f, 0.6f);
        ui.soundButton = Btn(set.transform, "SoundBtn", "Sound", sCol, new Vector2(0f, 290f), new Vector2(720f, 105f), 38, out tx); ui.soundLabel = tx;
        ui.vibrationButton = Btn(set.transform, "VibBtn", "Vibration", sCol, new Vector2(0f, 155f), new Vector2(720f, 105f), 38, out tx); ui.vibrationLabel = tx;
        ui.fpsButton = Btn(set.transform, "FpsBtn", "FPS", sCol, new Vector2(0f, 20f), new Vector2(720f, 105f), 38, out tx); ui.fpsLabel = tx;
        ui.controlsButton = Btn(set.transform, "ControlsBtn", "Controls", sCol, new Vector2(0f, -115f), new Vector2(720f, 105f), 38, out tx); ui.controlsLabel = tx;
        ui.qualityButton = Btn(set.transform, "QualityBtn", "Graphics", sCol, new Vector2(0f, -250f), new Vector2(720f, 105f), 38, out tx); ui.qualityLabel = tx;
        ui.settingsBackButton = Btn(set.transform, "SettingsBackBtn", "BACK", new Color(0.35f, 0.35f, 0.4f), new Vector2(0f, -400f), new Vector2(500f, 100f), 42, out tx);

        // ---------------- confirm dialog + toast (always on top) ----------------
        var conf = Img(cv, "ConfirmPanel", new Color(0.08f, 0.1f, 0.2f, 0.98f), C5, C5, Vector2.zero, new Vector2(1000f, 440f), null);
        ui.confirmPanel = conf.gameObject;
        ui.confirmText = Txt(conf.transform, "Message", "Are you sure?", 44, TC, TC, new Vector2(0f, -40f), new Vector2(920f, 200f), TextAlignmentOptions.Top);
        ui.confirmYes = Btn(conf.transform, "YesBtn", "YES", new Color(0.15f, 0.65f, 0.25f), new Vector2(-230f, -140f), new Vector2(380f, 110f), 46, out tx);
        ui.confirmNo = Btn(conf.transform, "NoBtn", "NO", new Color(0.65f, 0.2f, 0.2f), new Vector2(230f, -140f), new Vector2(380f, 110f), 46, out tx);
        conf.gameObject.SetActive(false);

        ui.toastText = Txt(cv, "Toast", "", 52, new Vector2(0.5f, 0.8f), C5, Vector2.zero, new Vector2(1400f, 110f), TextAlignmentOptions.Center);
        ui.toastText.color = new Color(1f, 0.95f, 0.3f);
        ui.toastText.fontStyle = FontStyles.Bold;
        ui.toastText.transform.SetAsLastSibling();
    }
}
