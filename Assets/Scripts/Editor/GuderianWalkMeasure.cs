using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.SceneManagement;

// Guderian'ın yerinde yürüyüş klibini edit modunda örnekler: klibin doğal hızı ve ayak temas anları.
// Ayak kaymasını düzelten çalışma zamanı kodu bu sayıları ve IsPlanted eşiğini kullanır.
public static class GuderianWalkMeasure
{
    const string OutPath = "outputs/guderian-walk-2026-12-02.txt";
    const string StateName = "AdamWalk";
    const int Steps = 120;
    const float PlantedThreshold = 0.02f; // dünya metresi

    // Ayak, döngüdeki en alçak yüksekliğinin 2 cm yakınındaysa yere basıyor sayılır.
    public static bool IsPlanted(float footHeight, float minHeight) => footHeight - minHeight <= PlantedThreshold;

    [MenuItem("Senzora/Doğrulama/Guderian Yürüyüş Ölçümü")]
    public static void Run()
    {
        var ai = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GuderianAI>(true)).FirstOrDefault();
        if (ai == null) { Fail("sahnede GuderianAI yok"); return; }
        var animator = ai.animator;
        if (animator == null) { Fail("GuderianAI.animator boş"); return; }
        var controller = animator.runtimeAnimatorController as AnimatorController;
        if (controller == null) { Fail($"controller AnimatorController değil: {animator.runtimeAnimatorController}"); return; }
        var state = controller.layers.SelectMany(l => AllStates(l.stateMachine)).FirstOrDefault(s => s.name == StateName);
        var clip = state?.motion as AnimationClip;
        if (clip == null) { Fail($"{StateName} durumu ya da klibi yok (motion={state?.motion})"); return; }

        // Model Awake'te kapatıldığı için edit modunda inaktif olabilir; örnekleme süresince açılır.
        var reenabled = new List<GameObject>();
        for (var t = animator.transform; t != null; t = t.parent)
            if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); reenabled.Add(t.gameObject); }

        var left = new Vector3[Steps];
        var right = new Vector3[Steps];
        string error = null;
        AnimationMode.StartAnimationMode();
        try
        {
            var root = animator.transform;
            var lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf == null || rf == null) error = "ayak kemikleri bulunamadı (Humanoid avatar?)";
            else
                for (int i = 0; i < Steps; i++)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / Steps);
                    AnimationMode.EndSampling();
                    // Köke göre, ama dünya ölçeğinde (model ölçeği 0,264 dahil): yalnız dönüş geri alınır.
                    var inv = Quaternion.Inverse(root.rotation);
                    left[i] = inv * (lf.position - root.position);
                    right[i] = inv * (rf.position - root.position);
                }
        }
        finally
        {
            AnimationMode.StopAnimationMode();
            foreach (var go in reenabled) go.SetActive(false);
        }
        if (error != null) { Fail(error); return; }

        float dt = clip.length / Steps;
        var (lSpeed, lContact) = Measure(left, dt);
        var (rSpeed, rContact) = Measure(right, dt);
        if (lContact < 0 || rContact < 0 || float.IsNaN(lSpeed) || float.IsNaN(rSpeed))
        {
            Fail($"temas/hız ölçülemedi left=({F(lSpeed)},{F(lContact)}) right=({F(rSpeed)},{F(rContact)})");
            return;
        }

        var lines = new[]
        {
            $"clip={AssetDatabase.GetAssetPath(clip)}",
            $"length={F(clip.length)}",
            $"naturalSpeed={F((lSpeed + rSpeed) / 2f)}",
            $"leftContact={F(lContact)}",
            $"rightContact={F(rContact)}",
        };
        Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
        File.WriteAllLines(OutPath, lines);
        Debug.Log("GUDERIAN WALK MEASURE PASS " + string.Join(" ", lines) + $" leftSpeed={F(lSpeed)} rightSpeed={F(rSpeed)} sceneDirty={SceneManager.GetActiveScene().isDirty}");
    }

    // Yere basılı ardışık örneklerde ayağın köke göre geriye (-z) hızı; temas, basılı olmayandan basılıya ilk geçiş.
    static (float speed, float contact) Measure(Vector3[] foot, float dt)
    {
        float min = foot.Min(p => p.y);
        float sum = 0f; int count = 0; float contact = -1f;
        for (int i = 0; i < foot.Length; i++)
        {
            int prev = (i + foot.Length - 1) % foot.Length;
            bool now = IsPlanted(foot[i].y, min), before = IsPlanted(foot[prev].y, min);
            if (now && !before && contact < 0) contact = (float)i / foot.Length;
            // Döngü sonundan başa geçiş atlanır: yerinde klipte kök sıfırlanmaz ama poz sıçrayabilir.
            if (now && before && i > 0) { sum += (foot[prev].z - foot[i].z) / dt; count++; }
        }
        return (count > 0 ? sum / count : float.NaN, contact);
    }

    // Gömülme ölçüsü: dört klipte ayak/parmak kemiği ve deri ağının en alt noktası, Guderian'ın zemin yüksekliğine göre (kök Y - agent baseOffset).
    // Ayrıca her odanın devriye noktalarında NavMesh yüksekliği ile görünen zemin (aşağı ışın) farkı.
    const string FeetOut = "outputs/guderian-walk-b-2026-12-02/feet-height.txt";
    static readonly string[] FeetClips = { "Assets/Animations/Adam/Walking.fbx", "Assets/Animations/Adam/Looking Around.fbx", "Assets/Animations/Guderian/Guderian_HeavyWalk.fbx", "Assets/Animations/Guderian/Guderian_Idle.fbx" };

    [MenuItem("Senzora/Doğrulama/Guderian Ayak Yüksekliği")]
    public static void FeetHeight()
    {
        var ai = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GuderianAI>(true)).FirstOrDefault();
        if (ai == null || ai.animator == null) { Fail("sahnede GuderianAI/animator yok"); return; }
        var animator = ai.animator;
        var agent = ai.agent != null ? ai.agent : ai.GetComponent<UnityEngine.AI.NavMeshAgent>();
        float baseOffset = agent != null ? agent.baseOffset : 0f, ground = ai.transform.position.y - baseOffset;
        var lines = new List<string> { $"scene={SceneManager.GetActiveScene().name} root={ai.transform.position} baseOffset={F(baseOffset)} spawnYOffset={F(ai.spawnYOffset)} model={animator.name} modelLocalY={F(animator.transform.localPosition.y)} modelScale={F(animator.transform.lossyScale.y)}",
            "cm, zemine göre (+ yukarıda, - gömülü); sole = deri ağının en alt noktası" };

        var reenabled = new List<GameObject>();
        for (var t = animator.transform; t != null; t = t.parent)
            if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); reenabled.Add(t.gameObject); }
        var skins = animator.GetComponentsInChildren<SkinnedMeshRenderer>(false);
        var baked = new Mesh();
        AnimationMode.StartAnimationMode();
        try
        {
            var bones = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }.Select(animator.GetBoneTransform).ToArray();
            foreach (var path in FeetClips)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null) { lines.Add($"{path}: klip yok"); continue; }
                const int n = 60;
                var sole = new float[n]; var bone = new float[bones.Length, n]; float rootDrift = 0;
                for (int i = 0; i < n; i++)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / n);
                    AnimationMode.EndSampling();
                    rootDrift = Mathf.Max(rootDrift, Mathf.Abs(animator.transform.position.y - (ai.transform.position.y + animator.transform.localPosition.y * ai.transform.lossyScale.y)));
                    float min = float.PositiveInfinity;
                    foreach (var s in skins)
                    {
                        s.BakeMesh(baked, true);
                        var tr = s.transform;
                        foreach (var v in baked.vertices) min = Mathf.Min(min, (tr.position + tr.rotation * v).y);
                    }
                    sole[i] = (min - ground) * 100;
                    for (int b = 0; b < bones.Length; b++) bone[b, i] = bones[b] != null ? (bones[b].position.y - ground) * 100 : float.NaN;
                }
                string Stat(IEnumerable<float> v) => $"min={F(v.Min())} mean={F(v.Average())} max={F(v.Max())}";
                lines.Add($"{clip.name} ({path}) length={F(clip.length)} rootDriftCm={F(rootDrift * 100)}");
                lines.Add($"  sole {Stat(sole)}");
                string[] names = { "LeftFoot", "RightFoot", "LeftToes", "RightToes" };
                for (int b = 0; b < bones.Length; b++) lines.Add($"  {names[b]} {Stat(Enumerable.Range(0, n).Select(i => bone[b, i]))}");
            }
        }
        finally
        {
            AnimationMode.StopAnimationMode();
            Object.DestroyImmediate(baked);
            foreach (var go in reenabled) go.SetActive(false);
        }

        // Konum: devriye ve kapı noktalarında NavMesh (agent'ın gövdeyi koyduğu yer) ile görünen zemin (aşağı ışının ilk çarpması).
        lines.Add("points: name navY floorY nav-floor(cm) floorHit");
        foreach (var room in Object.FindObjectsByType<RoomManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (var p in room.guderianPatrolPoints.Append(room.doorInsidePoint).Where(p => p != null))
            {
                bool nav = UnityEngine.AI.NavMesh.SamplePosition(p.position, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas);
                bool floor = Physics.Raycast(new Vector3(hit.position.x, (nav ? hit.position.y : p.position.y) + .5f, hit.position.z), Vector3.down, out var down, 3f, ~0, QueryTriggerInteraction.Ignore);
                lines.Add($"  {room.name}/{p.name} {(nav ? F(hit.position.y) : "-")} {(floor ? F(down.point.y) : "-")} {(nav && floor ? F((hit.position.y - down.point.y) * 100) : "-")} {(floor ? down.collider.name : "")}");
            }
        Directory.CreateDirectory(Path.GetDirectoryName(FeetOut));
        File.WriteAllLines(FeetOut, lines);
        Debug.Log("GUDERIAN FEET HEIGHT DONE " + FeetOut + $" sceneDirty={SceneManager.GetActiveScene().isDirty}");
    }

    // Yürüyüşte gövde/kafa dönüşü: her kemiğin ileri ekseninin köke göre sapması (yaw), yana yatması (roll) ve öne eğimi (pitch), derece.
    const string HeadOut = "outputs/guderian-walk-head.txt";

    [MenuItem("Senzora/Doğrulama/Guderian Kafa Dönüşü")]
    public static void HeadTurn()
    {
        var ai = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GuderianAI>(true)).FirstOrDefault();
        if (ai == null || ai.animator == null) { Fail("sahnede GuderianAI/animator yok"); return; }
        var animator = ai.animator;
        var lines = new List<string> { $"model={animator.name} controller={animator.runtimeAnimatorController?.name}" };
        var reenabled = new List<GameObject>();
        for (var t = animator.transform; t != null; t = t.parent)
            if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); reenabled.Add(t.gameObject); }
        AnimationMode.StartAnimationMode();
        try
        {
            var ids = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
            var bones = ids.Select(animator.GetBoneTransform).ToArray();
            var root = animator.transform;
            foreach (var path in new[] { FeetClips[0], FeetClips[2] })
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null) { lines.Add($"{path}: klip yok"); continue; }
                const int n = 20;
                lines.Add($"{clip.name} length={F(clip.length)}  (yaw/roll/pitch derece, ilk kareye göre)");
                var first = new Quaternion[bones.Length];
                var rows = new string[n]; var yawMin = new float[bones.Length]; var yawMax = new float[bones.Length]; var rollMin = new float[bones.Length]; var rollMax = new float[bones.Length];
                for (int i = 0; i < n; i++)
                {
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(animator.gameObject, clip, clip.length * i / n);
                    AnimationMode.EndSampling();
                    rows[i] = $"  t={F((float)i / n)}";
                    for (int b = 0; b < bones.Length; b++)
                    {
                        if (bones[b] == null) continue;
                        var q = Quaternion.Inverse(root.rotation) * bones[b].rotation;
                        if (i == 0) first[b] = q;
                        var d = q * Quaternion.Inverse(first[b]);   // kök uzayında ilk kareden sapma
                        Vector3 f = d * Vector3.forward, r = d * Vector3.right;
                        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, pitch = -Mathf.Asin(f.y) * Mathf.Rad2Deg, roll = Mathf.Asin(r.y) * Mathf.Rad2Deg;
                        if (i == 0) { yawMin[b] = yawMax[b] = yaw; rollMin[b] = rollMax[b] = roll; }
                        yawMin[b] = Mathf.Min(yawMin[b], yaw); yawMax[b] = Mathf.Max(yawMax[b], yaw); rollMin[b] = Mathf.Min(rollMin[b], roll); rollMax[b] = Mathf.Max(rollMax[b], roll);
                        rows[i] += $" {ids[b]}={F(yaw)}/{F(roll)}/{F(pitch)}";
                    }
                }
                for (int b = 0; b < bones.Length; b++)
                    lines.Add(bones[b] == null ? $"  {ids[b]}: kemik yok" : $"  {ids[b]} ({bones[b].name}) yawRange={F(yawMax[b] - yawMin[b])} rollRange={F(rollMax[b] - rollMin[b])}");
                lines.AddRange(rows);
            }
        }
        finally
        {
            AnimationMode.StopAnimationMode();
            foreach (var go in reenabled) go.SetActive(false);
        }
        File.WriteAllLines(HeadOut, lines);
        Debug.Log("GUDERIAN HEAD TURN DONE " + HeadOut);
    }

    static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine sm) =>
        sm.states.Select(s => s.state).Concat(sm.stateMachines.SelectMany(c => AllStates(c.stateMachine)));

    static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    static void Fail(string reason) => Debug.LogError("GUDERIAN WALK MEASURE FAIL " + reason);
}
