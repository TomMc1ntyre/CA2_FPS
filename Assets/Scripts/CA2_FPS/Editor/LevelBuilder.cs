using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;

// CA2 editor tool: menu "CA2 > Build Level".
// Builds the greybox level, the Prefabs (player, enemies, pickups, effects) and the UI panels,
// wires every reference and bakes the NavMesh. It is a development tool only (it lives in an
// Editor folder, so it is not part of the Windows build). Once the scene exists, the level is
// edited by hand in the Scene view like any other scene.
public static class LevelBuilder
{
    const string ScenePath = "Assets/Scenes/CA2_Main.unity";
    const string PrefabDir = "Assets/_Project/Prefabs";
    const string MatDir = "Assets/_Project/Materials";
    const string AudioDir = "Assets/_Project/Audio";

    static AudioClip Clip(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + name + ".wav");
    }

    static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

    [MenuItem("CA2/Build Level")]
    public static void Build()
    {
        if (!EditorUtility.DisplayDialog("Build CA2 level",
                "This creates (or overwrites) Assets/Scenes/CA2_Main.unity and the CA2 Prefabs. Continue?",
                "Build", "Cancel"))
            return;

        Directory.CreateDirectory(PrefabDir);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory("Assets/Scenes/CA2_Main");
        AssetDatabase.Refresh();
        CreateMaterials();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------- lighting and sky (bright cartoon look) ----------
        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.15f;
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.7f;
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

        string skyPath = MatDir + "/M_Sky.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (sky == null) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetColor("_SkyTint", new Color(0.55f, 0.72f, 1f));
        sky.SetColor("_GroundColor", new Color(0.55f, 0.6f, 0.75f));
        sky.SetFloat("_AtmosphereThickness", 0.55f);
        sky.SetFloat("_Exposure", 1.5f);
        sky.SetFloat("_SunSize", 0.06f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(0.6f, 0.58f, 0.68f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.34f, 0.42f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.96f);
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 150f;

        // ---------- effect Prefabs ----------
        GameObject impactFx = SavePrefab(MakeBurst("FX_Impact", new Color(1f, 0.75f, 0.3f), 18, 0.25f, 2f, 6f, 0.04f, 0.09f, 1.5f, 25f), "FX_Impact");
        GameObject deathFx = SavePrefab(MakeBurst("FX_EnemyDeath", new Color(1f, 0.45f, 0.1f), 45, 0.7f, 3f, 8f, 0.12f, 0.3f, 0.5f, 180f), "FX_EnemyDeath");
        GameObject explosionFx = SavePrefab(MakeBurst("FX_CoreExplosion", new Color(0.4f, 0.9f, 1f), 120, 1.4f, 5f, 14f, 0.2f, 0.6f, 0.2f, 180f), "FX_CoreExplosion");

        // ---------- level ----------
        var level = new GameObject("Level");
        var props = new GameObject("Props (physics)");
        var doors = new GameObject("Doors");
        var triggers = new GameObject("Trigger Zones");

        BuildYard(level.transform, props.transform);
        BuildWarehouse(level.transform, props.transform);
        BuildCoreRoom(level.transform);

        // doors sit in the gaps of the walls at z = 40 and z = 75
        Door door1 = MakeDoor("Door_Yard_Warehouse", new Vector3(0, 0, 40), true, doors.transform);
        Door door2 = MakeDoor("Door_Warehouse_Core", new Vector3(0, 0, 75), false, doors.transform);

        // ---------- NavMesh ----------
        var surface = level.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        string navPath = "Assets/Scenes/CA2_Main/NavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);

        // ---------- Prefabs: enemies, pickups, player ----------
        GameObject dronePrefab = SavePrefab(MakeEnemy("Enemy_Drone", Mats["Enemy"], 1f, 3, 4.5f, 8, deathFx), "Enemy_Drone");
        GameObject hunterPrefab = SavePrefab(MakeEnemy("Enemy_Hunter", Mats["Hunter"], 1.25f, 6, 6f, 12, deathFx), "Enemy_Hunter");
        GameObject healthPrefab = SavePrefab(MakePickup("Pickup_Health", PickupType.Health, 30, Mats["Health"]), "Pickup_Health");
        GameObject ammoPrefab = SavePrefab(MakePickup("Pickup_Ammo", PickupType.Ammo, 24, Mats["Ammo"]), "Pickup_Ammo");
        GameObject playerPrefab = SavePrefab(MakePlayer(impactFx), "Player");

        // ---------- place the player, enemies and pickups ----------
        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        player.transform.position = new Vector3(0, 0.1f, 4f);

        var enemies = new GameObject("Enemies");
        var routes = new GameObject("Patrol Routes");
        PlacePatrolEnemy(dronePrefab, "Route_A", new[] { new Vector3(-12, 0, 14), new Vector3(-12, 0, 30), new Vector3(-4, 0, 30), new Vector3(-4, 0, 14) }, enemies.transform, routes.transform);
        PlacePatrolEnemy(dronePrefab, "Route_B", new[] { new Vector3(12, 0, 16), new Vector3(12, 0, 34), new Vector3(5, 0, 34) }, enemies.transform, routes.transform);
        PlacePatrolEnemy(dronePrefab, "Route_C", new[] { new Vector3(-8, 0, 36), new Vector3(8, 0, 36), new Vector3(0, 0, 22) }, enemies.transform, routes.transform);

        var pickups = new GameObject("Pickups");
        PlacePrefab(ammoPrefab, new Vector3(-16, 0.8f, 6), pickups.transform);
        PlacePrefab(healthPrefab, new Vector3(16, 0.8f, 30), pickups.transform);
        PlacePrefab(ammoPrefab, new Vector3(-12, 0.8f, 44), pickups.transform);
        PlacePrefab(healthPrefab, new Vector3(12, 0.8f, 44), pickups.transform);
        PlacePrefab(ammoPrefab, new Vector3(-10, 0.8f, 72), pickups.transform);
        PlacePrefab(healthPrefab, new Vector3(10, 0.8f, 72), pickups.transform);
        // the reactor room supplies respawn, so the player can never run out of ammo in the final fight
        PlacePrefab(ammoPrefab, new Vector3(-9, 0.8f, 79), pickups.transform).GetComponent<Pickup>().RespawnTime = 8f;
        PlacePrefab(ammoPrefab, new Vector3(9, 0.8f, 79), pickups.transform).GetComponent<Pickup>().RespawnTime = 8f;
        PlacePrefab(healthPrefab, new Vector3(-11, 0.8f, 98), pickups.transform);
        PlacePrefab(healthPrefab, new Vector3(11, 0.8f, 98), pickups.transform);

        // ---------- reactor core (mission objective) ----------
        ReactorCore core = MakeCore(explosionFx);

        // ---------- trigger zones ----------
        MakeObjectiveZone("Zone_Yard", new Vector3(0, 1.5f, 6), new Vector3(30, 3, 6), "Get through the yard to the warehouse door",
            "Security drones patrol the yard", triggers.transform);

        var wave1 = MakeSpawnTrigger("Trigger_Warehouse_Wave", new Vector3(0, 1.5f, 47), new Vector3(28, 3, 4), dronePrefab,
            new[] { new Vector3(-11, 0, 68), new Vector3(11, 0, 68), new Vector3(0, 0, 72) }, 1, triggers.transform);
        wave1.LockBehind = door1;
        wave1.OpenWhenCleared = door2;
        wave1.WaveObjective = "Destroy the warehouse drones";
        wave1.ClearedObjective = "Go through the door to the reactor room";
        wave1.ClearedMessage = "Warehouse clear - reactor door unlocked";

        var wave2 = MakeSpawnTrigger("Trigger_Core_Wave", new Vector3(0, 1.5f, 81), new Vector3(22, 3, 4), hunterPrefab,
            new[] { new Vector3(-9, 0, 96), new Vector3(9, 0, 96), new Vector3(-9, 0, 88), new Vector3(9, 0, 88) }, 1, triggers.transform);
        wave2.LockBehind = door2;
        wave2.WaveObjective = "Destroy the hunter drones guarding the core";
        wave2.ClearedObjective = "Destroy the reactor core";
        wave2.ClearedMessage = "Core shield is down - shoot the core!";
        wave2.CoreToUnlock = core;

        // ---------- UI and game manager ----------
        BuildUI();

        // ---------- ambient audio and post-processing ----------
        var ambience = new GameObject("Ambience").AddComponent<AudioSource>();
        ambience.clip = Clip("amb_facility_loop");
        ambience.loop = true;
        ambience.playOnAwake = true;
        ambience.volume = 0.35f;
        BuildPostProcessing();

        // ---------- save ----------
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("CA2 level built and saved to " + ScenePath);
    }

    // Global post-processing volume: bloom on the emissive lights, ACES colour grading,
    // ambient occlusion in the corners and a vignette to focus the view.
    static void BuildPostProcessing()
    {
        string path = "Assets/_Project/PostProcessProfile_CA2.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = profile.AddSettings<Bloom>();
        bloom.intensity.Override(2f);
        bloom.threshold.Override(1f);
        bloom.softKnee.Override(0.6f);

        var grading = profile.AddSettings<ColorGrading>();
        grading.tonemapper.Override(Tonemapper.ACES);
        grading.postExposure.Override(0.25f);
        grading.saturation.Override(18f);
        grading.contrast.Override(6f);

        var ao = profile.AddSettings<AmbientOcclusion>();
        ao.intensity.Override(0.35f);

        var vignette = profile.AddSettings<Vignette>();
        vignette.intensity.Override(0.25f);
        vignette.smoothness.Override(0.4f);

        foreach (var setting in profile.settings) AssetDatabase.AddObjectToAsset(setting, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volumeGo = new GameObject("PostProcessVolume");
        var volume = volumeGo.AddComponent<PostProcessVolume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    // =====================================================================
    // LEVEL GEOMETRY
    // =====================================================================

    // Zone 1: open yard, z 0..40
    static void BuildYard(Transform level, Transform props)
    {
        var zone = new GameObject("Zone1_Yard").transform;
        zone.SetParent(level);
        Block("Floor", new Vector3(0, -0.5f, 20), new Vector3(42, 1, 42), Mats["Ground"], zone);
        Block("Wall_W", new Vector3(-21, 3, 20), new Vector3(1, 6, 42), Mats["Wall"], zone);
        Block("Wall_E", new Vector3(21, 3, 20), new Vector3(1, 6, 42), Mats["Wall"], zone);
        Block("Wall_S", new Vector3(0, 3, -0.5f), new Vector3(42, 6, 1), Mats["Wall"], zone);
        // north wall with a 4 m gap for the door
        Block("Wall_N_L", new Vector3(-11.5f, 3, 40), new Vector3(19, 6, 1), Mats["Wall"], zone);
        Block("Wall_N_R", new Vector3(11.5f, 3, 40), new Vector3(19, 6, 1), Mats["Wall"], zone);
        Block("Wall_N_Top", new Vector3(0, 5.5f, 40), new Vector3(4, 1, 1), Mats["Wall"], zone);

        // cover: concrete blocks and containers (static, part of the NavMesh)
        Block("Container_1", new Vector3(-8, 1.25f, 20), new Vector3(3, 2.5f, 7), Mats["Container"], zone);
        Block("Container_2", new Vector3(8, 1.25f, 24), new Vector3(7, 2.5f, 3), Mats["Container2"], zone);
        Block("Barrier_1", new Vector3(0, 0.6f, 12), new Vector3(5, 1.2f, 1), Mats["Concrete"], zone);
        Block("Barrier_2", new Vector3(-14, 0.6f, 32), new Vector3(1, 1.2f, 5), Mats["Concrete"], zone);
        Block("Barrier_3", new Vector3(15, 0.6f, 10), new Vector3(4, 1.2f, 1), Mats["Concrete"], zone);
        Block("Tower", new Vector3(16, 3, 36), new Vector3(3, 6, 3), Mats["Wall"], zone);

        // shootable crates and barrels (Rigidbodies, pushed by the gun)
        Crate(new Vector3(-3, 0.5f, 16), props);
        Crate(new Vector3(-3, 1.5f, 16), props);
        Crate(new Vector3(4, 0.5f, 8), props);
        Crate(new Vector3(-17, 0.5f, 22), props);
        Barrel(new Vector3(6, 0.6f, 16), props);
        Barrel(new Vector3(-6, 0.6f, 34), props);
        Barrel(new Vector3(17, 0.6f, 18), props);

        Lamp(new Vector3(-18, 0, 38), zone);
        Lamp(new Vector3(18, 0, 2), zone);

        // cartoon trees and bushes
        MakeTree(new Vector3(-17, 0, 12), 1f, zone);
        MakeTree(new Vector3(18, 0, 27), 1.15f, zone);
        MakeTree(new Vector3(-10, 0, 2.5f), 0.85f, zone);
        MakeTree(new Vector3(9, 0, 36), 0.9f, zone);
        MakeBush(new Vector3(-19, 0, 26), zone);
        MakeBush(new Vector3(19, 0, 7), zone);
        MakeBush(new Vector3(5, 0, 38.5f), zone);
        MakeBush(new Vector3(-5, 0, 38.5f), zone);
        MakeBush(new Vector3(-3, 0, 1.5f), zone);
        MakePipe(new Vector3(-20.3f, 4.4f, 1), new Vector3(-20.3f, 4.4f, 39), 0.22f, Mats["PipeB"], zone);
    }

    // Zone 2: warehouse, z 40..75, roofed and darker
    static void BuildWarehouse(Transform level, Transform props)
    {
        var zone = new GameObject("Zone2_Warehouse").transform;
        zone.SetParent(level);
        Block("Floor", new Vector3(0, -0.5f, 57.5f), new Vector3(32, 1, 35), Mats["Floor"], zone);
        Block("Wall_W", new Vector3(-16, 3, 57.5f), new Vector3(1, 6, 35), Mats["Metal"], zone);
        Block("Wall_E", new Vector3(16, 3, 57.5f), new Vector3(1, 6, 35), Mats["Metal"], zone);
        Block("Wall_N_L", new Vector3(-9, 3, 75), new Vector3(14, 6, 1), Mats["Metal"], zone);
        Block("Wall_N_R", new Vector3(9, 3, 75), new Vector3(14, 6, 1), Mats["Metal"], zone);
        Block("Wall_N_Top", new Vector3(0, 5.5f, 75), new Vector3(4, 1, 1), Mats["Metal"], zone);
        Block("Roof", new Vector3(0, 6.25f, 57.5f), new Vector3(32, 0.5f, 35), Mats["Metal"], zone, false);

        // shelving rows for cover
        Block("Shelf_1", new Vector3(-8, 1.5f, 54), new Vector3(2, 3, 8), Mats["Shelf"], zone);
        Block("Shelf_2", new Vector3(8, 1.5f, 54), new Vector3(2, 3, 8), Mats["Shelf"], zone);
        Block("Shelf_3", new Vector3(-4, 1.5f, 65), new Vector3(8, 3, 2), Mats["Shelf"], zone);
        Block("Shelf_4", new Vector3(9, 1.5f, 66), new Vector3(2, 3, 6), Mats["Shelf"], zone);
        Block("Pillar_1", new Vector3(-12, 3, 60), new Vector3(1, 6, 1), Mats["Concrete"], zone);
        Block("Pillar_2", new Vector3(12, 3, 60), new Vector3(1, 6, 1), Mats["Concrete"], zone);

        Crate(new Vector3(2, 0.5f, 58), props);
        Crate(new Vector3(3.1f, 0.5f, 58.2f), props);
        Crate(new Vector3(2.5f, 1.5f, 58.1f), props);
        Barrel(new Vector3(-13, 0.6f, 70), props);
        Barrel(new Vector3(13, 0.6f, 48), props);

        PointLight(new Vector3(-8, 5.2f, 48), new Color(1f, 0.85f, 0.6f), 16f, 2.2f, zone);
        PointLight(new Vector3(8, 5.2f, 60), new Color(1f, 0.85f, 0.6f), 16f, 2.2f, zone);
        AlarmLight(new Vector3(0, 5.2f, 70), zone);   // pulsing red alarm light

        MakePipe(new Vector3(-15.3f, 4.8f, 41), new Vector3(-15.3f, 4.8f, 74), 0.28f, Mats["PipeA"], zone);
        MakePipe(new Vector3(-15.3f, 4.1f, 41), new Vector3(-15.3f, 4.1f, 74), 0.18f, Mats["PipeB"], zone);
        MakePipe(new Vector3(15.3f, 4.6f, 41), new Vector3(15.3f, 4.6f, 74), 0.28f, Mats["PipeB"], zone);
        for (int i = 0; i < 3; i++)
        {
            float z = 46 + i * 11;
            var fixture = RBox("CeilingLight", new Vector3(0, 5.85f, z), new Vector3(3f, 0.25f, 0.6f), Mats["Bulb"], zone, false);
            fixture.isStatic = true;
        }
    }

    // Zone 3: reactor room, z 75..100
    static void BuildCoreRoom(Transform level)
    {
        var zone = new GameObject("Zone3_CoreRoom").transform;
        zone.SetParent(level);
        Block("Floor", new Vector3(0, -0.5f, 88), new Vector3(26, 1, 26), Mats["Floor"], zone);
        Block("Wall_W", new Vector3(-13, 3, 88), new Vector3(1, 6, 26), Mats["Metal"], zone);
        Block("Wall_E", new Vector3(13, 3, 88), new Vector3(1, 6, 26), Mats["Metal"], zone);
        Block("Wall_N", new Vector3(0, 3, 100.5f), new Vector3(26, 6, 1), Mats["Metal"], zone);
        Block("Roof", new Vector3(0, 6.25f, 88), new Vector3(26, 0.5f, 26), Mats["Metal"], zone, false);
        Block("Core_Platform", new Vector3(0, 0.25f, 93), new Vector3(6, 0.5f, 6), Mats["Concrete"], zone);
        Block("Cover_L", new Vector3(-6, 0.75f, 84), new Vector3(3, 1.5f, 1), Mats["Concrete"], zone);
        Block("Cover_R", new Vector3(6, 0.75f, 84), new Vector3(3, 1.5f, 1), Mats["Concrete"], zone);
        Block("Cover_M", new Vector3(0, 0.75f, 87), new Vector3(1, 1.5f, 3), Mats["Concrete"], zone);

        PointLight(new Vector3(0, 5f, 93), new Color(0.3f, 0.9f, 1f), 18f, 3f, zone);
        AlarmLight(new Vector3(-9, 5f, 80), zone);
        AlarmLight(new Vector3(9, 5f, 80), zone);

        for (int i = 0; i < 4; i++)
        {
            float x = i < 2 ? -12.3f : 12.3f;
            float z = i % 2 == 0 ? 80f : 97f;
            MakePipe(new Vector3(x, 0, z), new Vector3(x, 6, z), 0.3f, i % 2 == 0 ? Mats["PipeA"] : Mats["PipeB"], zone);
        }
        MakePipe(new Vector3(-12.3f, 5f, 76), new Vector3(-12.3f, 5f, 100), 0.22f, Mats["PipeB"], zone);
        MakePipe(new Vector3(12.3f, 5f, 76), new Vector3(12.3f, 5f, 100), 0.22f, Mats["PipeA"], zone);
    }

    // red light that pulses, with a visible lamp
    static void AlarmLight(Vector3 pos, Transform parent)
    {
        var lamp = Part(PrimitiveType.Sphere, "AlarmLamp", parent, pos + Vector3.up * 0.5f, new Vector3(0.6f, 0.35f, 0.6f), Mats["Alarm"]);
        var light = new GameObject("Alarm Light").AddComponent<Light>();
        light.transform.SetParent(parent);
        light.transform.position = pos;
        light.type = LightType.Point;
        light.color = new Color(1f, 0.3f, 0.2f);
        light.range = 14f;
        light.shadows = LightShadows.None;
        var pulse = light.gameObject.AddComponent<Pulse>();
        pulse.TargetLight = light;
        pulse.LightMin = 0.3f;
        pulse.LightMax = 3f;
        pulse.Speed = 4f;
    }

    // a rounded box (cartoon style) with a box collider; walls also get a trim and a base strip
    static GameObject Block(string name, Vector3 pos, Vector3 size, Material mat, Transform parent, bool castShadows = true)
    {
        var go = RBox(name, pos, size, mat, parent, true);
        if (!castShadows) go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.isStatic = true;
        if (name.StartsWith("Wall") && size.y >= 5f)
        {
            var trim = RBox("Trim", Vector3.zero, new Vector3(size.x + 0.25f, 0.45f, size.z + 0.25f), Mats["Trim"], go.transform, false);
            trim.transform.localPosition = new Vector3(0, size.y * 0.5f - 0.2f, 0);
            var strip = RBox("BaseStrip", Vector3.zero, new Vector3(size.x + 0.15f, 0.55f, size.z + 0.15f), Mats["Trim2"], go.transform, false);
            strip.transform.localPosition = new Vector3(0, -size.y * 0.5f + 0.27f, 0);
            trim.isStatic = strip.isStatic = true;
        }
        return go;
    }

    // rounded box mesh object; the mesh is built by RoundedMesh and saved as an asset
    static GameObject RBox(string name, Vector3 pos, Vector3 size, Material mat, Transform parent, bool collider, float radius = -1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = parent != null && pos == Vector3.zero ? parent.position : pos;
        if (radius < 0f) radius = Mathf.Clamp(Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.25f, 0.02f, 0.22f);
        go.AddComponent<MeshFilter>().sharedMesh = RoundedMesh.Box(size, radius);
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    // a primitive with its collider removed, placed in local space (used for model details)
    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3? localEuler = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (localEuler.HasValue) go.transform.localRotation = Quaternion.Euler(localEuler.Value);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // a rounded box detail in local space (no collider)
    static GameObject RPart(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, Vector3? localEuler = null)
    {
        var go = RBox(name, Vector3.zero, size, mat, parent, false);
        go.transform.localPosition = localPos;
        if (localEuler.HasValue) go.transform.localRotation = Quaternion.Euler(localEuler.Value);
        return go;
    }

    static void Crate(Vector3 pos, Transform parent)
    {
        var go = RBox("Crate", pos, Vector3.one, Mats["Crate"], parent, true, 0.12f);
        RPart("Band_Top", go.transform, new Vector3(0, 0.3f, 0), new Vector3(1.05f, 0.14f, 1.05f), Mats["CrateBand"]);
        RPart("Band_Bottom", go.transform, new Vector3(0, -0.3f, 0), new Vector3(1.05f, 0.14f, 1.05f), Mats["CrateBand"]);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2f;
    }

    static void Barrel(Vector3 pos, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Barrel";
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(0.8f, 0.6f, 0.8f);
        go.GetComponent<Renderer>().sharedMaterial = Mats["Barrel"];
        Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
        go.AddComponent<MeshCollider>().convex = true;
        Part(PrimitiveType.Cylinder, "Ring_Top", go.transform, new Vector3(0, 0.6f, 0), new Vector3(1.08f, 0.06f, 1.08f), Mats["BarrelBand"]);
        Part(PrimitiveType.Cylinder, "Ring_Bottom", go.transform, new Vector3(0, -0.6f, 0), new Vector3(1.08f, 0.06f, 1.08f), Mats["BarrelBand"]);
        Part(PrimitiveType.Cylinder, "Lid", go.transform, new Vector3(0, 1.0f, 0), new Vector3(0.6f, 0.04f, 0.6f), Mats["BarrelBand"]);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 3f;
    }

    static void Lamp(Vector3 pos, Transform parent)
    {
        Block("LampPost", pos + new Vector3(0, 2.5f, 0), new Vector3(0.3f, 5f, 0.3f), Mats["Trim"], parent);
        var arm = RBox("LampArm", pos + new Vector3(0, 5f, 0.4f), new Vector3(0.2f, 0.2f, 1f), Mats["Trim"], parent, false);
        arm.isStatic = true;
        var bulb = Part(PrimitiveType.Sphere, "Bulb", parent, pos + new Vector3(0, 4.8f, 0.8f), Vector3.one * 0.45f, Mats["Bulb"]);
        bulb.isStatic = true;
        PointLight(pos + new Vector3(0, 4.6f, 0.8f), new Color(1f, 0.85f, 0.55f), 14f, 1.8f, parent);
    }

    // cartoon tree: trunk and a cluster of round leaf balls
    static void MakeTree(Vector3 pos, float size, Transform parent)
    {
        var tree = new GameObject("Tree").transform;
        tree.SetParent(parent);
        tree.position = pos;
        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Trunk";
        trunk.transform.SetParent(tree, false);
        trunk.transform.localPosition = new Vector3(0, 1.4f * size, 0);
        trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f) * size;
        trunk.GetComponent<Renderer>().sharedMaterial = Mats["Trunk"];
        trunk.isStatic = true;
        var leafA = Part(PrimitiveType.Sphere, "Leaves", tree, new Vector3(0, 3.4f, 0) * size, new Vector3(2.6f, 2.3f, 2.6f) * size, Mats["Leaves"]);
        var leafB = Part(PrimitiveType.Sphere, "Leaves", tree, new Vector3(0.9f, 2.9f, 0.4f) * size, new Vector3(1.6f, 1.5f, 1.6f) * size, Mats["Leaves2"]);
        var leafC = Part(PrimitiveType.Sphere, "Leaves", tree, new Vector3(-0.8f, 3.0f, -0.5f) * size, new Vector3(1.7f, 1.5f, 1.7f) * size, Mats["Leaves2"]);
        var leafD = Part(PrimitiveType.Sphere, "Leaves", tree, new Vector3(0.1f, 4.4f, -0.2f) * size, new Vector3(1.5f, 1.3f, 1.5f) * size, Mats["Leaves"]);
        foreach (var l in new[] { leafA, leafB, leafC, leafD }) { var h = l.AddComponent<Hover>(); h.BobHeight = 0.05f; h.BobSpeed = 1.2f; h.SwayAngle = 2f; }
    }

    static void MakeBush(Vector3 pos, Transform parent)
    {
        var bush = new GameObject("Bush").transform;
        bush.SetParent(parent);
        bush.position = pos;
        Part(PrimitiveType.Sphere, "Ball", bush, new Vector3(0, 0.5f, 0), new Vector3(1.6f, 1.2f, 1.6f), Mats["Leaves2"]);
        Part(PrimitiveType.Sphere, "Ball", bush, new Vector3(0.7f, 0.4f, 0.2f), new Vector3(1.1f, 0.9f, 1.1f), Mats["Leaves"]);
        Part(PrimitiveType.Sphere, "Ball", bush, new Vector3(-0.6f, 0.35f, -0.3f), new Vector3(1.0f, 0.8f, 1.0f), Mats["Leaves"]);
    }

    // pipe along a wall, with brackets
    static void MakePipe(Vector3 from, Vector3 to, float radius, Material mat, Transform parent)
    {
        Vector3 mid = (from + to) * 0.5f;
        float length = Vector3.Distance(from, to);
        var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pipe.name = "Pipe";
        Object.DestroyImmediate(pipe.GetComponent<Collider>());
        pipe.transform.SetParent(parent);
        pipe.transform.position = mid;
        pipe.transform.up = (to - from).normalized;
        pipe.transform.localScale = new Vector3(radius * 2, length * 0.5f, radius * 2);
        pipe.GetComponent<Renderer>().sharedMaterial = mat;
        int brackets = Mathf.Max(2, Mathf.RoundToInt(length / 6f));
        for (int i = 0; i <= brackets; i++)
        {
            Vector3 p = Vector3.Lerp(from, to, (float)i / brackets);
            var b = RBox("Bracket", p, new Vector3(radius * 3f, radius * 3f, radius * 3f), Mats["Trim"], parent, false);
            b.transform.up = (to - from).normalized;
        }
    }

    static void PointLight(Vector3 pos, Color color, float range, float intensity, Transform parent)
    {
        var go = new GameObject("Point Light");
        go.transform.SetParent(parent);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
    }

    static Door MakeDoor(string name, Vector3 pos, bool openOnEnter, Transform parent)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0, 1.5f, 0);
        trigger.size = new Vector3(6, 3, 8);

        var panel = RBox("DoorPanel", Vector3.zero, new Vector3(4, 5, 0.4f), openOnEnter ? Mats["Door"] : Mats["DoorLocked"], root.transform, true, 0.15f);
        panel.transform.localPosition = new Vector3(0, 2.5f, 0);
        RPart("Stripe", panel.transform, new Vector3(0, 0, 0), new Vector3(3.4f, 0.3f, 0.5f), Mats["Trim2"]);
        RPart("Light", panel.transform, new Vector3(0, 1.8f, 0), new Vector3(1.2f, 0.25f, 0.5f), openOnEnter ? Mats["Health"] : Mats["Alarm"]);
        var obstacle = panel.AddComponent<NavMeshObstacle>();
        obstacle.carving = true;
        obstacle.size = new Vector3(4, 5, 0.4f);

        // door frame
        RPart("Frame_L", root.transform, new Vector3(-2.2f, 2.6f, 0), new Vector3(0.4f, 5.2f, 1.2f), Mats["Trim"]);
        RPart("Frame_R", root.transform, new Vector3(2.2f, 2.6f, 0), new Vector3(0.4f, 5.2f, 1.2f), Mats["Trim"]);

        root.AddComponent<AudioSource>().playOnAwake = false;
        var door = root.AddComponent<Door>();
        door.DoorPanel = panel.transform;
        door.OpenOnPlayerEnter = openOnEnter;
        door.OpenOffset = new Vector3(0, 4.6f, 0);
        door.DoorSound = Clip("sfx_door");
        return door;
    }

    static void MakeObjectiveZone(string name, Vector3 pos, Vector3 size, string objective, string message, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;
        var zone = go.AddComponent<ObjectiveZone>();
        zone.Objective = objective;
        zone.Message = message;
    }

    static EnemySpawnTrigger MakeSpawnTrigger(string name, Vector3 pos, Vector3 size, GameObject enemyPrefab, Vector3[] points, int perPoint, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = size;

        var spawnPoints = new Transform[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var p = new GameObject("SpawnPoint_" + (i + 1)).transform;
            p.SetParent(go.transform);
            p.position = points[i];
            p.rotation = Quaternion.LookRotation(Vector3.back);
            spawnPoints[i] = p;
        }

        var trigger = go.AddComponent<EnemySpawnTrigger>();
        trigger.EnemyPrefab = enemyPrefab;
        trigger.SpawnPoints = spawnPoints;
        trigger.EnemiesPerPoint = perPoint;
        return trigger;
    }

    static ReactorCore MakeCore(GameObject explosionFx)
    {
        var root = new GameObject("ReactorCore");
        root.transform.position = new Vector3(0, 0.5f, 93);
        root.AddComponent<AudioSource>().playOnAwake = false;

        var baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        baseCyl.name = "Base";
        baseCyl.transform.SetParent(root.transform);
        baseCyl.transform.localPosition = new Vector3(0, 0.5f, 0);
        baseCyl.transform.localScale = new Vector3(2.8f, 0.5f, 2.8f);
        baseCyl.GetComponent<Renderer>().sharedMaterial = Mats["Trim"];
        Part(PrimitiveType.Cylinder, "BaseRing", root.transform, new Vector3(0, 1.0f, 0), new Vector3(3.0f, 0.08f, 3.0f), Mats["Trim2"]);
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f * Mathf.Deg2Rad;
            var pylon = RPart("Pylon_" + i, root.transform, new Vector3(Mathf.Cos(a) * 1.6f, 2.0f, Mathf.Sin(a) * 1.6f), new Vector3(0.35f, 2.4f, 0.35f), Mats["Trim"]);
            RPart("PylonLight", pylon.transform, new Vector3(0, 1.0f, 0), new Vector3(0.4f, 0.3f, 0.4f), Mats["Core"]);
        }

        var spin = new GameObject("Spinner").transform;
        spin.SetParent(root.transform);
        spin.localPosition = new Vector3(0, 2.4f, 0);

        var coreBall = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coreBall.name = "Core";
        coreBall.transform.SetParent(spin);
        coreBall.transform.localPosition = Vector3.zero;
        coreBall.transform.localScale = Vector3.one * 1.8f;
        var coreMat = new Material(Mats["Core"]);   // instance so the colour can change at runtime
        coreBall.GetComponent<Renderer>().sharedMaterial = coreMat;
        var pulse = coreBall.AddComponent<Pulse>();
        pulse.ScaleAmount = 0.08f;
        pulse.Speed = 4f;

        for (int i = 0; i < 3; i++)
        {
            var ring = Part(PrimitiveType.Cylinder, "Ring_" + i, spin, Vector3.zero, new Vector3(2.8f, 0.03f, 2.8f), Mats["Trim2"], new Vector3(i * 60f, 0, 35f));
            ring.AddComponent<Spin>().DegreesPerSecond = new Vector3(0, 60f + i * 30f, 0);
        }

        var shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shield.name = "Shield";
        shield.transform.SetParent(root.transform);
        shield.transform.localPosition = new Vector3(0, 2.4f, 0);
        shield.transform.localScale = Vector3.one * 4.2f;
        shield.GetComponent<Renderer>().sharedMaterial = Mats["Shield"];
        var shieldPulse = shield.AddComponent<Pulse>();
        shieldPulse.ScaleAmount = 0.03f;
        shieldPulse.Speed = 2f;

        var core = root.AddComponent<ReactorCore>();
        core.Shield = shield;
        core.SpinningPart = spin;
        core.CoreRenderer = coreBall.GetComponent<Renderer>();
        core.ExplosionEffectPrefab = explosionFx;
        core.HitSound = Clip("sfx_core_hit");
        core.ExplodeSound = Clip("sfx_core_explode");

        var light = new GameObject("CoreGlow").AddComponent<Light>();
        light.transform.SetParent(root.transform);
        light.transform.localPosition = new Vector3(0, 2.4f, 0);
        light.type = LightType.Point;
        light.color = new Color(0.3f, 0.9f, 1f);
        light.range = 12f;
        light.intensity = 3f;
        var lightPulse = light.gameObject.AddComponent<Pulse>();
        lightPulse.TargetLight = light;
        lightPulse.LightMin = 2f;
        lightPulse.LightMax = 4f;
        return core;
    }

    // =====================================================================
    // PREFABS
    // =====================================================================

    static GameObject MakePlayer(GameObject impactFx)
    {
        var player = new GameObject("Player");
        player.tag = "Player";
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0, 0.9f, 0);

        var camGo = new GameObject("PlayerCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform);
        camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 72f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<AudioSource>().playOnAwake = false;
        var shake = camGo.AddComponent<CameraShake>();

        // the holder sways and bobs; the gun model inside it kicks back on each shot
        var holder = new GameObject("WeaponHolder").transform;
        holder.SetParent(camGo.transform);
        holder.localPosition = new Vector3(0.32f, -0.32f, 0.62f);
        var sway = holder.gameObject.AddComponent<WeaponSway>();
        sway.Body = cc;

        // cartoon blaster built from rounded parts
        var gunModel = new GameObject("GunModel").transform;
        gunModel.SetParent(holder);
        gunModel.localPosition = Vector3.zero;
        gunModel.localScale = Vector3.one * 0.62f;
        GunPart(RPart("Body", gunModel, new Vector3(0, 0, 0), new Vector3(0.17f, 0.19f, 0.5f), Mats["Gun"]));
        GunPart(RPart("TopRail", gunModel, new Vector3(0, 0.12f, -0.02f), new Vector3(0.09f, 0.07f, 0.38f), Mats["GunAccent"]));
        GunPart(RPart("Stock", gunModel, new Vector3(0, -0.01f, -0.3f), new Vector3(0.13f, 0.15f, 0.18f), Mats["Gun"]));
        GunPart(RPart("Grip", gunModel, new Vector3(0, -0.16f, -0.1f), new Vector3(0.1f, 0.2f, 0.11f), Mats["GunAccent"], new Vector3(-15, 0, 0)));
        GunPart(RPart("Cell_L", gunModel, new Vector3(-0.09f, 0, 0.04f), new Vector3(0.04f, 0.09f, 0.16f), Mats["GunLight"]));
        GunPart(RPart("Cell_R", gunModel, new Vector3(0.09f, 0, 0.04f), new Vector3(0.04f, 0.09f, 0.16f), Mats["GunLight"]));
        GunPart(Part(PrimitiveType.Cylinder, "Barrel", gunModel, new Vector3(0, 0.02f, 0.36f), new Vector3(0.08f, 0.13f, 0.08f), Mats["Gun"], new Vector3(90, 0, 0)));
        GunPart(Part(PrimitiveType.Cylinder, "MuzzleRing", gunModel, new Vector3(0, 0.02f, 0.49f), new Vector3(0.12f, 0.025f, 0.12f), Mats["GunAccent"], new Vector3(90, 0, 0)));
        GunPart(Part(PrimitiveType.Sphere, "Sight", gunModel, new Vector3(0, 0.18f, 0.1f), Vector3.one * 0.05f, Mats["Alarm"]));

        var flash = MakeBurst("MuzzleFlash", new Color(1f, 0.85f, 0.4f), 10, 0.06f, 0.5f, 2f, 0.12f, 0.28f, 0f, 15f);
        flash.transform.SetParent(gunModel);
        flash.transform.localPosition = new Vector3(0, 0.02f, 0.56f);
        flash.transform.localRotation = Quaternion.identity;
        var flashMain = flash.GetComponent<ParticleSystem>().main;
        flashMain.simulationSpace = ParticleSystemSimulationSpace.Local;

        var gun = camGo.AddComponent<Gun>();
        gun.MuzzleFlash = flash.GetComponent<ParticleSystem>();
        gun.ImpactEffectPrefab = impactFx;
        gun.GunModel = gunModel;
        gun.Shake = shake;
        gun.ShootSound = Clip("sfx_shoot");
        gun.ReloadSound = Clip("sfx_reload");
        gun.EmptySound = Clip("sfx_empty");

        // post-processing: the camera renders through a Post-process Layer (Post Processing package)
        var ppLayer = camGo.AddComponent<PostProcessLayer>();
        var ppResources = AssetDatabase.LoadAssetAtPath<PostProcessResources>("Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset");
        if (ppResources != null) ppLayer.Init(ppResources);
        else Debug.LogWarning("Post Processing resources not found - check the Post Processing package is installed.");
        ppLayer.volumeLayer = ~0;
        ppLayer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;

        var controller = player.AddComponent<FPSPlayerController>();
        controller.PlayerCamera = camGo.transform;
        return player;
    }

    // gun parts do not cast shadows and use a thinner outline
    static void GunPart(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // cartoon hover drone: round body, glowing visor, antenna, thrusters and a spinning ring
    static GameObject MakeEnemy(string name, Material bodyMat, float scale, int health, float chaseSpeed, int damage, GameObject deathFx)
    {
        var root = new GameObject(name);
        var col = root.AddComponent<CapsuleCollider>();
        col.height = 2f * scale;
        col.radius = 0.55f * scale;
        col.center = new Vector3(0, 1f * scale, 0);
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;   // the NavMeshAgent moves it; physics takes over when it dies
        rb.mass = 5f;

        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.5f * scale;
        agent.height = 2f * scale;
        agent.angularSpeed = 300f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.5f;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        visual.localPosition = new Vector3(0, 1.1f * scale, 0);
        visual.localScale = Vector3.one * scale;
        visual.gameObject.AddComponent<Hover>();

        var body = Part(PrimitiveType.Sphere, "Body", visual, Vector3.zero, Vector3.one * 1.1f, bodyMat);
        Part(PrimitiveType.Sphere, "Cap", visual, new Vector3(0, 0.4f, -0.05f), new Vector3(0.8f, 0.45f, 0.8f), Mats["EnemyDark"]);
        RPart("Visor", visual, new Vector3(0, 0.08f, 0.43f), new Vector3(0.8f, 0.26f, 0.32f), Mats["Visor"]);
        RPart("VisorFrame", visual, new Vector3(0, 0.08f, 0.38f), new Vector3(0.92f, 0.36f, 0.3f), Mats["EnemyDark"]);
        Part(PrimitiveType.Cylinder, "Antenna", visual, new Vector3(0, 0.82f, -0.1f), new Vector3(0.06f, 0.22f, 0.06f), Mats["EnemyDark"]);
        var tip = Part(PrimitiveType.Sphere, "AntennaTip", visual, new Vector3(0, 1.07f, -0.1f), Vector3.one * 0.16f, Mats["Visor"]);
        var tipPulse = tip.AddComponent<Pulse>();
        tipPulse.ScaleAmount = 0.4f;
        tipPulse.Speed = 8f;
        var ring = Part(PrimitiveType.Cylinder, "Ring", visual, new Vector3(0, -0.15f, 0), new Vector3(1.4f, 0.04f, 1.4f), Mats["EnemyDark"]);
        ring.AddComponent<Spin>().DegreesPerSecond = new Vector3(0, 180f, 0);
        foreach (float side in new[] { -1f, 1f })
        {
            Part(PrimitiveType.Capsule, "Thruster", visual, new Vector3(0.66f * side, -0.05f, -0.05f), new Vector3(0.28f, 0.22f, 0.28f), Mats["EnemyDark"]);
            var flame = Part(PrimitiveType.Sphere, "ThrusterGlow", visual, new Vector3(0.66f * side, -0.3f, -0.05f), Vector3.one * 0.2f, Mats["Thruster"]);
            var fp = flame.AddComponent<Pulse>();
            fp.ScaleAmount = 0.3f;
            fp.Speed = 14f;
            if (name.Contains("Hunter"))
                RPart("Horn", visual, new Vector3(0.36f * side, 0.62f, 0f), new Vector3(0.14f, 0.5f, 0.14f), Mats["EnemyDark"], new Vector3(0, 0, -25f * side));
        }

        var src = root.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 1f;
        src.maxDistance = 30f;

        var ai = root.AddComponent<EnemyAI>();
        ai.MaxHealth = health;
        ai.ChaseSpeed = chaseSpeed;
        ai.AttackDamage = damage;
        ai.AttackRange = 1.8f + 0.5f * scale;
        ai.BodyRenderer = body.GetComponent<Renderer>();
        ai.Visual = visual;
        ai.DeathEffectPrefab = deathFx;
        ai.ScoreValue = health * 50;
        ai.AttackSound = Clip("sfx_enemy_attack");
        ai.HitSound = Clip("sfx_enemy_hit");
        ai.DeathSound = Clip("sfx_enemy_death");
        return root;
    }

    static GameObject MakePickup(string name, PickupType type, int amount, Material mat)
    {
        var go = new GameObject(name);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = Vector3.one * 1.3f;   // easy to grab
        if (type == PickupType.Health)
        {
            RPart("Box", go.transform, Vector3.zero, Vector3.one * 0.6f, mat);
            RPart("Cross_H", go.transform, Vector3.zero, new Vector3(0.66f, 0.16f, 0.4f), Mats["White"]);
            RPart("Cross_V", go.transform, Vector3.zero, new Vector3(0.16f, 0.66f, 0.4f), Mats["White"]);
        }
        else
        {
            Part(PrimitiveType.Cylinder, "Canister", go.transform, Vector3.zero, new Vector3(0.4f, 0.32f, 0.4f), mat);
            Part(PrimitiveType.Cylinder, "Cap", go.transform, new Vector3(0, 0.36f, 0), new Vector3(0.3f, 0.06f, 0.3f), Mats["Trim"]);
            Part(PrimitiveType.Cylinder, "Glow", go.transform, Vector3.zero, new Vector3(0.43f, 0.08f, 0.43f), Mats["GunLight"]);
        }
        var p = go.AddComponent<Pickup>();
        p.Type = type;
        p.Amount = amount;
        p.PickupSound = Clip("sfx_pickup");
        return go;
    }

    static GameObject MakeBurst(string name, Color color, int count, float lifetime, float speedMin, float speedMax,
                                float sizeMin, float sizeMax, float gravity, float coneAngle)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = name != "MuzzleFlash";
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = coneAngle >= 180f ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
        shape.angle = Mathf.Min(coneAngle, 89f);
        shape.radius = 0.05f;

        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.3f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = grad;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-ParticleSystem.mat");
        return go;
    }

    static GameObject SavePrefab(GameObject go, string fileName)
    {
        string path = PrefabDir + "/" + fileName + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject PlacePrefab(GameObject prefab, Vector3 pos, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        return go;
    }

    static void PlacePatrolEnemy(GameObject prefab, string routeName, Vector3[] points, Transform enemyParent, Transform routeParent)
    {
        var route = new GameObject(routeName).transform;
        route.SetParent(routeParent);
        for (int i = 0; i < points.Length; i++)
        {
            var p = new GameObject("Location_" + (i + 1)).transform;
            p.SetParent(route);
            p.position = points[i];
        }
        var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        enemy.transform.SetParent(enemyParent);
        enemy.transform.position = points[0];
        enemy.GetComponent<EnemyAI>().PatrolRoute = route;
    }

    // =====================================================================
    // MATERIALS
    // =====================================================================

    static void CreateMaterials()
    {
        Mats.Clear();
        RoundedMesh.ClearCache();
        var lineDark = new Color(0f, 0f, 0.05f, 0.25f);
        Mat("Ground", new Color(0.47f, 0.74f, 0.52f), null, 0f, new Color(0.3f, 0.55f, 0.35f, 0.35f), 4f);
        Mat("Wall", new Color(0.96f, 0.87f, 0.7f), null, 2.5f, new Color(0.75f, 0.62f, 0.45f, 0.5f), 3f);
        Mat("Concrete", new Color(0.8f, 0.83f, 0.9f));
        Mat("Container", new Color(0.96f, 0.45f, 0.38f), null, 2.5f, lineDark, 1f);
        Mat("Container2", new Color(0.35f, 0.62f, 0.98f), null, 2.5f, lineDark, 1f);
        Mat("Floor", new Color(0.45f, 0.5f, 0.66f), null, 0f, new Color(0.3f, 0.34f, 0.48f, 0.6f), 2f);
        Mat("Metal", new Color(0.55f, 0.55f, 0.75f), null, 2.5f, new Color(0.4f, 0.4f, 0.58f, 0.5f), 2.5f);
        Mat("Shelf", new Color(1f, 0.8f, 0.3f));
        Mat("Crate", new Color(0.95f, 0.65f, 0.35f));
        Mat("CrateBand", new Color(0.55f, 0.32f, 0.18f));
        Mat("Barrel", new Color(0.95f, 0.32f, 0.35f));
        Mat("BarrelBand", new Color(1f, 0.82f, 0.25f));
        Mat("Door", new Color(0.35f, 0.85f, 0.5f), new Color(0.05f, 0.25f, 0.1f));
        Mat("DoorLocked", new Color(0.95f, 0.35f, 0.35f), new Color(0.25f, 0.04f, 0.04f));
        Mat("Enemy", new Color(0.98f, 0.38f, 0.32f));
        Mat("Hunter", new Color(0.62f, 0.38f, 0.98f));
        Mat("EnemyDark", new Color(0.25f, 0.27f, 0.38f));
        Mat("Visor", new Color(0.1f, 0.1f, 0.1f), new Color(1f, 0.8f, 0.15f) * 1.4f);
        Mat("Thruster", new Color(0.2f, 0.8f, 1f), new Color(0.2f, 0.8f, 1f) * 1.5f, 0f);
        Mat("Health", new Color(0.3f, 0.9f, 0.45f), new Color(0.05f, 0.35f, 0.12f));
        Mat("Ammo", new Color(1f, 0.8f, 0.2f), new Color(0.3f, 0.2f, 0.02f));
        Mat("White", new Color(1f, 1f, 1f), new Color(0.4f, 0.4f, 0.4f));
        Mat("Gun", new Color(0.24f, 0.27f, 0.4f), null, 1.6f);
        Mat("GunAccent", new Color(1f, 0.58f, 0.2f), null, 1.6f);
        Mat("GunLight", new Color(0.2f, 0.9f, 1f), new Color(0.2f, 0.9f, 1f) * 1.4f, 1.6f);
        Mat("Alarm", new Color(1f, 0.2f, 0.2f), new Color(1f, 0.15f, 0.1f) * 1.5f);
        Mat("Core", new Color(0.3f, 0.9f, 1f), new Color(0f, 0.9f, 1f) * 1.6f);
        Mat("Trim", new Color(0.32f, 0.35f, 0.5f));
        Mat("Trim2", new Color(1f, 0.68f, 0.22f));
        Mat("Trunk", new Color(0.62f, 0.4f, 0.24f));
        Mat("Leaves", new Color(0.4f, 0.85f, 0.38f));
        Mat("Leaves2", new Color(0.28f, 0.7f, 0.4f));
        Mat("Bulb", new Color(1f, 0.9f, 0.6f), new Color(1f, 0.85f, 0.5f) * 1.5f, 0f);
        Mat("PipeA", new Color(1f, 0.55f, 0.25f));
        Mat("PipeB", new Color(0.3f, 0.78f, 0.78f));

        // transparent shield bubble (Standard shader, fade mode)
        string shieldPath = MatDir + "/M_Shield.mat";
        var shield = AssetDatabase.LoadAssetAtPath<Material>(shieldPath);
        if (shield == null) { shield = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(shield, shieldPath); }
        shield.shader = Shader.Find("Standard");
        shield.color = new Color(0.4f, 0.85f, 1f, 0.22f);
        shield.SetFloat("_Glossiness", 0.95f);
        shield.EnableKeyword("_EMISSION");
        shield.SetColor("_EmissionColor", new Color(0.1f, 0.5f, 0.8f) * 0.8f);
        shield.SetFloat("_Mode", 3f);
        shield.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
        shield.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shield.SetInt("_ZWrite", 0);
        shield.DisableKeyword("_ALPHATEST_ON");
        shield.DisableKeyword("_ALPHABLEND_ON");
        shield.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        shield.renderQueue = 3000;
        EditorUtility.SetDirty(shield);
        Mats["Shield"] = shield;
    }

    // cartoon material using the CA2/ToonLit shader
    static Material Mat(string name, Color color, Color? emission = null, float outline = 2.5f, Color? lines = null, float lineSpacing = 2f)
    {
        string path = MatDir + "/M_" + name + ".mat";
        var toon = Shader.Find("CA2/ToonLit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(toon);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = toon;
        mat.SetColor("_Color", color);
        mat.SetColor("_EmissionColor", emission ?? Color.black);
        mat.SetFloat("_OutlineWidth", outline);
        mat.SetColor("_LineColor", lines ?? new Color(0, 0, 0, 0));
        mat.SetFloat("_LineSpacing", lineSpacing);
        EditorUtility.SetDirty(mat);
        Mats[name] = mat;
        return mat;
    }

    // =====================================================================
    // UI
    // =====================================================================

    static readonly Color Accent = new Color(1f, 0.72f, 0.15f);
    static readonly Color PanelDark = new Color(0.04f, 0.05f, 0.07f, 0.88f);

    static Material _textMaterial;

    // TextMeshPro material with a dark outline so text reads on bright backgrounds (cartoon style)
    static Material OutlinedTextMaterial()
    {
        string path = MatDir + "/M_TextOutline.mat";
        AssetDatabase.DeleteAsset(path);
        var font = TMP_Settings.defaultFontAsset;
        var mat = new Material(font.material);
        mat.EnableKeyword("OUTLINE_ON");
        mat.SetFloat("_OutlineWidth", 0.22f);
        mat.SetColor("_OutlineColor", new Color(0.08f, 0.08f, 0.15f, 1f));
        mat.SetFloat("_FaceDilate", 0.12f);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void BuildUI()
    {
        _textMaterial = OutlinedTextMaterial();
        var gmGo = new GameObject("GameManager");
        gmGo.AddComponent<AudioSource>().playOnAwake = false;
        var gm = gmGo.AddComponent<GameManager>();
        gm.PlayerHurtSound = Clip("sfx_player_hurt");
        gm.MissionCompleteSound = Clip("sfx_mission_complete");
        gm.GameOverSound = Clip("sfx_game_over");
        gm.ButtonSound = Clip("sfx_ui_click");

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();

        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        // ---------- HUD ----------
        var hud = Panel("HUDPanel", root, new Color(0, 0, 0, 0));
        hud.GetComponent<Image>().raycastTarget = false;

        var flash = Panel("DamageFlash", hud.transform, new Color(1, 0, 0, 0));
        flash.GetComponent<Image>().raycastTarget = false;

        MakeText("Crosshair", hud.transform, "+", 46, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(60, 60), TextAlignmentOptions.Center);

        // health bar, top left
        var barBg = MakeRect("HealthBarBG", hud.transform, new Vector2(0, 1), new Vector2(40, -40), new Vector2(380, 34));
        barBg.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);
        var fillGo = MakeRect("HealthBarFill", barBg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(372, 26));
        var fill = fillGo.AddComponent<Image>();
        fill.color = new Color(0.2f, 0.85f, 0.35f);
        fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        var healthText = MakeText("HealthText", hud.transform, "HP 100", 28, Color.white, new Vector2(0, 1), new Vector2(40, -80), new Vector2(380, 40), TextAlignmentOptions.Left);

        var objective = MakeText("ObjectiveText", hud.transform, "OBJECTIVE:", 30, Accent, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(1000, 50), TextAlignmentOptions.Center);
        var score = MakeText("ScoreText", hud.transform, "Score 0", 32, Color.white, new Vector2(1, 1), new Vector2(-40, -40), new Vector2(360, 50), TextAlignmentOptions.Right);
        var ammo = MakeText("AmmoText", hud.transform, "12 / 48", 56, Color.white, new Vector2(1, 0), new Vector2(-50, 50), new Vector2(420, 80), TextAlignmentOptions.Right);
        MakeText("AmmoLabel", hud.transform, "AMMO  [R] reload", 22, new Color(1, 1, 1, 0.6f), new Vector2(1, 0), new Vector2(-50, 125), new Vector2(420, 30), TextAlignmentOptions.Right);
        var message = MakeText("MessageText", hud.transform, "", 38, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(1400, 60), TextAlignmentOptions.Center);
        MakeText("PauseHint", hud.transform, "[Esc] pause", 22, new Color(1, 1, 1, 0.5f), new Vector2(0, 0), new Vector2(40, 40), new Vector2(300, 30), TextAlignmentOptions.Left);

        // ---------- pause ----------
        var pause = Panel("PausePanel", root, PanelDark);
        MakeText("Title", pause.transform, "PAUSED", 96, Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1000, 130), TextAlignmentOptions.Center);
        var bResume = MakeButton("ResumeButton", pause.transform, "RESUME", new Vector2(0, 80));
        var bRestart1 = MakeButton("RestartButton", pause.transform, "RESTART", new Vector2(0, -20));
        var bMenu1 = MakeButton("MenuButton", pause.transform, "MAIN MENU", new Vector2(0, -120));
        var bQuit1 = MakeButton("QuitButton", pause.transform, "QUIT", new Vector2(0, -220));

        // ---------- game over ----------
        var over = Panel("GameOverPanel", root, new Color(0.25f, 0.02f, 0.02f, 0.9f));
        MakeText("Title", over.transform, "YOU WERE DESTROYED", 90, new Color(1f, 0.3f, 0.25f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1400, 130), TextAlignmentOptions.Center);
        var overScore = MakeText("ScoreText", over.transform, "Score: 0", 40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(900, 150), TextAlignmentOptions.Center);
        var bRestart2 = MakeButton("RestartButton", over.transform, "TRY AGAIN", new Vector2(0, -60));
        var bMenu2 = MakeButton("MenuButton", over.transform, "MAIN MENU", new Vector2(0, -160));

        // ---------- mission complete ----------
        var win = Panel("MissionCompletePanel", root, new Color(0.02f, 0.12f, 0.16f, 0.92f));
        MakeText("Title", win.transform, "MISSION COMPLETE", 96, new Color(0.35f, 0.95f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(1400, 130), TextAlignmentOptions.Center);
        MakeText("Subtitle", win.transform, "The reactor is down. The facility is safe.", 36, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1400, 60), TextAlignmentOptions.Center);
        var winScore = MakeText("ScoreText", win.transform, "Score: 0", 40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(900, 170), TextAlignmentOptions.Center);
        var bRestart3 = MakeButton("PlayAgainButton", win.transform, "PLAY AGAIN", new Vector2(0, -100));
        var bMenu3 = MakeButton("MenuButton", win.transform, "MAIN MENU", new Vector2(0, -200));

        // ---------- start menu ----------
        var start = Panel("StartPanel", root, PanelDark);
        MakeText("Title", start.transform, "FACILITY LOCKDOWN", 110, Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 280), new Vector2(1600, 140), TextAlignmentOptions.Center);
        MakeText("Subtitle", start.transform, "Fight through the facility and destroy the rogue reactor core", 34, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0, 180), new Vector2(1400, 60), TextAlignmentOptions.Center);
        var bPlay = MakeButton("PlayButton", start.transform, "PLAY", new Vector2(0, 40));
        var bHelp = MakeButton("HelpButton", start.transform, "CONTROLS", new Vector2(0, -60));
        var bQuit2 = MakeButton("QuitButton", start.transform, "QUIT", new Vector2(0, -160));
        MakeText("Credit", start.transform, "Tom McIntyre - Game Prototyping CA2", 22, new Color(1, 1, 1, 0.5f), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(800, 30), TextAlignmentOptions.Center);

        // ---------- help (on top of the start menu) ----------
        var help = Panel("HelpPanel", root, new Color(0.03f, 0.04f, 0.06f, 0.97f));
        MakeText("Title", help.transform, "CONTROLS", 80, Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1000, 110), TextAlignmentOptions.Center);
        MakeText("Controls", help.transform,
            "W A S D  -  move\nMouse  -  look around\nLeft Shift  -  sprint\nSpace  -  jump\nLeft Mouse  -  shoot\nR  -  reload\nEsc  -  pause",
            40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(-300, 40), new Vector2(700, 460), TextAlignmentOptions.Left);
        MakeText("HowToPlay", help.transform,
            "HOW TO PLAY\n\nClear each area of security drones to unlock the next door. Grab green boxes for health and yellow canisters for ammo.\n\nIn the reactor room, defeat the hunter drones to drop the core's shield, then destroy the core.",
            32, new Color(0.85f, 0.9f, 1f), new Vector2(0.5f, 0.5f), new Vector2(380, 40), new Vector2(640, 460), TextAlignmentOptions.TopLeft);
        var bBack = MakeButton("BackButton", help.transform, "BACK", new Vector2(0, -330));

        // ---------- wire buttons to the GameManager ----------
        UnityEventTools.AddPersistentListener(bPlay.onClick, gm.StartGame);
        UnityEventTools.AddBoolPersistentListener(bHelp.onClick, gm.ShowHelp, true);
        UnityEventTools.AddBoolPersistentListener(bBack.onClick, gm.ShowHelp, false);
        UnityEventTools.AddPersistentListener(bResume.onClick, gm.ResumeGame);
        foreach (var b in new[] { bRestart1, bRestart2, bRestart3 }) UnityEventTools.AddPersistentListener(b.onClick, gm.RestartGame);
        foreach (var b in new[] { bMenu1, bMenu2, bMenu3 }) UnityEventTools.AddPersistentListener(b.onClick, gm.BackToMenu);
        foreach (var b in new[] { bQuit1, bQuit2 }) UnityEventTools.AddPersistentListener(b.onClick, gm.QuitGame);

        gm.StartPanel = start;
        gm.HelpPanel = help;
        gm.HUDPanel = hud;
        gm.PausePanel = pause;
        gm.GameOverPanel = over;
        gm.MissionCompletePanel = win;
        gm.HealthText = healthText;
        gm.AmmoText = ammo;
        gm.ObjectiveText = objective;
        gm.ScoreText = score;
        gm.MessageText = message;
        gm.GameOverScoreText = overScore;
        gm.MissionScoreText = winScore;
        gm.HealthBarFill = fill;
        gm.DamageFlash = flash.GetComponent<Image>();

        help.SetActive(false);
        pause.SetActive(false);
        over.SetActive(false);
        win.SetActive(false);
    }

    static GameObject MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static GameObject Panel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        go.AddComponent<Image>().color = color;
        return go;
    }

    static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
    {
        var go = MakeRect(name, parent, anchor, pos, box);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        if (_textMaterial != null) t.fontSharedMaterial = _textMaterial;
        return t;
    }

    static Button MakeButton(string name, Transform parent, string label, Vector2 pos)
    {
        var go = MakeRect(name, parent, new Vector2(0.5f, 0.5f), pos, new Vector2(420, 78));
        var img = go.AddComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        img.color = Accent;
        var b = go.AddComponent<Button>();
        var colors = b.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.6f);
        colors.pressedColor = new Color(0.8f, 0.55f, 0.1f);
        b.colors = colors;
        var t = MakeText("Label", go.transform, label, 36, new Color(0.08f, 0.08f, 0.1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420, 78), TextAlignmentOptions.Center);
        t.fontStyle = FontStyles.Bold;
        return b;
    }
}
