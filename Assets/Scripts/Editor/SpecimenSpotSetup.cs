#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Numune şişesi yer noktaları: açık sahnedeki masa/dolap üst yüzeylerini tarar.
public static class SpecimenSpotSetup
{
    // Oda kökü adı → oyuncunun gördüğü oda adı (Türkçe kaynak; yerelleştirme tablosunda).
    private static readonly (string root, string room)[] Rooms = {
        ("Office_Room", "Ofis"), ("Chemistry_Lab", "Kimya laboratuvarı"), ("ParticleAccelerator_Room", "Hızlandırıcı odası"),
        ("Valve_Room", "Vana odası"), ("Fuse_Room", "Sigorta odası"), ("Corridor", "Koridor") };
    private static readonly string[] Desks = { "SM_LibraryLongTable", "SM_ChemistryDesk1", "SM_ChemistryDesk2", "SM_ChemistryDesk3", "SM_ChemistryDesk4", "SM_ParticleTable" };

    // Yerin mobilya adı: masa kendisi ya da çekmecenin en yakın masası (Türkçe kaynak; yerelleştirme tablosunda).
    private static readonly (string desk, string name)[] Furnitures = {
        ("SM_LibraryLongTable", "Kütüphane masası"), ("SM_ChemistryDesk", "Kimya tezgâhı"), ("SM_ParticleTable", "Hızlandırıcı masası") };

    private static string Furniture(Transform parent, Vector3 world)
    {
        foreach (var (desk, name) in Furnitures) if (parent.name.StartsWith(desk)) return name;
        var nearest = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID).Where(r => Desks.Contains(r.name))
            .OrderBy(r => Vector2.Distance(new Vector2(r.bounds.center.x, r.bounds.center.z), new Vector2(world.x, world.z))).FirstOrDefault();
        if (nearest != null) foreach (var (desk, name) in Furnitures) if (nearest.name.StartsWith(desk)) return name;
        return null;
    }

    private static string RoomOf(Transform t)
    {
        for (; t != null; t = t.parent) foreach (var (root, room) in Rooms) if (t.name == root) return room;
        return null;
    }

    // Açık sahnedeki yer noktalarını yeniden kurar: masa üstleri (aşağı ışın, boş yer) ve açılabilir çekmeceler.
    [MenuItem("Senzora/Numune Şişeleri/Yerleri Kur")]
    public static void BuildSpots()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (var old in Object.FindObjectsByType<SpecimenSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!old.book) Undo.DestroyObjectImmediate(old.gameObject);
        int desks = 0, drawers = 0;
        foreach (var drawer in Object.FindObjectsByType<InteractableDrawer>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            string room = RoomOf(drawer.transform);
            var renderer = drawer.GetComponentInChildren<Renderer>();
            if (room == null || renderer == null || renderer.bounds.size.y < .06f) continue;
            // Zemin: çekmeceyi geçici aç, ortasından aşağı ışın; çekmecenin en alttaki isabeti iç zemindir.
            Vector3 closed = drawer.transform.localPosition;
            drawer.transform.localPosition = closed + drawer.localMoveDirection.normalized * drawer.openDistance;
            Physics.SyncTransforms();
            var b = renderer.bounds;
            var floor = Physics.RaycastAll(new Vector3(b.center.x, b.max.y + .2f, b.center.z), Vector3.down, b.size.y + .4f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.transform.IsChildOf(drawer.transform) && h.normal.y > .9f).OrderBy(h => h.point.y).ToArray();
            Vector3 point = floor.Length >= 2 ? floor[0].point : new Vector3(b.center.x, b.min.y + .018f, b.center.z);
            bool roomy = b.max.y - point.y > .11f; // şişe (sehpasız ~11 cm) çekmeceye sığmalı
            if (roomy) { Spot(drawer.transform, point, room, true); drawers++; }
            drawer.transform.localPosition = closed;
            Physics.SyncTransforms();
        }
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID).Where(r => Desks.Contains(r.name)))
        {
            string room = RoomOf(renderer.transform);
            if (room == null) continue;
            var b = renderer.bounds;
            var chosen = new List<Vector3>();
            for (int i = 0; i < 25 && chosen.Count < 2; i++)
            {
                // Masanın ortasından kenarlara doğru tarayan sabit desen (belirlenimli).
                float u = (i % 5) / 4f - .5f, v = (i / 5) / 4f - .5f;
                var from = new Vector3(b.center.x + u * b.size.x * .75f, b.max.y + .3f, b.center.z + v * b.size.z * .75f);
                // Masanın üst rafını (çalışma yüzeyinin üstündeki) atla; çalışma yüksekliğindeki ilk isabet masanın kendisi olmalı.
                var hits = Physics.RaycastAll(from, Vector3.down, b.size.y + .6f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.point.y <= 1.3f).OrderBy(h => h.distance).ToArray();
                if (hits.Length == 0) continue;
                var hit = hits[0];
                // Çarpıştırıcı masanın kendisinde ya da masayı taşıyan üst nesnede olabilir: masanın sınırları içinde mi?
                if (!hit.collider.transform.IsChildOf(renderer.transform) && !renderer.transform.IsChildOf(hit.collider.transform)
                    && !(hit.collider.bounds.Contains(hit.point) && renderer.bounds.Contains(hit.point - Vector3.up * .01f))) continue;
                if (hit.normal.y < .9f || hit.point.y < .55f) continue;
                if (chosen.Any(c => (c - hit.point).sqrMagnitude < .16f)) continue;
                // Masada başka eşya var mı: tetikleyici oda hacimlerini ve binanın kendisi gibi dev çarpıştırıcıları sayma.
                bool crowded = Physics.OverlapSphere(hit.point + Vector3.up * .07f, .05f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(renderer.transform) && c.bounds.size.magnitude < 5);
                if (crowded) continue;
                chosen.Add(hit.point);
                Spot(renderer.transform, hit.point, room, false); desks++;
            }
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"SPECIMEN SPOTS built desks={desks} drawers={drawers}");
    }

    // Play'siz önizleme: örnek numunelerle şişeleri yerleştirir, ilk yerleri yakından çeker (Temp/SpecimenVials), sonra siler.
    [MenuItem("Senzora/Numune Şişeleri/Editörde Önizle")]
    public static void Preview()
    {
        var specimens = Enumerable.Range(0, 6).Select(i => new NotebookBlockData { itemID = "onizleme/" + i, title = "Numune N-" + (12 + i * 7) }).ToList();
        var camera = Camera.main;
        var render = new RenderTexture(1024, 768, 24); var pixels = new Texture2D(1024, 768, TextureFormat.RGB24, false);
        var pose = (camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.nearClipPlane);
        System.IO.Directory.CreateDirectory("Temp/SpecimenVials");
        try
        {
            SpecimenVials.Place(1945, specimens);
            var filled = Object.FindObjectsByType<SpecimenSpot>(FindObjectsSortMode.None).Where(s => s.transform.childCount > 0).ToArray();
            var vials = filled.Where(s => !s.drawer).Take(2).Concat(filled.Where(s => s.drawer).Take(2)).ToArray();
            for (int i = 0; i < vials.Length; i++)
            {
                // Çekmeceyi geçici aç; karanlık odada görünsün diye yalnız çekim için geçici ışık.
                var drawer = vials[i].GetComponentInParent<InteractableDrawer>();
                Vector3 closed = drawer != null ? drawer.transform.localPosition : Vector3.zero;
                if (drawer != null) drawer.transform.localPosition = closed + drawer.localMoveDirection.normalized * drawer.openDistance;
                var target = vials[i].transform.GetChild(0).position + Vector3.up * .05f;
                var lamp = new GameObject("Önizleme Işığı").AddComponent<Light>();
                lamp.type = LightType.Point; lamp.range = 1.5f; lamp.intensity = 6; lamp.transform.position = target + new Vector3(.2f, .4f, -.2f);
                var eye = target + (drawer != null ? new Vector3(.08f, .32f, -.12f) : new Vector3(.18f, .16f, -.22f));
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                camera.fieldOfView = 35; camera.nearClipPlane = .01f; camera.targetTexture = render; camera.Render();
                RenderTexture.active = render; pixels.ReadPixels(new Rect(0, 0, 1024, 768), 0, 0); pixels.Apply();
                Object.DestroyImmediate(lamp.gameObject);
                if (drawer != null) drawer.transform.localPosition = closed;
                System.IO.File.WriteAllBytes($"Temp/SpecimenVials/{i}-{(vials[i].drawer ? "drawer" : "desk")}.png", pixels.EncodeToPNG());
            }
            Debug.Log("SPECIMEN VIALS PREVIEW " + string.Join(" | ", specimens.Select(s => SpecimenVials.LocationOf(s.itemID))));
        }
        finally
        {
            SpecimenVials.Clear();
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = pose.fieldOfView; camera.nearClipPlane = pose.nearClipPlane;
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(pixels); Object.DestroyImmediate(render);
        }
    }

    // Play'siz: gizli dosyaları geçici yerleştirir, iki masa + iki çekmece yerini çeker (Temp/BookPlacement), sonra geri alır.
    [MenuItem("Senzora/Kitap Türleri/Dosya Yerleşimini Önizle")]
    public static void PreviewBooks()
    {
        var books = Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None)
            .Where(b => b.TryGetComponent<PuzzleBookIdentity>(out var id) && id.variablePlacement).ToList();
        var saved = books.Select(b => (b, b.transform.parent, b.transform.localPosition, b.transform.localRotation, b.GetComponent<PuzzleBookIdentity>().location, b.shelfPullDirection)).ToList();
        var camera = Camera.main;
        var pose = (camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.nearClipPlane);
        var render = new RenderTexture(1280, 800, 24); var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        System.IO.Directory.CreateDirectory("Temp/BookPlacement");
        try
        {
            BookPlacement.Place(1945, books);
            var used = books.Select(b => b.transform.parent.GetComponent<SpecimenSpot>()).Distinct().ToList();
            var shots = used.Where(s => !s.drawer).Take(2).Concat(used.Where(s => s.drawer).Take(2)).ToList();
            for (int i = 0; i < shots.Count; i++)
            {
                var drawer = shots[i].GetComponentInParent<InteractableDrawer>();
                Vector3 closed = drawer != null ? drawer.transform.localPosition : Vector3.zero;
                if (drawer != null) drawer.transform.localPosition = closed + drawer.localMoveDirection.normalized * drawer.openDistance;
                var target = shots[i].transform.position + Vector3.up * .03f;
                var lamp = new GameObject("Önizleme Işığı").AddComponent<Light>();
                lamp.type = LightType.Point; lamp.range = 2.5f; lamp.intensity = 8; lamp.transform.position = target + new Vector3(.3f, .6f, -.3f);
                var eye = target + (drawer != null ? new Vector3(.15f, .55f, -.3f) : new Vector3(.35f, .45f, -.55f));
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                camera.fieldOfView = 45; camera.nearClipPlane = .01f; camera.targetTexture = render; camera.Render();
                RenderTexture.active = render; pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); pixels.Apply();
                System.IO.File.WriteAllBytes($"Temp/BookPlacement/{i}-{(shots[i].drawer ? "drawer" : "desk")}.png", pixels.EncodeToPNG());
                Object.DestroyImmediate(lamp.gameObject);
                if (drawer != null) drawer.transform.localPosition = closed;
            }
            Debug.Log("BOOK PLACEMENT PREVIEW " + string.Join(" | ", books.Take(6).Select(b => b.GetComponent<PuzzleBookIdentity>().title + " → " + b.GetComponent<PuzzleBookIdentity>().location)));
        }
        finally
        {
            foreach (var (b, parent, pos, rot, location, pull) in saved)
            {
                b.transform.SetParent(parent, false); b.transform.localPosition = pos; b.transform.localRotation = rot;
                b.GetComponent<PuzzleBookIdentity>().location = location; b.shelfPullDirection = pull;
            }
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = pose.fieldOfView; camera.nearClipPlane = pose.nearClipPlane;
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(pixels); Object.DestroyImmediate(render);
        }
    }

    // Gizli dosya yerleri: masalarda dosya boyunda boş alan (kutu taraması), dosyanın sığdığı çekmeceler.
    [MenuItem("Senzora/Kitap Türleri/Dosya Yerlerini Kur")]
    public static void BuildBookSpots()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (var old in Object.FindObjectsByType<SpecimenSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (old.book) Undo.DestroyObjectImmediate(old.gameObject);
        var half = new Vector3(.19f, .03f, .19f); // kapalı dosya ~0,33 x 0,25 m, dönüş payıyla
        int desks = 0, drawers = 0;
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID).Where(r => Desks.Contains(r.name)))
        {
            string room = RoomOf(renderer.transform);
            if (room == null) continue;
            var b = renderer.bounds;
            var chosen = new List<Vector3>();
            for (int i = 0; i < 49 && chosen.Count < 3; i++)
            {
                float u = (i % 7) / 6f - .5f, v = (i / 7) / 6f - .5f;
                var from = new Vector3(b.center.x + u * b.size.x * .8f, b.max.y + .3f, b.center.z + v * b.size.z * .8f);
                var hits = Physics.RaycastAll(from, Vector3.down, b.size.y + .6f, ~0, QueryTriggerInteraction.Ignore).Where(h => h.point.y <= 1.3f).OrderBy(h => h.distance).ToArray();
                if (hits.Length == 0 || !hits[0].collider.transform.IsChildOf(renderer.transform) || hits[0].normal.y < .9f || hits[0].point.y < .55f) continue;
                var point = hits[0].point;
                if (chosen.Any(c => (c - point).sqrMagnitude < .45f * .45f)) continue;
                // Dosyanın kaplayacağı alan boş ve tamamen masanın üstünde olmalı.
                bool crowded = Physics.OverlapBox(point + Vector3.up * (half.y + .01f), half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(renderer.transform) && c.bounds.size.magnitude < 5);
                bool onDesk = new[] { new Vector3(half.x, 0, half.z), new Vector3(-half.x, 0, half.z), new Vector3(half.x, 0, -half.z), new Vector3(-half.x, 0, -half.z) }
                    .All(o => Physics.Raycast(point + o + Vector3.up * .05f, Vector3.down, out var h2, .1f, ~0, QueryTriggerInteraction.Ignore) && h2.collider.transform.IsChildOf(renderer.transform));
                if (crowded || !onDesk) continue;
                chosen.Add(point);
                Spot(renderer.transform, point, room, false, true); desks++;
            }
        }
        foreach (var drawer in Object.FindObjectsByType<InteractableDrawer>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
        {
            string room = RoomOf(drawer.transform);
            var renderer = drawer.GetComponentInChildren<Renderer>();
            if (room == null || renderer == null) continue;
            var size = renderer.bounds.size;
            if (Mathf.Min(size.x, size.z) < .3f || size.y < .05f) continue; // dosya sığmalı
            var spot = drawer.GetComponentsInChildren<SpecimenSpot>().FirstOrDefault(s => !s.book);
            Vector3 floor = spot != null ? spot.transform.position : new Vector3(renderer.bounds.center.x, renderer.bounds.min.y + .018f, renderer.bounds.center.z);
            Spot(drawer.transform, floor, room, true, true); drawers++;
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"BOOK SPOTS built desks={desks} drawers={drawers}");
    }

    private static void Spot(Transform parent, Vector3 world, string room, bool drawer, bool book = false)
    {
        var go = new GameObject((book ? "Dosya Yeri · " : "Numune Şişesi Yeri · ") + room + (drawer ? " · çekmece" : " · masa"));
        Undo.RegisterCreatedObjectUndo(go, "Numune Şişesi Yeri");
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(world, Quaternion.identity);
        var spot = go.AddComponent<SpecimenSpot>(); spot.room = room; spot.drawer = drawer; spot.book = book;
        spot.surface = Furniture(parent, world); // defterde kısa ad: "Ofis · masa üstü" uzun ve belirsizdi
    }

    [MenuItem("Senzora/Numune Şişeleri/Yüzeyleri Listele")]
    public static void ListSurfaces()
    {
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                     .Where(r => System.Text.RegularExpressions.Regex.IsMatch(r.name, "(?i)desk|table|cabinet|masa|dolap|drawer|shelf|bench|counter")))
        {
            var room = r.transform; string path = r.name;
            while (room.parent != null) { room = room.parent; path = room.name + "/" + path; }
            var b = r.bounds;
            sb.AppendLine($"{path} | top {b.max.y:F2} size {b.size.x:F2}x{b.size.z:F2} center {b.center.x:F1},{b.center.z:F1} col {(r.GetComponent<Collider>() != null)}");
        }
        System.IO.File.WriteAllText("Temp/specimen-surfaces.txt", sb.ToString());
        Debug.Log("SPECIMEN SURFACES Temp/specimen-surfaces.txt");
    }
}
#endif
