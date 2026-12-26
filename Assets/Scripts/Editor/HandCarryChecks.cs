using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Elle almayı Play'siz oynatır: masada oturan oyuncu (giriş), raftaki kitap ve çekmecedeki defter. Her durum için oyuncunun gözünden
// kare şeridi çıkarır ve elin derisinin nesneye ne kadar battığını ölçer. Sahne sonunda diskten yeniden açılır, hiçbir şey kaydedilmez.
public static class HandCarryChecks
{
    const string Folder = "outputs/hand-carry-2026-12-24", Result = "Temp/hand-carry.result";
    const int W = 640, H = 360, Columns = 4;
    const float Fov = 54;

    [MenuItem("Senzora/Doğrulama/Elle Alma/Masa")] static void Desk() => Run("desk");
    [MenuItem("Senzora/Doğrulama/Elle Alma/Masa Uzanış")] static void DeskReach() => Run("desk", true);
    [MenuItem("Senzora/Doğrulama/Elle Alma/Masa Sağ El")] static void DeskRight() { rightHand = true; try { Run("desk", true); } finally { rightHand = false; } }
    static bool rightHand;
    [MenuItem("Senzora/Doğrulama/Elle Alma/Raf Uzanış")] static void ShelfReach() => Run("shelf", true);
    [MenuItem("Senzora/Doğrulama/Elle Alma/Raf")] static void Shelf() => Run("shelf");
    [MenuItem("Senzora/Doğrulama/Elle Alma/Çekmece")] static void Drawer() => Run("drawer");

    // Play: raftaki bir kitabı alır, sayfa çevirir, F yoluyla elle bırakır, yeniden alıp zorunlu çıkışla bırakır.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Raf (Play)")] static void Play()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(PlayFlow());
    }

    // Play: raftaki kitapta ileri, geri ve arka arkaya hızlı çevirme; ağır çekimde kare kare.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Sayfa (Play)")] static void PlayPages()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(PlayPagesFlow());
    }

    static IEnumerator PlayPagesFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1.5f);
        InteractableBook book = null; yield return AtShelf(b => book = b);
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>(); var animator = player.GetComponent<Animator>(); var carry = HandCarry.For(animator);
        book.Interact(); while (book.isAnimating) yield return null;
        yield return new WaitForSecondsRealtime(.5f);
        var hands = new[] { animator.GetBoneTransform(HumanBodyBones.LeftHand), animator.GetBoneTransform(HumanBodyBones.RightHand) };
        var before = new Vector3[2]; Vector3 Local(int i) => book.transform.InverseTransformPoint(hands[i].position) * book.transform.lossyScale.x;
        yield return new WaitForEndOfFrame(); for (int i = 0; i < 2; i++) before[i] = Local(i);
        int start = book.currentPage; var log = new StringBuilder(); float jump = 0; string jumpAt = "";
        string folder = Folder + "/play/sayfa"; if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder);
        Time.timeScale = .1f;
        IEnumerator Shots(string name, float seconds)
        {
            float next = 0; int n = 0; var was = new[] { Local(0), Local(1) }; float at = Time.time;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                yield return new WaitForEndOfFrame();
                float dt = Mathf.Max(.0005f, Time.time - at); at = Time.time;
                for (int i = 0; i < 2; i++) { float v = Vector3.Distance(was[i], Local(i)) / dt; if (t > .02f && v > jump) { jump = v; jumpAt = $"{name} {i} {t:F2}"; } was[i] = Local(i); }
                if (t >= next) { ScreenCapture.CaptureScreenshot($"{folder}/{name}-{n++:00}.png"); next += .06f; }
                yield return null;
            }
        }
        float began = Time.time; book.NextPage(); bool started = book.isAnimating; yield return Shots("ileri", 1.45f); bool forward = book.currentPage == start + 1;
        book.PreviousPage(); yield return Shots("geri", 1.45f); bool backward = book.currentPage == start;
        yield return new WaitForEndOfFrame(); float drift = Mathf.Max(Vector3.Distance(before[0], Local(0)), Vector3.Distance(before[1], Local(1)));
        // Basılı tutar gibi: sayfa biter bitmez yenisi, sonra hemen geri.
        book.NextPage(); while (book.isAnimating) yield return null; book.NextPage(); yield return Shots("hizli", .5f); while (book.isAnimating) yield return null;
        book.PreviousPage(); while (book.isAnimating) yield return null; book.PreviousPage(); while (book.isAnimating) yield return null; bool same = book.currentPage == start;
        Time.timeScale = 1; book.NextPage(); yield return new WaitForSeconds(.4f); book.ForceExit(); yield return new WaitForSeconds(2);
        bool freed = !carry.Active && !player.IsFrozen && !book.isAnimating;
        File.WriteAllText(Result, (started && forward && backward && same && freed && drift < .004f && jump < 4 ? "PASS" : "FAIL") + $": forward={forward} back={backward} fast={same} exitWhileTurning={freed} drift={drift * 1000:F1}mm fastest={jump:F1}m/s ({jumpAt}) pages={book.totalPages} {book.name}\n");
    }

    static IEnumerator PlayFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1.5f);
        var game = GameManager.Instance;
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        InteractableBook book = null; yield return AtShelf(b => book = b);
        Vector3 home = book.transform.position; Quaternion homeTurn = book.transform.rotation;
        bool Home() => Vector3.Distance(home, book.transform.position) < .002f && Quaternion.Angle(homeTurn, book.transform.rotation) < .2f && !book.isOpen && !book.isAnimating && !player.IsFrozen && game.activeInteraction == null;
        IEnumerator Frames(string name)
        {
            Directory.CreateDirectory(Folder + "/play");
            foreach (string old in Directory.GetFiles(Folder + "/play", name + "-*.png")) File.Delete(old);
            for (int i = 0; book.isAnimating && i < 40; i++)
            {
                ScreenCapture.CaptureScreenshot($"{Folder}/play/{name}-{i:00}.png");
                for (float next = Time.realtimeSinceStartup + .25f; Time.realtimeSinceStartup < next && book.isAnimating;) yield return null;
            }
        }
        var close = typeof(InteractableBook).GetMethod("CloseBook", BindingFlags.NonPublic | BindingFlags.Instance);
        float began = Time.time; book.Interact(); bool lifted = book.pickUpWithHands; yield return Frames("shelf-open"); float lift = Time.time - began;
        yield return new WaitForSecondsRealtime(.6f);
        ScreenCapture.CaptureScreenshot($"{Folder}/play/shelf-read.png"); yield return new WaitForSecondsRealtime(.3f);
        bool opened = lifted && HandCarry.HoldsWithRight && book.isOpen && player.IsFrozen;
        book.NextPage(); yield return Frames("shelf-flip"); while (book.isAnimating) yield return null;
        began = Time.time;
        book.StartCoroutine((IEnumerator)close.Invoke(book, new object[] { true })); yield return Frames("shelf-close");
        float down = Time.time - began; yield return null; bool put = Home();
        yield return new WaitForSecondsRealtime(.6f); put &= !HandCarry.For(player.GetComponent<Animator>()).Active; // el kendiliğinden çekildi
        book.Interact(); while (book.isAnimating) yield return null;
        float at = Time.time; book.ForceExit(); yield return null; bool freed = !player.IsFrozen;
        while (book.isAnimating) yield return null; yield return null; bool forced = Home(); float took = Time.time - at;
        book.Interact(); while (book.isAnimating) yield return null;
        book.StartCoroutine((IEnumerator)close.Invoke(book, new object[] { true })); yield return new WaitForSecondsRealtime(.8f);
        book.ForceExit(); yield return null; yield return null; yield return null; bool cut = Home();
        book.Interact(); yield return new WaitForSecondsRealtime(.9f); book.ForceExit(); at = Time.time;
        while (!Home() && Time.time - at < 4) yield return null; bool early = Home();
        File.WriteAllText(Result, (opened && put && freed && forced && cut && early ? "PASS" : "FAIL") + $": opened={opened} putBack={put} forcedFreesAtOnce={freed} forcedHome={forced} ({took:F2}s) forcedWhilePuttingBack={cut} forcedWhileLifting={early} ({Time.time - at:F2}s) lift={lift:F2}s putDown={down:F2}s pages={book.totalPages} {book.name}\n");
    }

    // Göz hizasındaki raftan en çok sayfalı kitabın önünde durur ve ona bakar.
    static IEnumerator AtShelf(System.Action<InteractableBook> found)
    {
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var book = Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => b.transform.parent != null && b.transform.parent.name.StartsWith("RAF"))
            .OrderBy(b => b.totalPages > 2 ? 0 : 1).ThenBy(b => Mathf.Abs(b.transform.position.y - 1.62f)).First();
        typeof(InteractableBook).GetField("originalParent", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(book, book.transform.parent);
        var args = new object[] { null };
        typeof(InteractableBook).GetMethod("ShelfExit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(book, args);
        Vector3 front = Vector3.ProjectOnPlane((Vector3)args[0] - book.transform.position, Vector3.up).normalized, target = book.bookSkinnedMeshRenderer.bounds.center;
        var body = player.GetComponent<UnityEngine.CharacterController>();
        body.enabled = false; player.transform.position = new Vector3(target.x, player.transform.position.y, target.z) + front * .85f; body.enabled = true;
        for (int i = 0; i < 3; i++)
        {
            var look = Quaternion.LookRotation(target - Camera.main.transform.position).eulerAngles;
            player.ForceCameraRotation(look.y, Mathf.DeltaAngle(0, look.x));
            yield return new WaitForSecondsRealtime(.4f);
        }
        found(book);
    }

    // Play: yatan her deftere en ters durulabilen yerden; uzaktan seçilmemeli, yakından seçilmeli; okurken kaydırılınca eller gitmeli, kitap yerine dönmeli.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Ters Kitap (Play)")] static void PlayTurned()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(PlayTurnedFlow());
    }

    static IEnumerator PlayTurnedFlow()
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1.5f);
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>(); var body = player.GetComponent<UnityEngine.CharacterController>();
        var carry = HandCarry.For(player.GetComponent<Animator>()); var interaction = PlayerInteraction.Instance;
        var focus = typeof(PlayerInteraction).GetField("currentInteractable", Hidden); var close = typeof(InteractableBook).GetMethod("CloseBook", Hidden);
        float radius = body.radius * player.transform.lossyScale.x, tall = body.height * player.transform.lossyScale.y;
        var log = new StringBuilder(); bool all = true;
        foreach (var book in Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Defter_")).OrderBy(b => b.name).ToArray())
        {
            Vector3 centre = book.bookSkinnedMeshRenderer.bounds.center, top = book.transform.rotation * Quaternion.Inverse(Quaternion.Euler(book.viewRotationOffset)) * Vector3.up;
            Vector3 near = default, far = default; float most = -1;
            for (int a = 0; a < 360; a += 15) for (float d = .55f; d <= 1f; d += .05f)
            {
                Vector3 way = Quaternion.Euler(0, a, 0) * Vector3.forward; float turned = Vector3.Angle(-way, Vector3.ProjectOnPlane(top, Vector3.up));
                if (turned > most + 1 && Free(centre + way * d, out var spot)) { most = turned; near = spot; far = Free(centre + way * 1.45f, out var back) ? back : default; }
            }
            if (most < 0) { log.AppendLine($"{book.name}: duracak yer yok (çekmece/dolap)"); continue; }
            bool distant = true;
            if (far != default) { yield return Go(far); distant = !ReferenceEquals(focus.GetValue(interaction), book); }
            yield return Go(near);
            bool picked = ReferenceEquals(focus.GetValue(interaction), book);
            Vector3 home = book.transform.position; Quaternion turn = book.transform.rotation;
            Directory.CreateDirectory(Folder + "/play"); foreach (string old in Directory.GetFiles(Folder + "/play", $"ters-{book.name}-*.png")) File.Delete(old);
            int n = 0;
            IEnumerator Frames() { while (book.isAnimating) { ScreenCapture.CaptureScreenshot($"{Folder}/play/ters-{book.name}-{n++:00}.png"); for (float next = Time.realtimeSinceStartup + .2f; Time.realtimeSinceStartup < next && book.isAnimating;) yield return null; } }
            book.Interact(); yield return Frames(); yield return new WaitForSecondsRealtime(.3f);
            yield return new WaitForEndOfFrame(); var hand = player.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightHand); Vector3 before = hand.position - book.transform.position;
            Vector3 shift = Camera.main.transform.rotation * new Vector3(-.07f, .03f, 0);
            for (int i = 0; i < 10; i++) { typeof(InteractableBook).GetMethod("MoveWhileReading", Hidden).Invoke(book, new object[] { book.transform.position + shift / 10 }); yield return null; }
            yield return new WaitForEndOfFrame();
            float slip = Vector3.Distance(before, hand.position - book.transform.position);
            ScreenCapture.CaptureScreenshot($"{Folder}/play/ters-{book.name}-{n++:00}.png"); yield return new WaitForSecondsRealtime(.3f);
            book.StartCoroutine((IEnumerator)close.Invoke(book, new object[] { true })); yield return null; yield return Frames(); yield return new WaitForSecondsRealtime(.7f);
            bool back2 = Vector3.Distance(home, book.transform.position) < .002f && Quaternion.Angle(turn, book.transform.rotation) < .2f && !player.IsFrozen && !carry.Active;
            bool ok = distant && picked && slip < .004f && back2; all &= ok;
            log.AppendLine($"{(ok ? "ok " : "BAD")} {book.name} dönük {most:F0} derece, {carry.Turn.roll:F0}; uzaktan seçilmedi={distant}{(far == default ? " (yer yok)" : "")} yakından seçildi={picked} el kayması {slip * 1000:F1} mm yerine döndü={back2}");
        }
        File.WriteAllText(Result, (all ? "PASS" : "FAIL") + "\n" + log);

        bool Free(Vector3 at, out Vector3 spot)
        {
            spot = default;
            var ground = Physics.RaycastAll(at + Vector3.up * .1f, Vector3.down, 2.2f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.transform.IsChildOf(player.transform)).OrderBy(h => h.distance).FirstOrDefault();
            if (ground.collider == null || at.y - ground.point.y < .6f) return false;
            spot = ground.point + Vector3.up * .03f;
            return !Physics.OverlapCapsule(spot + Vector3.up * (radius + .04f), spot + Vector3.up * (tall - radius), radius, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(player.transform));
        }
        IEnumerator Go(Vector3 spot)
        {
            body.enabled = false; player.transform.position = spot; body.enabled = true;
            for (int i = 0; i < 3; i++)
            {
                Vector3 to = focusTarget() - Camera.main.transform.position; var look = Quaternion.LookRotation(to).eulerAngles;
                player.ForceCameraRotation(look.y, Mathf.DeltaAngle(0, look.x)); yield return new WaitForSecondsRealtime(.3f);
            }
        }
        Vector3 focusTarget() => Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Defter_")).OrderBy(b => Vector3.Distance(b.transform.position, player.transform.position)).First().bookSkinnedMeshRenderer.bounds.center;
    }

    static void Run(string what, bool reach = false)
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        var log = new StringBuilder(what + "\n");
        Directory.CreateDirectory(Folder);
        try { Film(what, reach, log); }
        catch (System.Exception problem) { log.AppendLine("FAIL: " + problem); }
        EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        File.WriteAllText(Result, log.ToString());
    }

    static void Film(string what, bool reach, StringBuilder log)
    {
        var menu = Object.FindFirstObjectByType<InGameMenuController>();
        var player = menu.playerAnimator; var director = menu.introTimeline;
        var books = Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        InteractableBook book; System.Action pose;
        var eye = new GameObject("Eye").transform;
        if (what == "desk")
        {
            book = books.First(b => b.GetComponent<OrderFileLesson>()); TopSecretFileSetup.Place(book);
            director.RebuildGraph();
            pose = () => { director.time = menu.headReleaseTime; director.Evaluate(); };
            pose();
            eye.SetPositionAndRotation(menu.cameraAnchor.position, menu.cameraAnchor.rotation * Quaternion.Euler(-menu.introLookUp.Evaluate(menu.headReleaseTime), 0, 0));
        }
        else
        {
            var idle = player.runtimeAnimatorController.animationClips.First(c => c.name.ToLowerInvariant().Contains("idle") && !c.name.ToLowerInvariant().Contains("sit"));
            log.AppendLine("idle " + idle.name);
            Vector3 front, target;
            if (what == "shelf")
            {
                book = books.Where(b => b.gameObject.activeInHierarchy && b.transform.parent != null && b.transform.parent.name == "RAF1").OrderBy(b => Mathf.Abs(b.transform.position.y - 1.62f)).First();
                typeof(InteractableBook).GetField("originalParent", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(book, book.transform.parent);
                var args = new object[] { null };
                typeof(InteractableBook).GetMethod("ShelfExit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(book, args);
                front = Vector3.ProjectOnPlane((Vector3)args[0] - book.transform.position, Vector3.up).normalized;
                target = book.bookSkinnedMeshRenderer.bounds.center;
            }
            else
            {
                var drawer = Object.FindObjectsByType<InteractableDrawer>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(d => d.name == "DM_ChemistryDrawr37.001");
                book = books.First(b => b.name == "Defter_KimyaTezgahi");
                var box = drawer.GetComponentInChildren<Renderer>().bounds;
                front = Mathf.Abs(box.size.x) > Mathf.Abs(box.size.z) ? Vector3.right : Vector3.forward;
                if (Physics.Raycast(box.center + front * (box.extents.magnitude + .05f), front, .6f)) front = -front;
                drawer.transform.position += front * .32f;
                box = drawer.GetComponentInChildren<Renderer>().bounds;
                log.AppendLine($"drawer {box.center:F2} {box.size:F2} front {front}");
                // Defter çekmecede düz yatar, yazısı oyuncuya dönük.
                var frame = Quaternion.LookRotation(Vector3.down, -front);
                book.transform.SetParent(null, true);
                book.transform.rotation = frame * Quaternion.Euler(book.viewRotationOffset);
                target = box.center + front * (box.extents.x * 0); target.y = box.min.y + .03f;
                book.transform.position = target - frame * new Vector3(.11f, 0, -.012f);
            }
            var root = player.transform;
            pose = () =>
            {
                root.SetPositionAndRotation(new Vector3(target.x, 0, target.z) + front * (what == "shelf" ? .85f : .62f), Quaternion.LookRotation(-front));
                idle.SampleAnimation(player.gameObject, 0);
                root.SetPositionAndRotation(new Vector3(target.x, 0, target.z) + front * (what == "shelf" ? .85f : .62f), Quaternion.LookRotation(-front));
            };
            pose();
            eye.position = player.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .08f - front * .12f;
            eye.rotation = Quaternion.LookRotation(target - eye.position);
        }
        log.AppendLine($"eye {eye.position:F3} book {book.transform.position:F3}");

        book.cameraTransform = eye; eye.localScale = Vector3.one * .07f; // oyundaki kameranın ölçeği
        if (book.bookAnimator == null) book.bookAnimator = book.GetComponent<Animator>();
        typeof(InteractableBook).GetField("originalParent", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(book, book.transform.parent);
        typeof(InteractableBook).GetMethod("BeginCoverMotion", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(book, new object[] { true, false });
        var carry = HandCarry.For(player);
        var item = book.HandItem();
        carry.Begin(item, eye, 1, what == "desk");
        log.AppendLine($"closed {item.closed.min:F3}..{item.closed.max:F3} right {item.right.min:F3}..{item.right.max:F3} left {item.left.min:F3}..{item.left.max:F3} read {item.readPosition:F3} duration {carry.Duration:F2}");
        log.AppendLine(carry.Describe());

        var home = eye.rotation; var read = menu.cameraAnchor.rotation * Quaternion.Euler(-menu.orderReadLookUp, 0, 0);
        Vector3 bookCentre = book.bookSkinnedMeshRenderer.bounds.center;
        var (_, from, until) = carry.Marks; // kapak açılırken daha sık
        var times = Enumerable.Range(0, 10).Select(i => from * i / 9f).Concat(Enumerable.Range(1, 9).Select(i => Mathf.Lerp(from, until, i / 9f))).Append(carry.Duration).ToArray();
        if (reach) times = Enumerable.Range(0, 20).Select(i => rightHand ? Mathf.Lerp(from - .75f, from + .05f, i / 19f) : 1.05f * i / 19f).ToArray();
        var moves = new[] { new Vector2(0, 0), new Vector2(-.2f, 0), new Vector2(.12f, 0), new Vector2(0, .08f), new Vector2(0, -.08f), new Vector2(-.2f, .08f), new Vector2(-.2f, -.08f), new Vector2(.12f, .08f), new Vector2(.12f, -.08f), new Vector2(-.2f, .08f) };
        Vector3 reading = item.readPosition;
        if (slide) times = Enumerable.Range(0, 20).Select(i => i < moves.Length ? carry.Duration : Mathf.Lerp(carry.Duration, .6f, (i - 9) / 10f)).ToArray();
        var sheet = new Texture2D(W * Columns, H * 5, TextureFormat.RGB24, false);
        for (int i = 0; i < times.Length; i++)
        {
            pose();
            if (slide && i < moves.Length)
            {
                eye.rotation = home; carry.Evaluate(carry.Duration);
                book.transform.rotation = eye.rotation * item.view; // oyunda kitap burada kameranın çocuğudur
                carry.MoveTo(eye.position + eye.rotation * (reading + (Vector3)moves[i]));
            }
            carry.Evaluate(times[i]);
            eye.rotation = what == "desk" ? Quaternion.Slerp(Quaternion.Slerp(home, read, carry.Carried), Quaternion.LookRotation(bookCentre - eye.position), carry.Glance * .8f) : home;
            carry.Evaluate(times[i]);
            var copies = Copies(player, book);
            log.AppendLine($"{i:00} s{F(times[i])} {Depth(player, book, item, carry)} {carry.Miss}");
            var image = Shoot(eye.position, eye.rotation, Fov, W, H, .02f);
            sheet.SetPixels(i % Columns * W, (4 - i / Columns) * H, W, H, image.GetPixels());
            Object.DestroyImmediate(image);
            if (!reach && !slide && (i == 4 || i == 8 || i == 19)) Closeups(player, eye, $"{what}-{i:00}");
            Drop(copies);
        }
        sheet.Apply(); File.WriteAllBytes($"{Folder}/{what}{(slide ? "-slide" : rightHand ? "-right" : reach ? "-reach" : "")}.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
    }

    // Sahnedeki her açık kitap türü ve yüksekliği: oyuncu önünde durur; kavrama, taşıma, kapak ve okuma anları ile temas ölçüleri. Şerit başına iki kitap.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Bütün Kitaplar")] static void AllBooks()
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        string path = scene.path; EditorSceneManager.OpenScene(path, OpenSceneMode.Single); // kutucukların diskteki hali
        var log = new StringBuilder("all\n"); int bad = 0, covered = 0;
        try
        {
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance; const int w = 320, h = 180, shots = 3;
            var player = Object.FindFirstObjectByType<InGameMenuController>().playerAnimator;
            var idle = player.runtimeAnimatorController.animationClips.First(c => c.name.ToLowerInvariant().Contains("idle") && !c.name.ToLowerInvariant().Contains("sit"));
            var books = Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => !b.GetComponent<OrderFileLesson>() && b.bookSkinnedMeshRenderer != null)
                .OrderBy(b => b.transform.parent != null ? b.transform.parent.name : "").ThenBy(b => b.name)
                // Aynı model, aynı yükseklik, aynı duruş aynı sonucu verir (2026-12-24'te 50 kitabın hepsinde ölçüldü).
                .GroupBy(b => (b.bookSkinnedMeshRenderer.sharedMesh.name, Mathf.RoundToInt(b.transform.position.y * 10), Mathf.RoundToInt(b.bookSkinnedMeshRenderer.transform.up.y * 5))).Select(g => { covered += g.Count(); return g.First(); }).ToArray();
            var eye = new GameObject("Eye").transform; eye.localScale = Vector3.one * .07f;
            int rows = (books.Length + 1) / 2; var sheet = new Texture2D(w * shots * 2, h * rows, TextureFormat.RGB24, false);
            for (int n = 0; n < books.Length; n++)
            {
                var book = books[n]; var root = player.transform;
                if (book.bookAnimator == null) book.bookAnimator = book.GetComponent<Animator>();
                typeof(InteractableBook).GetField("originalParent", Hidden).SetValue(book, book.transform.parent);
                var args = new object[] { null };
                bool shelf = (bool)typeof(InteractableBook).GetMethod("ShelfExit", Hidden).Invoke(book, args);
                Vector3 target = book.bookSkinnedMeshRenderer.bounds.center;
                Vector3 front = shelf ? (Vector3)args[0] - book.transform.position : book.transform.rotation * Quaternion.Inverse(Quaternion.Euler(book.viewRotationOffset)) * Vector3.down;
                front = Vector3.ProjectOnPlane(front, Vector3.up).normalized;
                Vector3 stand = new Vector3(target.x, target.y > 2.3f ? .3f : 0, target.z) + front * (shelf ? .85f : .6f);
                void Stand() { root.SetPositionAndRotation(stand, Quaternion.LookRotation(-front)); idle.SampleAnimation(player.gameObject, 0); root.SetPositionAndRotation(stand, Quaternion.LookRotation(-front)); }
                Stand();
                eye.position = player.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .08f - front * .12f; eye.rotation = Quaternion.LookRotation(target - eye.position);
                book.cameraTransform = eye;
                bool can = (bool)typeof(InteractableBook).GetProperty("CanUseHands", Hidden).GetValue(book);
                typeof(InteractableBook).GetMethod("BeginCoverMotion", Hidden).Invoke(book, new object[] { true, false });
                var carry = HandCarry.For(player); var item = book.HandItem(); carry.Begin(item, eye);
                var (rightEnd, from, until) = carry.Marks; string worst = "";
                var times = new[] { .85f, rightEnd, carry.Duration - .001f }; // tam sonda nesneyi kitap kodu yerleştirir
                for (int i = 0; i < shots; i++)
                {
                    Stand(); carry.Evaluate(times[i]);
                    worst += Depth(player, book, item, carry) + carry.Miss + " | ";
                    var copies = Copies(player, book); var image = Shoot(eye.position, eye.rotation, Fov, w, h, .02f);
                    sheet.SetPixels((n % 2 * shots + i) * w, (rows - 1 - n / 2) * h, w, h, image.GetPixels()); Object.DestroyImmediate(image); Drop(copies);
                }
                // Parmak yastıkları 6 mm'den fazla batmamalı, bilek hedefe varmalı.
                bool fail = !can || worst.Split('|').Any(part => part.Split(' ').Any(word => word.Length > 1 && "imrl".Contains(word[0]) && float.TryParse(word.Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture, out float mm) && mm > 6)
                    || part.Contains("miss") && !part.Contains("miss 0/0"));
                if (fail) bad++;
                log.AppendLine($"{(fail ? "BAD" : "ok ")} {n:00} {(book.transform.parent != null ? book.transform.parent.name : "-")}/{book.name} {book.bookSkinnedMeshRenderer.sharedMesh.name} y{target.y:F2} {(fail ? worst : "")}");
                carry.Release(); book.gameObject.SetActive(false);
            }
            sheet.Apply(); Directory.CreateDirectory(Folder); File.WriteAllBytes($"{Folder}/all.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
        }
        catch (System.Exception problem) { log.AppendLine("FAIL: " + problem); }
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        File.WriteAllText(Result, $"{(bad == 0 ? "PASS" : "BAD " + bad)} {covered} kitap\n" + log);
    }

    // Play: en üst raflardan üç mesafeden kitap alır; ceketin kutusu ekran dışında kalan kare sayar (kalırsa kol çizilmez), kare çeker.
    // Renderer.isVisible kullanılmaz: gölgesi çizilen ceketi de görünür sayar.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Kaybolan Kıyafet (Play)")] static void PlayVanishing()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(PlayVanishingFlow());
    }

    static IEnumerator PlayVanishingFlow()
    {
        SaveManager.Instance.sessionOnly = true; // gerçek kayda dokunmaz
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1);
        string folder = Folder + "/play/kaybolan"; if (Directory.Exists(folder)) Directory.Delete(folder, true); Directory.CreateDirectory(folder);
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>(); var body = player.GetComponent<UnityEngine.CharacterController>();
        var skins = player.GetComponentsInChildren<SkinnedMeshRenderer>().Where(k => k.enabled).ToArray(); var log = new StringBuilder(); int hidden = 0, frames = 0;
        var books = Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => b.transform.parent != null && b.transform.parent.name.StartsWith("RAF") && b.bookSkinnedMeshRenderer != null)
            .GroupBy(b => b.transform.parent.name).Select(g => g.OrderByDescending(b => b.bookSkinnedMeshRenderer.bounds.center.y).First()).OrderByDescending(b => b.bookSkinnedMeshRenderer.bounds.center.y).Take(3).ToArray();
        float floor = player.transform.position.y;
        var coat = skins.First(k => k.sharedMesh.name.StartsWith("pant_001")); int lost = 0;
        for (int n = 0; n < books.Length; n++) foreach (float away in new[] { .5f, .7f, .95f })
        {
            var book = books[n]; Vector3 target = book.bookSkinnedMeshRenderer.bounds.center;
            typeof(InteractableBook).GetField("originalParent", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(book, book.transform.parent);
            var args = new object[] { null }; typeof(InteractableBook).GetMethod("ShelfExit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(book, args);
            Vector3 front = Vector3.ProjectOnPlane((Vector3)args[0] - book.transform.position, Vector3.up).normalized;
            body.enabled = false; player.transform.position = new Vector3(target.x, floor, target.z) + front * away; body.enabled = true;
            for (int i = 0; i < 2; i++) { var look = Quaternion.LookRotation(target - Camera.main.transform.position).eulerAngles; player.ForceCameraRotation(look.y, Mathf.DeltaAngle(0, look.x)); yield return new WaitForSecondsRealtime(.25f); }
            float real = Vector3.ProjectOnPlane(player.transform.position - target, Vector3.up).magnitude;
            log.AppendLine($"{n} y{target.y:F2} istenen {away:F2} gerçek {real:F2} bakış {Mathf.DeltaAngle(0, Camera.main.transform.eulerAngles.x):F0} fov {Camera.main.fieldOfView:F0}");
            book.Interact(); int shot = 0; float next = 0;
            for (float t = 0; book.isAnimating && t < 4; t += Time.deltaTime)
            {
                yield return new WaitForEndOfFrame(); frames++;
                if (!GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(Camera.main), coat.bounds)) hidden++;
                if (t >= next && shot < 5) { ScreenCapture.CaptureScreenshot($"{folder}/{n}-{away * 100:00}-{shot++}.png"); next = shot == 1 ? .5f : next + .25f; }
                yield return null;
            }
            log.AppendLine($"   ceketin kutusu ekran dışında: {hidden}/{frames} kare"); if (hidden > 3) lost++; hidden = frames = 0; // el henüz uzanmamışken ilk kareler sayılmaz
            book.ForceExit(); for (float t = 0; book.isAnimating && t < 3; t += Time.deltaTime) yield return null;
        }
        File.WriteAllText(Result, $"{(lost == 0 ? "PASS" : "FAIL")} {lost} denemede ceket kayıp\n{log}");
    }

    // Her kitap için: ayakta duran oyuncunun omzu, bir yere çarpmadan kitaba en fazla ne kadar yaklaşabiliyor? Alma mesafesi
    // (PlayerInteraction.bookReach) bunların hepsinden büyük kalmalı, yoksa o kitap hiç alınamaz.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Alma Mesafesi")] static void ReachableBooks()
    {
        File.Delete(Result);
        if (EditorApplication.isPlayingOrWillChangePlaymode) { File.WriteAllText(Result, "FAIL: Play açık"); return; }
        Physics.SyncTransforms();
        var interaction = Object.FindFirstObjectByType<PlayerInteraction>(); var settings = new SerializedObject(interaction);
        int layers = settings.FindProperty("interactionLayer").intValue; float limit = settings.FindProperty("bookReach").floatValue;
        var body = interaction.GetComponentInParent<UnityEngine.CharacterController>(true);
        float size = body.transform.lossyScale.y, radius = body.radius * size, tall = body.height * size;
        const float EyeHeight = 1.68f;
        bool Own(Collider c) => c.transform.IsChildOf(body.transform);
        var rows = new List<(float near, string text)>();
        foreach (var book in Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).Where(b => b.bookSkinnedMeshRenderer != null))
        {
            var box = book.bookSkinnedMeshRenderer.bounds; float near = float.PositiveInfinity;
            for (float x = -1.4f; x <= 1.4f; x += .07f) for (float z = -1.4f; z <= 1.4f; z += .07f)
            {
                var ground = Physics.RaycastAll(new Vector3(box.center.x + x, 1.2f, box.center.z + z), Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore).Where(h => !Own(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                if (ground.collider == null || ground.point.y > .65f || ground.normal.y < .7f) continue;
                Vector3 feet = ground.point;
                if (Physics.OverlapCapsule(feet + Vector3.up * (radius + .06f), feet + Vector3.up * (tall - radius), radius, ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) continue;
                Vector3 eye = feet + Vector3.up * EyeHeight;
                foreach (Vector3 corner in new[] { Vector3.zero, Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    Vector3 aim = box.center + Vector3.Scale(box.extents * .7f, corner) - eye;
                    if (Physics.Raycast(eye, aim, out var hit, 3, layers) && hit.collider.GetComponentInParent<InteractableBook>() == book) near = Mathf.Min(near, PlayerInteraction.ReachTo(eye, hit.point));
                }
            }
            rows.Add((near, $"{(near > limit ? "BAD" : "ok ")} {near:F2} y{box.center.y:F2} {(book.transform.parent != null ? book.transform.parent.name : "-")}/{book.name}"));
        }
        File.WriteAllText(Result, $"{(rows.All(r => r.near <= limit || float.IsInfinity(r.near)) ? "PASS" : "BAD")} sınır {limit:F2}, {rows.Count} kitap, boy {tall:F2} yarıçap {radius:F2}\n" + string.Join("\n", rows.OrderByDescending(r => r.near).Select(r => r.text)));
    }

    // Kitapların duruşu: okuma çerçevesinin yukarısı (ters mi), kapağın baktığı yön (yüzü mü altta).
    [MenuItem("Senzora/Doğrulama/Elle Alma/Duruşlar")] static void Poses()
    {
        var rows = Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(b => b.bookSkinnedMeshRenderer != null).Select(b =>
        {
            var frame = b.transform.rotation * Quaternion.Inverse(Quaternion.Euler(b.viewRotationOffset));
            return $"up {frame * Vector3.up:F2} kapak {frame * Vector3.back:F2} {(b.gameObject.activeInHierarchy ? "" : "KAPALI ")}{(b.pickUpWithHands ? "" : "ELSİZ ")}{(b.transform.parent != null ? b.transform.parent.name : "-")}/{b.name} {b.transform.position:F2}";
        });
        File.WriteAllText(Result, string.Join("\n", rows.OrderBy(r => r)));
    }

    // Yatan kitaba dört yandan: el hep oyuncuya yakın kenardan almalı, bilek bükülmemeli; kitap elde düzelmeli. Yan başına bir şerit.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Ters Kitap")] static void Turned()
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        string path = scene.path; EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var log = new StringBuilder("turned\n");
        try
        {
            const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance; const int w = 480, h = 270, shots = 20;
            var player = Object.FindFirstObjectByType<InGameMenuController>().playerAnimator;
            var idle = player.runtimeAnimatorController.animationClips.First(c => c.name.ToLowerInvariant().Contains("idle") && !c.name.ToLowerInvariant().Contains("sit"));
            var book = Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None).First(b => b.name == "Defter_KutuphaneMasasi");
            if (book.bookAnimator == null) book.bookAnimator = book.GetComponent<Animator>();
            typeof(InteractableBook).GetField("originalParent", Hidden).SetValue(book, book.transform.parent);
            Vector3 rest = book.transform.position; Quaternion turn = book.transform.rotation;
            var eye = new GameObject("Eye").transform; eye.localScale = Vector3.one * .07f; book.cameraTransform = eye;
            foreach (int side in new[] { 90, 180, -90, -135 })
            {
                book.transform.SetPositionAndRotation(rest, turn);
                Vector3 target = book.bookSkinnedMeshRenderer.bounds.center;
                Vector3 front = Quaternion.AngleAxis(side, Vector3.up) * Vector3.ProjectOnPlane(turn * Quaternion.Inverse(Quaternion.Euler(book.viewRotationOffset)) * Vector3.down, Vector3.up).normalized;
                var root = player.transform; Vector3 stand = new Vector3(target.x, 0, target.z) + front * .6f;
                void Stand() { root.SetPositionAndRotation(stand, Quaternion.LookRotation(-front)); idle.SampleAnimation(player.gameObject, 0); root.SetPositionAndRotation(stand, Quaternion.LookRotation(-front)); }
                Stand();
                eye.position = player.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .08f - front * .12f; eye.rotation = Quaternion.LookRotation(target - eye.position);
                typeof(InteractableBook).GetMethod("BeginCoverMotion", Hidden).Invoke(book, new object[] { true, false });
                var hidden = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.transform.IsChildOf(player.transform) && !r.transform.IsChildOf(book.transform)
                    && r.bounds.max.y > target.y + .1f && r.bounds.SqrDistance(eye.position + (target - eye.position) * .5f) < .1f).ToList(); // duvar, merdiven görüntüyü kapatmasın
                hidden.ForEach(r => r.enabled = false);
                var item = book.HandItem(); var carry = HandCarry.For(player); carry.Begin(item, eye);
                log.AppendLine($"== {side} {carry.Turn} süre {carry.Duration:F2} {carry.Describe().Split(';')[0]}");
                var sheet = new Texture2D(w * 5, h * 4, TextureFormat.RGB24, false);
                for (int i = 0; i < shots; i++)
                {
                    float s = Mathf.Lerp(.45f, carry.Duration - .001f, i / (shots - 1f));
                    Stand(); carry.Evaluate(s);
                    log.AppendLine($"{i:00} s{F(s)} {Depth(player, book, item, carry)} {carry.Miss}");
                    var copies = Copies(player, book); var image = Shoot(eye.position, eye.rotation, Fov, w, h, .02f);
                    sheet.SetPixels(i % 5 * w, (3 - i / 5) * h, w, h, image.GetPixels()); Object.DestroyImmediate(image); Drop(copies);
                }
                sheet.Apply(); File.WriteAllBytes($"{Folder}/ters{side}.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
                hidden.ForEach(r => r.enabled = true);
                carry.Release();
            }
        }
        catch (System.Exception problem) { log.AppendLine("FAIL: " + problem); }
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        File.WriteAllText(Result, log.ToString());
    }

    // Okurken kaydırma: kitap ekranın kenarlarına götürülür, eller aynı yerden tutmaya devam etmeli; son kareler oradan geri bırakmadır.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Kaydırma")] static void Slide()
    {
        slide = true; try { Run("desk"); } finally { slide = false; }
    }
    static bool slide;

    static void Closeups(Animator player, Transform eye, string name)
    {
        var sheet = new Texture2D(480 * 4, 480 * 2, TextureFormat.RGB24, false);
        for (int row = 0; row < 2; row++)
        {
            Vector3 at = player.GetBoneTransform(row == 0 ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal).position;
            var from = new[] { -eye.forward, eye.forward, eye.right * (row == 0 ? -1 : 1), -eye.up };
            for (int i = 0; i < 4; i++)
            {
                var image = Shoot(at + from[i] * .32f, Quaternion.LookRotation(-from[i], Mathf.Abs(from[i].y) > .9f ? eye.forward : eye.up), 44, 480, 480, .1f, true);
                sheet.SetPixels(i * 480, (1 - row) * 480, 480, 480, image.GetPixels()); Object.DestroyImmediate(image);
            }
        }
        sheet.Apply(); File.WriteAllBytes($"{Folder}/{name}-close.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
    }

    // Parmak başına, bastığı yüze göre en derin deri noktası (mm): + yüzeye batma, - değmeyen aralık. t başparmak, i m r l parmaklar.
    static string Depth(Animator player, InteractableBook book, HandCarry.Item item, HandCarry carry)
    {
        var toFrame = Quaternion.Inverse(book.transform.rotation * Quaternion.Inverse(item.view));
        var cover = toFrame * item.cover.rotation; var coverPos = toFrame * (item.cover.position - book.transform.position);
        var (rightEnd, openStart, openEnd) = carry.Marks; float s = carry.Clock;
        string text = "";
        foreach (bool left in new[] { true, false })
        {
            bool open = s >= openEnd, held = left ? open || s >= .74f && s <= openStart : s >= rightEnd;
            if (!held && !(left && s > openStart)) continue;
            bool catching = !held;
            if (catching) open = true;
            var box = left ? open ? item.left : item.closed : s <= openStart ? item.closed : item.right;
            float face = left && !open ? carry.PickFace : 1;
            var hand = player.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var deep = Enumerable.Repeat(-99f, 6).ToArray();
            foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.bones.Contains(hand)) continue;
                var mesh = new Mesh(); skin.BakeMesh(mesh, true); var v = mesh.vertices; var w = skin.sharedMesh.boneWeights;
                for (int i = 0; i < v.Length; i++)
                {
                    var bone = skin.bones[w[i].boneIndex0]; if (bone == null || !bone.IsChildOf(hand)) continue;
                    int f = System.Array.FindIndex(new[] { "Thumb", "Index", "Mid", "Ring", "Pinky" }, n => bone.name.Contains(n));
                    Vector3 p = toFrame * (skin.transform.localToWorldMatrix.MultiplyPoint3x4(v[i]) - book.transform.position);
                    if (left && open) p = item.coverOpen.position + item.coverOpen.rotation * Quaternion.Inverse(cover) * (p - coverPos);
                    if (p.x < box.min.x + .001f || p.x > box.max.x - .001f || p.y < box.min.y + .001f || p.y > box.max.y - .001f) continue;
                    float side = f == 0 ? -face : face;
                    float d = side > 0 ? box.max.z - p.z : p.z - box.min.z;
                    int slot = f < 0 ? 5 : f; if (f < 0 && d > box.size.z + .02f || f == 0 && !bone.name.EndsWith("3")) continue;
                    if (catching) { d = Mathf.Min(box.max.z - p.z, p.z - box.min.z + .012f); slot = 5; } // kapağın içinde ya da hemen önünde
                    deep[slot] = Mathf.Max(deep[slot], d);
                }
                Object.DestroyImmediate(mesh);
            }
            text += (left ? "L " : "R ") + string.Join(" ", deep.Select((d, i) => "timrlp"[i] + (d < -90 ? "--" : (d * 1000).ToString("0.0", CultureInfo.InvariantCulture)))) + "   ";
        }
        return text;
    }

    // Düzenleme kipinde derili mesh eski pozla çizilir: pişmiş kopyası çizilir.
    internal static List<(SkinnedMeshRenderer skin, GameObject copy)> Copies(Animator player, InteractableBook book)
    {
        var list = new List<(SkinnedMeshRenderer, GameObject)>();
        foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>().Concat(book != null ? new[] { book.bookSkinnedMeshRenderer } : new SkinnedMeshRenderer[0]))
        {
            if (!skin.enabled) continue;
            var mesh = new Mesh(); skin.BakeMesh(mesh, true);
            var copy = new GameObject(skin.name) { layer = skin.gameObject.layer };
            copy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation); copy.transform.localScale = skin.transform.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh = mesh; copy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            skin.forceRenderingOff = true; list.Add((skin, copy));
        }
        return list;
    }

    internal static void Drop(List<(SkinnedMeshRenderer skin, GameObject copy)> list)
    {
        foreach (var (skin, copy) in list) { skin.forceRenderingOff = false; Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(copy); }
    }

    internal static Texture2D Shoot(Vector3 position, Quaternion rotation, float fov, int width, int height, float near, bool close = false)
    {
        var host = new GameObject("Shot"); host.transform.SetPositionAndRotation(position, rotation);
        var lens = host.AddComponent<Camera>(); lens.fieldOfView = fov; lens.nearClipPlane = near;
        var lamp = new GameObject("Lamp"); lamp.transform.position = position + rotation * new Vector3(.12f, .18f, -.05f);
        var light = lamp.AddComponent<Light>(); light.type = LightType.Point; light.range = 3; light.intensity = close ? 10 : 14;
        var target = new RenderTexture(width, height, 24); lens.targetTexture = target; lens.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0); image.Apply();
        RenderTexture.active = null; lens.targetTexture = null;
        Object.DestroyImmediate(target); Object.DestroyImmediate(lamp); Object.DestroyImmediate(host);
        return image;
    }

    static string F(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
