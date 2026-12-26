using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MCPForUnity.Editor.Helpers;
using MCPForUnity.Editor.Tools;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Steam ekran görüntüleri: Play'de oyuna girer, UI'yi gizler, kamerayı ve karakterleri sahneler, 1920x1080 kare alır.
// MCP üzerinden sürülür: steam_shot {"action":"start|status|ui|cam|release|obj|anim|exposure|shot|find"}.
[McpForUnityTool("steam_shot", AutoRegister = false)]
public static class SteamShotTool
{
    static string state = "idle";
    static readonly List<Canvas> hidden = new();
    static Volume exposure;

    public static object HandleCommand(JObject p)
    {
        try
        {
            string action = (string)p["action"];
            if (!Application.isPlaying && action != "status") return new ErrorResponse("Play gerekli.");
            switch (action)
            {
                case "start": Start(); return new SuccessResponse("başladı", null);
                case "status": return new SuccessResponse(state, Status());
                case "ui": Ui((bool?)p["on"] ?? true); return new SuccessResponse($"ui {(bool?)p["on"] ?? true}", hidden.Count);
                case "cam": Cam(p); return new SuccessResponse("cam", Status());
                case "release": Brain(true); return new SuccessResponse("release", null);
                case "obj": return new SuccessResponse("obj", Obj(p));
                case "anim": return new SuccessResponse("anim", Anim(p));
                case "exposure": Exposure((float?)p["value"] ?? 0); return new SuccessResponse("exposure", null);
                case "shot":
                    string file = (string)p["file"];
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    ScreenCapture.CaptureScreenshot(file);
                    return new SuccessResponse("shot", file);
                case "board": return new SuccessResponse("board", Board(p["layout"] as JObject));
                case "ground":
                    return new SuccessResponse("ground", Physics.Raycast(new Vector3((float)p["x"], 50, (float)p["z"]), Vector3.down, out var hit, 100, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y + " " + hit.collider.name : "yok");
                case "ik": return new SuccessResponse("ik", Ik(p));
                case "bones": return new SuccessResponse("bones", Bones(p));
                case "timeline": return new SuccessResponse("timeline", Timeline(p));
                case "locker":
                    var spot = Named((string)p["name"]).GetComponent<InteractableHidingSpot>();
                    // Oyundaki gibi: dolaptan erken çıkışın yakalanma sekansı
                    var caught = typeof(InteractableHidingSpot).GetMethod("CaughtSequence", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    spot.StartCoroutine((IEnumerator)caught.Invoke(spot, new object[] { "steam" }));
                    return new SuccessResponse("locker", null);
                case "light":
                {
                    var host = new GameObject("Steam shot light", typeof(Light), typeof(HDAdditionalLightData));
                    host.transform.position = V(p["pos"]);
                    var lamp = host.GetComponent<Light>(); lamp.type = LightType.Point; lamp.lightUnit = LightUnit.Lumen;
                    lamp.intensity = (float?)p["lumen"] ?? 60; lamp.range = (float?)p["range"] ?? 1.5f; lamp.shadows = LightShadows.None;
                    if (p["color"] != null) lamp.color = new Color((float)p["color"][0], (float)p["color"][1], (float)p["color"][2]);
                    return new SuccessResponse("light", host.GetInstanceID());
                }
                case "ray": // {"from":[..],"to":[..]} ya da {"from","dir"}: ilk çarpma noktası, normal, collider
                {
                    Vector3 from = V(p["from"]), dir = p["dir"] != null ? V(p["dir"]).normalized : (V(p["to"]) - from).normalized;
                    return new SuccessResponse("ray", Physics.Raycast(from, dir, out var rh, 30, ~0, QueryTriggerInteraction.Ignore)
                        ? $"{string.Join(",", V(rh.point))} n {string.Join(",", V(rh.normal))} {rh.collider.name} d {rh.distance:0.00}" : "yok");
                }
                case "call": return new SuccessResponse("call", Call(p));
                case "find": return new SuccessResponse("find", Find((string)p["type"]));
                default: return new ErrorResponse($"bilinmeyen action {action}");
            }
        }
        catch (Exception e) { return new ErrorResponse(e.ToString()); }
    }

    static void Start()
    {
        SaveManager.Instance.sessionOnly = true; // Yeni Oyun yolu gerçek kaydı silmesin
        state = "entering";
        GameManager.Instance.StartCoroutine(Enter());
    }

    static IEnumerator Enter()
    {
        var flow = ResearchGuidanceChecks.EnterNormalGame(false);
        while (true)
        {
            try { if (!flow.MoveNext()) break; }
            catch (Exception e) { state = "error " + e.Message; yield break; }
            yield return flow.Current;
        }
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        float deadline = Time.realtimeSinceStartup + 60;
        while (player.IsFrozen && Time.realtimeSinceStartup < deadline) yield return null;
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        if (PressureSystemManager.Instance != null) PressureSystemManager.Instance.isSystemActive = false;
        if (BreakerBox.Instance != null) BreakerBox.Instance.isSystemActive = false;
        PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Steam");
        state = "ready";
    }

    static object Status()
    {
        var cam = Camera.main;
        if (cam == null) return null;
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        return new
        {
            cam = V(cam.transform.position), rot = V(cam.transform.eulerAngles), fov = cam.fieldOfView,
            player = player ? V(player.transform.position) : null, screen = $"{Screen.width}x{Screen.height}",
        };
    }

    static float[] V(Vector3 v) => new[] { (float)Math.Round(v.x, 3), (float)Math.Round(v.y, 3), (float)Math.Round(v.z, 3) };
    static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);

    static void Ui(bool on)
    {
        if (!on)
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace) { canvas.enabled = false; hidden.Add(canvas); }
        if (on) { foreach (var canvas in hidden) if (canvas) canvas.enabled = true; hidden.Clear(); }
    }

    static void Brain(bool on)
    {
        var brain = Camera.main.GetComponent<Cinemachine.CinemachineBrain>();
        if (brain) brain.enabled = on;
    }

    static void Cam(JObject p)
    {
        Brain(false);
        var cam = Camera.main.transform;
        cam.SetParent(null, true); // oyuncu/kafa hiyerarşisi kameraya kare kare dokunmasın
        if (p["pos"] != null) cam.position = V(p["pos"]);
        if (p["rot"] != null) cam.eulerAngles = V(p["rot"]);
        if (p["lookAt"] != null) cam.LookAt(V(p["lookAt"]));
        if (p["fov"] != null) Camera.main.fieldOfView = (float)p["fov"];
        if (p["near"] != null) Camera.main.nearClipPlane = (float)p["near"];
    }

    static GameObject Named(string name) =>
        name.StartsWith("#") ? (EditorUtility.InstanceIDToObject(int.Parse(name.Substring(1))) as Component)?.gameObject ?? EditorUtility.InstanceIDToObject(int.Parse(name.Substring(1))) as GameObject :
        GameObject.Find(name) ?? Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(g => g.scene.IsValid() && g.name == name);

    // {"name","active","pos","rot","disable":["NavMeshAgent","GuderianAI"]}
    static object Obj(JObject p)
    {
        var go = Named((string)p["name"]) ?? throw new Exception("obje yok " + p["name"]);
        if (p["disable"] != null)
            foreach (var type in p["disable"].Select(t => (string)t))
                foreach (var c in go.GetComponents<Component>().Where(c => c && c.GetType().Name == type))
                    if (c is Behaviour b) b.enabled = false;
        if (p["active"] != null) go.SetActive((bool)p["active"]);
        if (p["pos"] != null) go.transform.position = V(p["pos"]);
        if (p["rot"] != null) go.transform.eulerAngles = V(p["rot"]);
        return new { pos = V(go.transform.position), rot = V(go.transform.eulerAngles), go.activeInHierarchy };
    }

    // {"name","state","time","speed","params":{"Speed":1}}; state yoksa klip listesi döner
    static object Anim(JObject p)
    {
        var go = Named((string)p["name"]) ?? throw new Exception("obje yok " + p["name"]);
        var animator = go.GetComponentInChildren<Animator>(true) ?? throw new Exception("animator yok");
        if (p["params"] is JObject ps)
            foreach (var kv in ps)
            {
                var param = animator.parameters.FirstOrDefault(x => x.name == kv.Key);
                if (param == null) continue;
                if (param.type == AnimatorControllerParameterType.Float) animator.SetFloat(kv.Key, (float)kv.Value);
                else if (param.type == AnimatorControllerParameterType.Bool) animator.SetBool(kv.Key, (bool)kv.Value);
                else if (param.type == AnimatorControllerParameterType.Int) animator.SetInteger(kv.Key, (int)kv.Value);
                else animator.SetTrigger(kv.Key);
            }
        if (p["state"] != null) animator.Play((string)p["state"], 0, (float?)p["time"] ?? 0);
        if (p["speed"] != null) animator.speed = (float)p["speed"];
        return new
        {
            animator = animator.name,
            clips = animator.runtimeAnimatorController ? animator.runtimeAnimatorController.animationClips.Select(c => c.name).Distinct().ToArray() : null,
            parameters = animator.parameters.Select(x => x.name).ToArray(),
        };
    }

    static void Exposure(float value)
    {
        if (exposure == null)
        {
            // Parlaklık tercihi postExposure'u 100000 öncelikle yazar; üstüne çıkıp onu taşıyarak ekle.
            var host = new GameObject("Steam shot exposure");
            var listens = Camera.main.GetComponent<HDAdditionalCameraData>();
            for (int layer = 0; listens != null && layer < 32; layer++)
                if ((listens.volumeLayerMask.value & (1 << layer)) != 0) { host.layer = layer; break; }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<ColorAdjustments>().postExposure.Override(0);
            exposure = host.AddComponent<Volume>(); exposure.isGlobal = true; exposure.priority = 100002; exposure.sharedProfile = profile;
        }
        exposure.sharedProfile.TryGet(out ColorAdjustments grade);
        grade.postExposure.value = (SettingsManager.Instance != null ? SettingsManager.Instance.currentSettings.brightness : 0) + value;
    }

    // {"name","component","method","args":[...]} ya da {"name","component","member","value"}: yansımayla çağır/yaz
    static object Call(JObject p)
    {
        var go = Named((string)p["name"]) ?? throw new Exception("obje yok " + p["name"]);
        var c = go.GetComponents<Component>().FirstOrDefault(x => x && x.GetType().Name == (string)p["component"]) ?? throw new Exception("bileşen yok " + p["component"]);
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        if (p["member"] != null)
        {
            var f = c.GetType().GetField((string)p["member"], all);
            if (f != null) { if (p["value"] != null) f.SetValue(c, p["value"].ToObject(f.FieldType)); return f.GetValue(c)?.ToString(); }
            var pr = c.GetType().GetProperty((string)p["member"], all) ?? throw new Exception("üye yok");
            if (p["value"] != null) pr.SetValue(c, p["value"].ToObject(pr.PropertyType)); return pr.GetValue(c)?.ToString();
        }
        var args = p["args"] as JArray;
        var m = c.GetType().GetMethods(all).First(x => x.Name == (string)p["method"] && x.GetParameters().Length == (args?.Count ?? 0));
        var values = m.GetParameters().Select((x, i) => args[i].ToObject(x.ParameterType)).ToArray();
        return m.Invoke(c, values)?.ToString();
    }

    // Tahtaya dallanan bir devre: Kaynak → Ayırıcı → (N-12, Gecikme) → Birleştirici → Ölçer
    static object Board(JObject custom)
    {
        var board = ChalkboardManager.Instance ?? throw new Exception("tahta yok");
        var layout = new (string id, Vector2 at)[]
        {
            (SignalTrial.Source, new(.85f, .55f)), (SignalTrial.Splitter, new(.68f, .55f)), (SignalTrial.Narrow, new(.5f, .75f)),
            (SignalTrial.Delay, new(.5f, .38f)), (SignalTrial.Merger, new(.32f, .55f)), (SignalTrial.Meter, new(.15f, .55f)),
        }; // tahtanın x'i ekranda ters: küçük x sağda
        if (custom != null) layout = layout.Select(l => custom[l.id] is JArray xy ? (l.id, new Vector2((float)xy[0], (float)xy[1])) : l).ToArray();
        var placed = new Dictionary<string, DraggableFormula>();
        foreach (var (id, at) in layout)
        {
            var item = FormulaCatalog.Instance.ResolveFormula(id);
            if (item == null) continue;
            Vector2 local = board.minBounds + Vector2.Scale(board.maxBounds - board.minBounds, at);
            // Faz 2: başlatıcı/bitirici tahtanın sabitidir; konmaz, tahtadaki kullanılır.
            var part = board.boardTransform.GetComponentsInChildren<DraggableFormula>().FirstOrDefault(f => f.IsFixture && f.formulaData.itemID == id)
                ?? board.SpawnFormula(item, Camera.main.WorldToScreenPoint(board.boardTransform.TransformPoint(new Vector3(local.x, local.y, .02f))));
            if (part != null) placed[id] = part;
        }
        var log = new List<string> { "yerleşen " + string.Join(",", placed.Keys) };
        void Connect(string a, string b)
        {
            try
            {
                var output = placed[a].GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && n.GetComponent<SignalPort>().output);
                var input = placed[b].GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && !n.GetComponent<SignalPort>().output);
                output.ConnectTo(input);
            }
            catch (Exception e) { log.Add($"{a}->{b} {e.Message}"); }
        }
        Connect(SignalTrial.Source, SignalTrial.Splitter); Connect(SignalTrial.Splitter, SignalTrial.Narrow); Connect(SignalTrial.Splitter, SignalTrial.Delay);
        Connect(SignalTrial.Narrow, SignalTrial.Merger); Connect(SignalTrial.Delay, SignalTrial.Merger); Connect(SignalTrial.Merger, SignalTrial.Meter);
        board.AttemptSynthesis();
        return log;
    }

    static Transform Bone(Transform root, string name) =>
        root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name) ?? throw new Exception("kemik yok " + name);

    // {"name","filter"}: alt kemiklerin adı ve dünya konumu
    static object Bones(JObject p)
    {
        var root = Named((string)p["name"]).transform; string filter = (string)p["filter"] ?? "";
        return root.GetComponentsInChildren<Transform>(true).Where(t => t.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(t => $"{t.name} {string.Join(",", V(t.position))}").ToArray();
    }

    // İki kemikli IK: {"name","upper","lower","end","target":[..],"hint":[..],"endRot":[..],"curl":deg}; animator önce kapatılmalı
    static object Ik(JObject p)
    {
        var root = Named((string)p["name"]).transform;
        Transform a = Bone(root, (string)p["upper"]), b = Bone(root, (string)p["lower"]), c = Bone(root, (string)p["end"]);
        Vector3 target = V(p["target"]), hint = V(p["hint"]);
        float lenA = Vector3.Distance(a.position, b.position), lenB = Vector3.Distance(b.position, c.position);
        Vector3 toTarget = target - a.position; float d = Mathf.Clamp(toTarget.magnitude, .01f, lenA + lenB - .001f);
        Vector3 dir = toTarget.normalized, up = Vector3.ProjectOnPlane(hint - a.position, dir).normalized;
        float x = (lenA * lenA - lenB * lenB + d * d) / (2 * d);
        Vector3 elbow = a.position + dir * x + up * Mathf.Sqrt(Mathf.Max(0, lenA * lenA - x * x));
        a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation;
        if (p["endRot"] != null) c.eulerAngles = V(p["endRot"]);
        if (p["endLook"] != null) // eli verilen noktaya yönelt (parmak yönü = kemik zinciri yönü)
        {
            var finger = p["fingerBone"] != null ? Bone(c, (string)p["fingerBone"]) : c.GetChild(0);
            c.rotation = Quaternion.FromToRotation(finger.position - c.position, V(p["endLook"]) - c.position) * c.rotation;
        }
        if (p["endSide"] != null) // işaret-serçe kökü yönünü verilen vektöre çevir (avucun yuvarlanması)
        {
            Transform index = Bone(c, (string)p["indexBone"]), pinky = Bone(c, (string)p["pinkyBone"]);
            Vector3 axis = (V(p["endLook"] ?? p["target"]) - c.position).normalized;
            Vector3 from = Vector3.ProjectOnPlane(index.position - pinky.position, axis), to = Vector3.ProjectOnPlane(V(p["endSide"]), axis);
            float roll = Vector3.SignedAngle(from, to, axis);
            // Dönüşün çoğunu ön kol taşısın; yalnız bilekte 180° burulma mesh'i kağıt gibi büküyor.
            Vector3 fore = (c.position - b.position).normalized;
            b.rotation = Quaternion.AngleAxis(roll * .8f, fore) * b.rotation;
            var finger = p["fingerBone"] != null ? Bone(c, (string)p["fingerBone"]) : c.GetChild(0);
            c.rotation = Quaternion.FromToRotation(finger.position - c.position, V(p["endLook"] ?? p["target"]) - c.position) * c.rotation;
            from = Vector3.ProjectOnPlane(index.position - pinky.position, axis);
            c.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(from, to, axis), axis) * c.rotation;
        }
        if (p["curlAxis"] != null) // parmak kemiklerini dünya ekseni etrafında kıvır: {"curlAxis":[..],"curl":deg}
        {
            Vector3 axis = V(p["curlAxis"]);
            foreach (var t in c.GetComponentsInChildren<Transform>().Where(t => t != c && !t.name.Contains("Thumb")))
                t.rotation = Quaternion.AngleAxis((float)p["curl"], axis) * t.rotation;
        }
        else if (p["curl"] != null) // parmakları yerel z etrafında kıvır
            foreach (var t in c.GetComponentsInChildren<Transform>().Where(t => t != c))
                t.localRotation *= Quaternion.Euler(0, 0, (float)p["curl"]);
        return $"elbow {string.Join(",", V(elbow))} reach {(target - c.position).magnitude:0.000}";
    }

    // {"name","time"}: timeline'ı o saniyede dondurur (oynamıyorsa başlatır)
    static object Timeline(JObject p)
    {
        var director = Named((string)p["name"]).GetComponent<UnityEngine.Playables.PlayableDirector>();
        if (!director.playableGraph.IsValid()) director.Play();
        director.time = (float)p["time"]; director.Evaluate();
        director.playableGraph.GetRootPlayable(0).SetSpeed(0);
        return $"{director.time:0.00}/{director.duration:0.00}";
    }

    static object Find(string type)
    {
        var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(type)).FirstOrDefault(x => x != null) ?? throw new Exception("tip yok " + type);
        return UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>()
            .Select(c => new { c.name, path = PathOf(c.transform), pos = V(c.transform.position), rot = V(c.transform.eulerAngles), c.gameObject.activeInHierarchy }).ToArray();
    }

    static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;
}
