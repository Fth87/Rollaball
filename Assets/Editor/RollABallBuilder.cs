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
        foreach (var n in new[] { "Background", "Player", "PickUp", "Wall", "Enemy", "Obstacle" })
            AssetDatabase.DeleteAsset("Assets/Materials/" + n + ".mat");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // 1. Setting up the game
        var background = Mat("Background", new Color32(130, 130, 130, 255), 0.25f);
        var playerMat = Mat("Player", new Color32(0, 220, 255, 255), 0.75f);
        var ground = Prim(PrimitiveType.Plane, "Ground", Vector3.zero, new Vector3(2, 1, 2), background);

        var light = GameObject.Find("Directional Light");
        light.GetComponent<Light>().color = Color.white;
        light.transform.rotation = Quaternion.Euler(50, 50, 0);

        // 4. Setting up the Play Area
        var wallMat = Mat("Wall", new Color32(80, 80, 90, 255), 0.25f);
        var walls = new GameObject("Walls").transform;
        Prim(PrimitiveType.Cube, "West Wall", new Vector3(-10, 0, 0), new Vector3(0.5f, 2, 20.5f), wallMat, walls);
        Prim(PrimitiveType.Cube, "East Wall", new Vector3(10, 0, 0), new Vector3(0.5f, 2, 20.5f), wallMat, walls);
        Prim(PrimitiveType.Cube, "North Wall", new Vector3(0, 0, 10), new Vector3(20.5f, 2, 0.5f), wallMat, walls);
        Prim(PrimitiveType.Cube, "South Wall", new Vector3(0, 0, -10), new Vector3(20.5f, 2, 0.5f), wallMat, walls);

        // 8. AI Navigation: rintangan statis, lalu bake NavMesh pada Ground
        var obstacleMat = Mat("Obstacle", new Color32(255, 140, 0, 255), 0.25f);
        var obstacles = new GameObject("Static Obstacles").transform;
        Prim(PrimitiveType.Cube, "Obstacle Left", new Vector3(-6, 1, 0), new Vector3(1, 2, 6), obstacleMat, obstacles);
        Prim(PrimitiveType.Cube, "Obstacle Right", new Vector3(6, 1, 0), new Vector3(1, 2, 6), obstacleMat, obstacles);
        var surface = ground.AddComponent<NavMeshSurface>();
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset("Assets/Scenes/MiniGame_NavMesh.asset");
        AssetDatabase.CreateAsset(surface.navMeshData, "Assets/Scenes/MiniGame_NavMesh.asset");

        // Rintangan dinamis: bisa didorong player, NavMesh di-carve saat runtime
        var dyn = Prim(PrimitiveType.Cube, "Dynamic Obstacle", new Vector3(0, 0.75f, -7), new Vector3(1.5f, 1.5f, 1.5f), obstacleMat);
        dyn.AddComponent<Rigidbody>().mass = 2;
        dyn.AddComponent<NavMeshObstacle>().carving = true;

        // 2. Moving the Player
        var player = Prim(PrimitiveType.Sphere, "Player", new Vector3(0, 0.5f, 0), Vector3.one, playerMat);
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

        // 5 & 6. Collectibles (Prefab, trigger, kinematic Rigidbody, tag PickUp)
        var pickupMat = Mat("PickUp", new Color32(255, 200, 0, 255), 0.5f);
        var proto = Prim(PrimitiveType.Cube, "PickUp", new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.5f), pickupMat);
        proto.transform.rotation = Quaternion.Euler(45, 45, 45);
        proto.tag = "PickUp";
        proto.GetComponent<BoxCollider>().isTrigger = true;
        proto.AddComponent<Rigidbody>().isKinematic = true;
        proto.AddComponent<Rotator>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(proto, "Assets/Prefabs/PickUp.prefab");
        Object.DestroyImmediate(proto);
        var pickupParent = new GameObject("PickUp Parent").transform;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2 / 12;
            var p = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pickupParent);
            p.transform.position = new Vector3(Mathf.Cos(a) * 4, 0.5f, Mathf.Sin(a) * 4);
        }

        // 7. Displaying Score and Text
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var countText = Text("CountText", canvasGo.transform, "Count: 0", new Vector2(0, 1), new Vector2(10, -10), TextAlignmentOptions.TopLeft);
        var winText = Text("WinText", canvasGo.transform, "You Win!", new Vector2(0.5f, 0.5f), new Vector2(0, 0), TextAlignmentOptions.Center);
        winText.fontSize = 48;
        winText.color = Color.black;
        pc.countText = countText;
        pc.winTextObject = winText.gameObject;

        // 8. Enemy yang mengejar Player
        var enemy = Prim(PrimitiveType.Cube, "Enemy", new Vector3(8, 0.5f, 8), Vector3.one, Mat("Enemy", new Color32(220, 40, 40, 255), 0.5f));
        enemy.tag = "Enemy";
        var agent = enemy.AddComponent<NavMeshAgent>();
        agent.speed = 2.5f;
        agent.baseOffset = 0.5f;
        enemy.AddComponent<EnemyMovement>().player = player.transform;

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "Rollaball";
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory("../screenshots");
        winText.gameObject.SetActive(false);
        Shot(Camera.main, canvasGo.GetComponent<Canvas>(), "../screenshots/1_gameplay.png");
        var top = new GameObject("TopCam").AddComponent<Camera>();
        top.transform.SetPositionAndRotation(new Vector3(0, 22, -13), Quaternion.Euler(60, 0, 0));
        Shot(top, canvasGo.GetComponent<Canvas>(), "../screenshots/2_overview.png");
        Object.DestroyImmediate(top.gameObject);
        winText.gameObject.SetActive(true);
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
