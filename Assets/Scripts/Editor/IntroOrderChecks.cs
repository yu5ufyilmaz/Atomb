using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

// Girişin sonu (Play): sigara küllüğe, kalem kağıda, megafon emri, dosya ele. Timeline 10. saniyeye sarılır ki kontrol kısa sürsün.
// Akıcılık: gerçek zamanda kare süreleri ve ellerin durduğu / sıçradığı anlar. Kareler: sabit adımla, görüntüye bakmak için.
public static class IntroOrderChecks
{
    const string Folder = "outputs/intro-order-2026-12-26", Result = "Temp/intro-order.result";

    [MenuItem("Senzora/Doğrulama/Giriş Sonu/Akıcılık (Play)")] static void Timing() => Run(false);
    [MenuItem("Senzora/Doğrulama/Giriş Sonu/Kareler (Play)")] static void Frames() => Run(true);

    static void Run(bool shots)
    {
        if (!Application.isPlaying) { Debug.LogWarning("Giriş Sonu: Play gerekli."); return; }
        SaveManager.Instance.sessionOnly = true; File.Delete(Result);
        GameManager.Instance.StartCoroutine(Flow(shots));
    }

    static IEnumerator Flow(bool shots)
    {
        Application.runInBackground = true;
        var menu = Object.FindFirstObjectByType<MainMenuManager>(); var intro = Object.FindFirstObjectByType<InGameMenuController>();
        var director = intro.introTimeline; var player = intro.playerAnimator;
        var book = Object.FindFirstObjectByType<OrderFileLesson>().GetComponent<InteractableBook>();
        menu.PlayGame(); if (menu.IsTutorialChoiceOpen) menu.ChooseTutorial(true);
        float end = Time.realtimeSinceStartup + 20;
        while (director.time <= intro.introStartTime + .05f && Time.realtimeSinceStartup < end) yield return null;
        director.time = shots ? 10.2f : 10.2f;
        if (shots) { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); Directory.CreateDirectory(Folder); Time.captureDeltaTime = 1 / 30f; }
        var left = player.GetBoneTransform(HumanBodyBones.LeftHand); var right = player.GetBoneTransform(HumanBodyBones.RightHand);
        var rows = new List<(float t, float dt, Vector3 l, Vector3 r, Quaternion cam, double clip, bool seen)>(); float put = -1;
        bool Seen(Vector3 p) { var v = Camera.main.WorldToViewportPoint(p); return v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1; }
        var knuckles = new[] { player.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), player.GetBoneTransform(HumanBodyBones.RightMiddleProximal) };
        float clock = 0; bool opened = false, closed = false; float after = 0, began = -1; int frame = 0;
        while (after < 3.2f && Time.realtimeSinceStartup < end + 60)
        {
            yield return new WaitForEndOfFrame();
            clock += Time.deltaTime; if (book.isAnimating && began < 0) began = clock;
            rows.Add((clock, Time.unscaledDeltaTime, left.position, right.position, Camera.main.transform.rotation, director.time, knuckles.Any(k => Seen(k.position))));
            if (closed && put < 0 && !book.isAnimating) put = clock;
            if (shots && frame++ % 4 == 0 && !opened)
            {
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                var small = RenderTexture.GetTemporary(1280, 720, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(shot, small); Object.Destroy(shot);
                var active = RenderTexture.active; RenderTexture.active = small;
                var picture = new Texture2D(1280, 720, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                RenderTexture.active = active; RenderTexture.ReleaseTemporary(small);
                File.WriteAllBytes($"{Folder}/{clock.ToString("00.00", CultureInfo.InvariantCulture)}.jpg", picture.EncodeToJPG(88)); Object.Destroy(picture);
            }
            if (!opened && book.isOpen && !book.isAnimating) { opened = true; after = 0; }
            if (opened) after += Time.deltaTime;
            if (opened && !closed && after > .5f) { closed = true; after = 0; book.ForceExit(); }
        }
        Time.captureDeltaTime = 0;
        var log = new StringBuilder($"opened={opened} closed={closed} carry began {F(began)}\n");
        foreach (var r in rows.Where(r => r.dt > .04f)) log.AppendLine($"yavaş kare t{F(r.t)} clip {r.clip:F2} {r.dt * 1000:F0} ms");
        float still = 0; float worst = 0; string where = "";
        for (int i = 1; i < rows.Count; i++)
        {
            float dt = Mathf.Max(.001f, rows[i].t - rows[i - 1].t);
            float l = Vector3.Distance(rows[i].l, rows[i - 1].l) / dt, r = Vector3.Distance(rows[i].r, rows[i - 1].r) / dt, c = Quaternion.Angle(rows[i].cam, rows[i - 1].cam) / dt;
            if (rows[i].t < began + 1.5f) { if (Mathf.Max(l, r) > worst) { worst = Mathf.Max(l, r); where = F(rows[i].t); } }
            if (l < .02f && r < .02f && c < 4 && rows[i].t < began + 1) still += dt; else { if (still > .2f) log.AppendLine($"donuk {still:F2} s, bitiş t{F(rows[i].t)} clip {rows[i].clip:F2}"); still = 0; }
        }
        // Dosya bırakıldıktan sonra eller kadraja geri dönmemeli.
        int shown = rows.Count(r => r.t > put && put > 0 && r.seen); log.AppendLine($"bırakıştan sonra el görünen kare {shown} / {rows.Count(r => put > 0 && r.t > put)}");
        log.AppendLine($"en hızlı el {worst:F2} m/s t{where}; median kare {rows.OrderBy(r => r.dt).ElementAt(rows.Count / 2).dt * 1000:F0} ms");
        File.WriteAllText(Result, log.ToString());
    }

    static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
}
