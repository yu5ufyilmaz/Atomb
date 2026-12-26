using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

// Bitiş sinematiğindeki yürüyüş klibinde ayak kaymasını Play'siz ölçer: Foot IK kapalı ve açık.
public static class EndingFootSlideChecks
{
    const string TimelineName = "CutSceneManagerTimeline";
    const string TrackName = "Animation Track (1)";
    const float StanceSpeed = 0.15f;
    const float Step = 1f / 60f;

    [MenuItem("Senzora/Doğrulama/Bitiş Ayak Kayması")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var director = Object.FindObjectsByType<PlayableDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => d.playableAsset != null && d.playableAsset.name == TimelineName);
        var track = (director?.playableAsset as TimelineAsset)?.GetOutputTracks().FirstOrDefault(t => t.name == TrackName);
        var animator = track != null ? director.GetGenericBinding(track) as Animator : null;
        var walk = track?.GetClips().OrderBy(c => c.start).FirstOrDefault();
        var walkAsset = walk?.asset as AnimationPlayableAsset;
        if (animator == null || walkAsset == null)
        {
            Write("FAIL: director/track/animator bulunamadı");
            return;
        }

        bool saved = walkAsset.applyFootIK;
        walkAsset.applyFootIK = false;
        var off = Sample(director, animator, walk);
        walkAsset.applyFootIK = true;
        var on = Sample(director, animator, walk);
        walkAsset.applyFootIK = saved;
        director.Stop();

        Write(off == null || on == null
            ? "FAIL: ayak kemiği yok"
            : $"clip {walkAsset.clip.name} {walk.start:F2}-{walk.end:F2}s\nFootIK kapalı: {Slide(off, on)}\nFootIK açık:   {Slide(on, on)}");
        // Evaluate sahnedeki pozu ve aktiflikleri değiştirir; kaydetmeden diskten geri yükle.
        if (!string.IsNullOrEmpty(scene.path))
            EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
    }

    static Vector3[][] Sample(PlayableDirector director, Animator animator, TimelineClip walk)
    {
        director.RebuildGraph();
        director.time = walk.start;
        director.Evaluate();
        var feet = new[] { Foot(animator, HumanBodyBones.LeftFoot, "LeftFoot"), Foot(animator, HumanBodyBones.RightFoot, "RightFoot") };
        if (feet.Any(f => f == null))
            return null;

        int n = Mathf.FloorToInt((float)walk.duration / Step);
        var pos = new[] { new Vector3[n], new Vector3[n] };
        for (int i = 0; i < n; i++)
        {
            director.time = walk.start + i * Step;
            director.Evaluate();
            for (int f = 0; f < 2; f++)
                pos[f][i] = feet[f].position;
        }
        return pos;
    }

    // Basma kareleri IK açık izden seçilir (mocap'in niyet ettiği duran ayak); mocap'te zemin yüksekliği
    // kaydığı için yükseklik eşiği yanlış sonuç verdi. İki mod aynı karelerde karşılaştırılır.
    static string Slide(Vector3[][] pos, Vector3[][] reference)
    {
        float slide = 0f, worst = 0f, stance = 0f;
        for (int f = 0; f < 2; f++)
        {
            for (int i = 1; i < pos[f].Length; i++)
            {
                if (Speed(reference[f], i) > StanceSpeed)
                    continue;
                float v = Speed(pos[f], i);
                slide += v * Step;
                stance += Step;
                worst = Mathf.Max(worst, v);
            }
        }
        return $"basarken kayma {slide * 100f:F1} cm, basma {stance:F2} s, ortalama {slide / stance * 100f:F1} cm/s, en hızlı {worst * 100f:F0} cm/s";
    }

    static float Speed(Vector3[] p, int i)
    {
        var d = p[i] - p[i - 1];
        d.y = 0f;
        return d.magnitude / Step;
    }

    static Transform Foot(Animator animator, HumanBodyBones bone, string suffix)
    {
        var t = animator.isHuman ? animator.GetBoneTransform(bone) : null;
        return t != null ? t : animator.GetComponentsInChildren<Transform>(true).FirstOrDefault(c => c.name.EndsWith(suffix));
    }

    static void Write(string text)
    {
        Debug.Log("[EndingFootSlide]\n" + text);
        File.WriteAllText("Temp/ending-foot-slide.result", text);
    }
}
