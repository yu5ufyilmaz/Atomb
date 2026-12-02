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

    static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine sm) =>
        sm.states.Select(s => s.state).Concat(sm.stateMachines.SelectMany(c => AllStates(c.stateMachine)));

    static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    static void Fail(string reason) => Debug.LogError("GUDERIAN WALK MEASURE FAIL " + reason);
}
