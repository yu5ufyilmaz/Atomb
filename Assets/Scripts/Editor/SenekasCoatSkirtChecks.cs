using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Önlük eteği kontrolü: boş sahnede iki Senekas yan yana bitiş yürüyüşünü oynar, sonra oturur.
// Kırmızı top: FBX'teki hal (etek uylukta). Yeşil top: etek kemikleri (SenekasCoatSkirtSetup + CoatSkirt).
// Unity Cloth 2026-12-15'te iki kez denendi ve bırakıldı: bacak kapsüllerine rağmen kumaş deliniyor, etek ucu tırtıklı.
// Kareler outputs/coat-skirt-2026-12-15/, sonuç Temp/coat-skirt.result. Oyun sahnelerine dokunmaz.
[InitializeOnLoad]
public static class SenekasCoatSkirtChecks
{
    const string Pending = "Senzora.CoatSkirt.Pending", ReturnScene = "Senzora.CoatSkirt.ReturnScene", OldSize = "Senzora.CoatSkirt.OldSize";
    const string Model = "Assets/Models/Characters/Senekas/senekas.fbx", Walk = "Assets/Animations/Senzora/walksitbutton_chr01_MIXAMO.fbx", Sit = "Assets/Animations/Senzora/SitIDLE.fbx";
    const string Result = "Temp/coat-skirt.result", Shots = "outputs/coat-skirt-2026-12-15/";
    const float ClipIn = 1.6833f; // Timeline'daki yürüyüş klibinin başlangıcı
    const float PlayerScale = 3.75f; // sahnelerdeki Senekas_Player ölçeği; model 0,48 m içe aktarılıyor
    const float SitAt = 5.6f;
    static readonly (string name, Color color, int kind)[] Variants = { ("Coat Check Plain", Color.red, 0), ("Coat Check Skirt", Color.green, 1) };

    static SenekasCoatSkirtChecks()
    {
        EditorApplication.playModeStateChanged += StateChanged;
        EditorApplication.update += Tick;
    }

    [MenuItem("Senzora/Doğrulama/Önlük Eteği (Play)")]
    public static void Start()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Önlük kontrolünü Play dışından başlat.");
        if (EditorSceneManager.GetSceneManagerSetup().Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new InvalidOperationException("Önce açık sahneleri kaydet.");
        File.Delete(Result);
        SessionState.SetString(ReturnScene, SceneManager.GetActiveScene().path);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try { BuildStage(); }
        catch (Exception error)
        {
            File.WriteAllText(Result, "COAT SKIRT FAIL " + error + "\n");
            EditorSceneManager.OpenScene(SessionState.GetString(ReturnScene, "")); SessionState.EraseString(ReturnScene);
            throw;
        }
        SessionState.SetBool(Pending, true);
        EditorApplication.isPlaying = true;
    }

    static void BuildStage()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var roots = Variants.Select(v => { var go = Object.Instantiate(model); go.name = v.name; go.transform.localScale = Vector3.one * PlayerScale; return go; }).ToArray();
        // Model gömülü boş malzemeyle gelir; sahnedeki Senekas_Player'ın malzemeleri adla eşlenir.
        foreach (var renderer in roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)))
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => m == null ? m : AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Models/Characters/Senekas/" + (m.name.Contains("hair") ? "s_hair" : m.name.Contains("natural") ? "s_natural" : "s_clothes") + ".mat") ?? m).ToArray();
        for (int i = 0; i < roots.Length; i++) if (Variants[i].kind == 1) SenekasCoatSkirtSetup.Apply(roots[i]);

        // Yürüyüş yönü: klip kök hareketini poza gömüyor, o yüzden kalçanın iki andaki yerinden okunur.
        var clip = Clip(Walk);
        var hips = Bone(roots[0], "CC_Base_Hip");
        clip.SampleAnimation(roots[0], ClipIn); Vector3 from = hips.position;
        clip.SampleAnimation(roots[0], ClipIn + 4f); Vector3 dir = Vector3.ProjectOnPlane(hips.position - from, Vector3.up).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        for (int i = 0; i < roots.Length; i++) roots[i].transform.position = side * ((i - (roots.Length - 1) / 2f) * 1.2f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Coat Check Ground"; ground.transform.localScale = Vector3.one * 4;
        for (int i = 0; i < roots.Length; i++)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere); marker.name = Variants[i].name + " Marker";
            marker.transform.SetParent(Bone(roots[i], "CC_Base_Head"), false); marker.transform.position = Bone(roots[i], "CC_Base_Head").position + Vector3.up * .35f;
            marker.transform.localScale = Vector3.one * (.12f / marker.transform.lossyScale.x);
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            var material = new Material(Shader.Find("HDRP/Lit")); material.SetColor("_BaseColor", Variants[i].color); marker.GetComponent<Renderer>().sharedMaterial = material;
        }

        // GuderianWalkPlayChecks ile aynı kare kamerası: hacimler kapalı, DoF ve hareket bulanıklığı kapalı, kameradan yönlü ışık.
        var view = new GameObject("Coat Check Camera") { tag = "MainCamera" }.AddComponent<Camera>(); view.nearClipPlane = .05f; view.fieldOfView = 35;
        var data = view.gameObject.AddComponent<HDAdditionalCameraData>(); data.volumeLayerMask = 0; data.customRenderingSettings = true;
        data.clearColorMode = HDAdditionalCameraData.ClearColorMode.Color; data.backgroundColorHDR = new Color(.12f, .12f, .12f);
        foreach (var field in new[] { FrameSettingsField.DepthOfField, FrameSettingsField.MotionBlur })
        { data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true; data.renderingPathCustomFrameSettings.SetEnabled(field, false); }
        var lamp = new GameObject("Coat Check Light", typeof(Light)).GetComponent<Light>(); lamp.type = LightType.Directional;
        lamp.transform.SetParent(view.transform, false); lamp.transform.localRotation = Quaternion.Euler(25, -20, 0);
        lamp.gameObject.AddComponent<HDAdditionalLightData>(); lamp.intensity = 800;
    }

    static Transform Bone(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
    static AnimationClip Clip(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false);
            running = true; frame = 0;
        }
        if (state == PlayModeStateChange.EnteredEditMode && !string.IsNullOrEmpty(SessionState.GetString(ReturnScene, "")))
        {
            string scene = SessionState.GetString(ReturnScene, ""); SessionState.EraseString(ReturnScene);
            int size = SessionState.GetInt(OldSize, -1);
            if (size >= 0) { var game = GameView(); SizeIndex(game).SetValue(game, size); }
            EditorSceneManager.OpenScene(scene);
        }
    }

    static EditorWindow GameView() => EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
    static PropertyInfo SizeIndex(EditorWindow game) => game.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    // along/across: kameranın yürüyüş yönünde ve yanında durduğu yer (m).
    static readonly (float time, string name, float along, float across)[] Frames =
    {
        (2f, "1-yuru-on", 4.4f, 1.2f), (2.5f, "2-yuru-on", 4.4f, 1.2f), (3.4f, "3-yuru-arka", -4.4f, 1.2f), (3.9f, "4-yuru-arka", -4.4f, 1.2f), (4.8f, "5-yuru-yan", 2.4f, 4f), (5.3f, "6-yuru-yan", 2.4f, 4f),
        (7.2f, "7-otur-on", 4f, 1.8f), (7.8f, "8-otur-yan", 2.2f, 4f),
    };
    static bool running, sitting; static int frame, shot; static float start; static string report;
    static PlayableGraph graph; static GameObject[] roots; static Transform[] hips; static Transform view;

    static void Tick()
    {
        if (!running || !EditorApplication.isPlaying) return;
        try { Step(); }
        catch (Exception error) { Finish("COAT SKIRT FAIL " + error); }
    }

    static void Play(AnimationClip clip, float time)
    {
        if (graph.IsValid()) graph.Destroy();
        graph = PlayableGraph.Create("CoatCheck"); graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        foreach (var root in roots)
        {
            var playable = AnimationClipPlayable.Create(graph, clip); playable.SetApplyFootIK(true); playable.SetTime(time);
            AnimationPlayableOutput.Create(graph, root.name, root.GetComponent<Animator>()).SetSourcePlayable(playable);
        }
        graph.Play();
    }

    static void Step()
    {
        if (frame++ == 0)
        {
            Application.runInBackground = true;
            var game = GameView(); SessionState.SetInt(OldSize, (int)SizeIndex(game).GetValue(game));
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "CoatSkirt");
            Directory.CreateDirectory(Shots);
            roots = Variants.Select(v => GameObject.Find(v.name)).ToArray(); hips = roots.Select(r => Bone(r, "CC_Base_Hip")).ToArray();
            view = GameObject.Find("Coat Check Camera").transform;
            Play(Clip(Walk), ClipIn);
            start = Time.time; shot = 0; sitting = false; report = "";
            return;
        }
        float t = Time.time - start;
        // Klip gövdeyi kütle merkezine göre yerleştiriyor: zemin oynayan pozdaki ayağın altına iner.
        if (frame == 4)
            GameObject.Find("Coat Check Ground").transform.position = Vector3.up * (roots.SelectMany(r => new[] { Bone(r, "CC_Base_L_ToeBase"), Bone(r, "CC_Base_R_ToeBase") }).Min(b => b.position.y) - .04f);
        if (!sitting && t >= SitAt) { sitting = true; Play(Clip(Sit), 0); }

        Vector3 side = (roots[roots.Length - 1].transform.position - roots[0].transform.position).normalized, dir = Vector3.Cross(side, Vector3.up);
        Vector3 center = hips.Aggregate(Vector3.zero, (sum, h) => sum + h.position) / hips.Length;
        var next = Frames[Mathf.Min(shot, Frames.Length - 1)];
        view.position = center + dir * next.along + side * next.across + Vector3.up * .15f; view.LookAt(center - Vector3.up * .25f);

        if (shot < Frames.Length && t >= Frames[shot].time)
        {
            // Dilim açıları ve bacak yönleri (etek kökünün yerel uzayı): kare ile birlikte okunur.
            var skirt = Object.FindFirstObjectByType<CoatSkirt>(); var space = skirt.transform;
            Vector3 left = space.InverseTransformDirection(skirt.leftCalf.position - skirt.leftThigh.position).normalized, right = space.InverseTransformDirection(skirt.rightCalf.position - skirt.rightThigh.position).normalized;
            report += $"{Frames[shot].name}: sol {left:F2} sağ {right:F2} duruş {skirt.restLeft:F2} {skirt.restRight:F2} dilim " + string.Join(" ", skirt.sectors.Select(x => (Quaternion.Angle(Quaternion.identity, x.localRotation) * Mathf.Sign(Vector3.Dot(x.localRotation * Vector3.down, new Vector3(Mathf.Sin(System.Array.IndexOf(skirt.sectors, x) * Mathf.PI * 2 / skirt.sectors.Length), 0, Mathf.Cos(System.Array.IndexOf(skirt.sectors, x) * Mathf.PI * 2 / skirt.sectors.Length))))).ToString("0"))) + "\n";
            ScreenCapture.CaptureScreenshot(Shots + Frames[shot].name + ".png"); shot++;
        }
        if (t >= Frames[Frames.Length - 1].time + .4f) Finish(report + "COAT SKIRT DONE");
    }

    static void Finish(string text)
    {
        running = false;
        if (graph.IsValid()) graph.Destroy();
        File.WriteAllText(Result, text + "\n");
        Debug.Log(text);
        EditorApplication.isPlaying = false;
    }
}
