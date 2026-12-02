// Dijalankan via batchmode (-executeMethod) untuk menyusun scene sesuai tutorial Roll-a-Ball.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using Unity.AI.Navigation;
using TMPro;

public static class RollABallBuilder
{
    const string ScenePath = "Assets/Scenes/MiniGame.unity";

    public static void Setup()
    {
        AddTag("PickUp");
        AddTag("Enemy");
        if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            AssetDatabase.ImportPackage(Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage"), false);
        AssetDatabase.SaveAssets();
    }

    static void AddTag(string tag)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tm.ApplyModifiedProperties();
    }

    static Material Mat(string name, Color32 c, float smoothness)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", 0);
        m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, "Assets/Materials/" + name + ".mat");
        return m;
    }

    static GameObject Prim(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Material m = null, Transform parent = null)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        if (m) go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    public static void BuildScene()
    {
        Directory.CreateDirectory("Assets/Materials");
        Directory.CreateDirectory("Assets/Prefabs");
        AssetDatabase.DeleteAsset(ScenePath);
        foreach (var n in new[] { "Background", "Player", "PickUp", "Walls", "Enemy", "Dynamic Obstacle", "Wall", "Obstacle" })
            AssetDatabase.DeleteAsset("Assets/Materials/" + n + ".mat");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // 1. Setting up the Game
        var background = Mat("Background", new Color32(130, 130, 130, 255), 0.25f);
        var playerMat = Mat("Player", new Color32(0, 220, 255, 255), 0.75f);
        var ground = Prim(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(2, 1, 2), background);
        var player = Prim(PrimitiveType.Sphere, "Player", new Vector3(0, 0.5f, 0), Vector3.one, playerMat);
        var light = GameObject.Find("Directional Light");
        light.GetComponent<Light>().color = Color.white;
        light.transform.rotation = Quaternion.Euler(50, 50, 0);

        // 2. Moving the Player
        player.tag = "Player";
        player.AddComponent<Rigidbody>();
        var input = player.AddComponent<PlayerInput>();
        input.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
        input.defaultActionMap = "Player";
        input.notificationBehavior = PlayerNotifications.SendMessages;
        var pc = player.AddComponent<PlayerController>();
        pc.speed = 10;

        // 3. Moving the Camera
        var cam = Camera.main.gameObject;
        cam.transform.SetPositionAndRotation(new Vector3(0, 10, -10), Quaternion.Euler(45, 0, 0));
        cam.AddComponent<CameraController>().player = player;

        // 4. Setting up the Play Area
        var wallsMat = Mat("Walls", new Color32(79, 79, 79, 255), 0.25f);
        var walls = new GameObject("Walls").transform;
        var wallScale = new Vector3(0.5f, 2, 20.5f);
        Prim(PrimitiveType.Cube, "West Wall", new Vector3(-10, 0, 0), wallScale, wallsMat, walls);
        Prim(PrimitiveType.Cube, "East Wall", new Vector3(10, 0, 0), wallScale, wallsMat, walls);
        Prim(PrimitiveType.Cube, "North Wall", new Vector3(0, 0, 10), wallScale, wallsMat, walls).transform.rotation = Quaternion.Euler(0, 90, 0);
        Prim(PrimitiveType.Cube, "South Wall", new Vector3(0, 0, -10), wallScale, wallsMat, walls).transform.rotation = Quaternion.Euler(0, 90, 0);

        // 5. Creating Collectibles + 6. Detecting Collisions
        var pickupMat = Mat("PickUp", new Color32(255, 200, 0, 255), 0.25f); // duplikat Background, warna diganti
        var proto = Prim(PrimitiveType.Cube, "PickUp", new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.5f), pickupMat);
        proto.transform.rotation = Quaternion.Euler(45, 45, 45);
        proto.AddComponent<Rotator>();
        proto.tag = "PickUp";
        proto.GetComponent<BoxCollider>().isTrigger = true;
        var prb = proto.AddComponent<Rigidbody>();
        prb.useGravity = false;
        prb.isKinematic = true;
        var pickupPrefab = PrefabUtility.SaveAsPrefabAsset(proto, "Assets/Prefabs/PickUp.prefab");
        Object.DestroyImmediate(proto);
        var pickupParent = new GameObject("PickUp Parent").transform;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2 / 12;
            var p = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab, pickupParent);
            p.transform.position = new Vector3(Mathf.Cos(a) * 4, 0.5f, Mathf.Sin(a) * 4);
        }

        // 7. Displaying Score and Text
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var countText = Text("CountText", canvasGo.transform, "Count Text", new Vector2(0, 1), new Vector2(10, -10), TextAlignmentOptions.TopLeft);
        var winText = Text("WinText", canvasGo.transform, "You Win!", new Vector2(0.5f, 0.5f), new Vector2(0, 100), TextAlignmentOptions.Center);
        winText.fontSize = 32;
        winText.color = Color.black;
        pc.countText = countText;
        pc.winTextObject = winText.gameObject;

        // 8. Adding AI Navigation: Enemy (parent + EnemyBody)
        var enemy = new GameObject("Enemy");
        enemy.transform.position = new Vector3(8, 0, 8); // tutorial: pindahkan parent Enemy, bukan EnemyBody
        var body = Prim(PrimitiveType.Cube, "EnemyBody", new Vector3(0, 0.5f, 0), new Vector3(0.5f, 1, 0.5f), Mat("Enemy", new Color32(200, 30, 30, 255), 0.25f), enemy.transform);
        body.tag = "Enemy";
        enemy.AddComponent<NavMeshAgent>().speed = 2.5f;
        enemy.AddComponent<EnemyMovement>().player = player.transform;

        // Rintangan statis (termasuk ramp) sebagai child Ground, lalu bake
        foreach (var (name, pos, rot, scale) in new[] {
            ("Obstacle", new Vector3(-6, 0.5f, 3), Vector3.zero, new Vector3(1, 1, 4)),
            ("Obstacle", new Vector3(6, 0.5f, -3), Vector3.zero, new Vector3(4, 1, 1)),
            ("Ramp", new Vector3(-5, 0.4f, -5), new Vector3(-15, 0, 0), new Vector3(2, 0.2f, 4)) })
        {
            var o = Prim(PrimitiveType.Cube, name, pos, scale);
            o.transform.rotation = Quaternion.Euler(rot);
            o.transform.SetParent(ground.transform, true);
        }
        var surface = ground.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children; // "Current Object Hierarchy"
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset("Assets/Scenes/MiniGame_NavMesh.asset");
        AssetDatabase.CreateAsset(surface.navMeshData, "Assets/Scenes/MiniGame_NavMesh.asset");

        // Rintangan dinamis: prefab DynamicBox
        var dyn = Prim(PrimitiveType.Cube, "DynamicBox", new Vector3(0, 0.5f, 0), Vector3.one, Mat("Dynamic Obstacle", new Color32(140, 90, 200, 255), 0.25f));
        dyn.AddComponent<Rigidbody>().mass = 0.1f;
        dyn.AddComponent<NavMeshObstacle>().carving = true;
        var dynPrefab = PrefabUtility.SaveAsPrefabAsset(dyn, "Assets/Prefabs/DynamicBox.prefab");
        Object.DestroyImmediate(dyn);
        var dynParent = new GameObject("Dynamic Boxes").transform;
        foreach (var pos in new[] { new Vector3(0, 0.5f, -7), new Vector3(7, 0.5f, 3), new Vector3(-2, 0.5f, 7) })
            ((GameObject)PrefabUtility.InstantiatePrefab(dynPrefab, dynParent)).transform.position = pos;

        EditorSceneManager.SaveScene(scene, ScenePath);

        // 9. Building the Game
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "Rollaball";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1024;
        PlayerSettings.defaultScreenHeight = 768;
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("Screenshots");
        countText.text = "Count: 0";
        winText.gameObject.SetActive(false);
        Shot(Camera.main, canvasGo.GetComponent<Canvas>(), "Screenshots/1_gameplay.png");
        var top = new GameObject("TopCam").AddComponent<Camera>();
        top.transform.SetPositionAndRotation(new Vector3(0, 22, -13), Quaternion.Euler(60, 0, 0));
        Shot(top, canvasGo.GetComponent<Canvas>(), "Screenshots/2_overview.png");
        EditorSceneManager.OpenScene(ScenePath); // buang perubahan sementara untuk screenshot
    }

    static TextMeshProUGUI Text(string name, Transform parent, string text, Vector2 anchor, Vector2 pos, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.alignment = align;
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(400, 80);
        return t;
    }

    static void Shot(Camera cam, Canvas canvas, string path)
    {
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases();
        cam.Render(); // render pertama hanya memanaskan shader
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    }

    public static void BuildPlayer()
    {
        var r = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/Linux/Rollaball.x86_64", BuildTarget.StandaloneLinux64, BuildOptions.None);
        Debug.Log("BUILD RESULT: " + r.summary.result + " errors=" + r.summary.totalErrors);
        if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
