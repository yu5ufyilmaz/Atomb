using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Kütüphanenin (Office_Room) Lees saklanma noktalarını kroki tablosundan kurar; varsa siler, yeniden kurar.
// Kroki: outputs/lees-poses-2026-12-13/kutuphane-S*.png. Koordinatlar dünya x/z; yaw 0 = kuzey (+z), 90 = doğu (+x).
public static class LeesLibraryHidingLayout
{
    const string ParentName = "LeesHidingSpotParent";
    const float ShelfTop = 3.10f; // Kitaplık K'nın üst yüzü; tavana 1,40 m

    // Oda kenarları: alanlar duvara kadar uzanır (kapsama menüsü kenar şeritlerini yakaladı).
    const float XW = 9.5f, XE = 23.5f, ZS = -2.3f, ZN = 11f;

    // Oda parçaları (x0, z0, x1, z1)
    static readonly Rect SouthEast = Box(19, ZS, XE, 3.3f), Aisle = Box(14.1f, 4.75f, 20.15f, 7.26f),
        WestHigh = Box(XW, 7.26f, 14.1f, ZN), WestStrip = Box(XW, 2.3f, 14.5f, ZN), SouthWest = Box(XW, ZS, 14.5f, 2.3f),
        North = Box(14.1f, 8.15f, XE, ZN), East = Box(20.15f, 3.3f, XE, ZN),
        TopWest = Box(XW, ZS, 14.1f, ZN), TopEast = Box(20.15f, ZS, XE, ZN);

    struct V { public float x, z, yaw, endDir, faceDir; public LeesHidingPose pose; public bool mirror, top; public Rect[] zones; }
    // Kafa uzatma: x/z rafın köşesi; endDir rafın ucunun baktığı yön (+1 doğu, -1 batı), faceDir oyuncunun tarafındaki yüz (+1 kuzey, -1 güney).
    static V Peek(float cornerX, float cornerZ, float endDir, float faceDir) => new V { x = cornerX, z = cornerZ, endDir = endDir, faceDir = faceDir, pose = LeesHidingPose.PeekCorner };
    static V Stand(float x, float z, float yaw, params Rect[] zones) => new V { x = x, z = z, yaw = yaw, pose = LeesHidingPose.StandEnd, zones = zones };
    static V Top(float x, float z, float yaw, params Rect[] zones) => new V { x = x, z = z, yaw = yaw, pose = LeesHidingPose.CrouchTop, top = true, zones = zones };

    // Kafa uzatma: Lees rafın uç yüzünün yanında, köşenin arkasında durur (köşe 0,38 m önünde) ve oyuncunun tarafına
    // doğru köşeden dışarı yatar. Yönü ve aynası elle verilmez: gövdenin saklı, kafanın görünür olduğu yer en çok olacak
    // şekilde seçilir; alanı da kafanın göründüğü yerlerden hesaplanır.
    // Kitaplık G: z 3.86–4.75, K: z 7.26–8.15; ikisi de x 14.11–20.15.
    const float EndE = 20.15f, EndW = 14.11f, GS = 3.86f, GN = 4.75f, KS = 7.26f, KN = 8.15f;
    const float CornerAhead = .38f, CornerAside = .05f; // köşenin köke göre yeri: önde ve yatılan tarafta (Blender pozuyla aynı)

    static readonly (string name, V[] variants)[] Spots =
    {
        ("S1_G_DoguUcu", new[] { Peek(EndE, GS, 1, -1), Peek(EndE, GN, 1, 1), Stand(20.45f, 3.75f, 0, East, North) }),
        ("S2_K_DoguUcu", new[] { Peek(EndE, KS, 1, -1), Peek(EndE, KN, 1, 1), Stand(20.4f, 7.7f, 160, East, SouthEast) }),
        ("S3_K_BatiUcu", new[] { Peek(EndW, KS, -1, -1), Peek(EndW, KN, -1, 1), Stand(13.8f, 7.7f, 250, WestStrip, WestHigh, SouthWest) }),
        ("S4_G_BatiUcu", new[] { Peek(EndW, GN, -1, 1), Peek(EndW, GS, -1, -1), Stand(13.8f, 4.3f, 270, WestStrip, SouthWest) }),
        // Tepedeki Lees yüksekte olduğu için yanlardan da görülür: rafın batı ve doğu ucunda o tarafa dönük çömelir.
        ("S5_K_Tepesi", new[] { Top(17.1f, 7.45f, 180, Aisle), Top(17.1f, 7.95f, 0, North), Top(14.5f, 7.7f, 270, TopWest), Top(19.75f, 7.7f, 90, TopEast) }),
    };

    // Köşe için en iyi duruş: yüzün dışına bakan yönden rafın gövdesine doğru 40–80° dönük adaylar ve iki yatış yönü
    // denenir; "kafa görünür, kalça saklı" hücresi en çok olan kazanır.
    static (Vector3 root, Quaternion rotation, bool mirror, Rect[] zones) PlacePeek(Bounds room, V v)
    {
        (Vector3, Quaternion, bool, Rect[]) best = default;
        int bestScore = -1;
        for (float angle = 40; angle <= 80; angle += 10)
            foreach (bool mirror in new[] { false, true })
            {
                float rad = angle * Mathf.Deg2Rad;
                var forward = new Vector3(-v.endDir * Mathf.Sin(rad), 0, v.faceDir * Mathf.Cos(rad));
                Quaternion rotation = Quaternion.LookRotation(forward);
                Vector3 lean = rotation * (mirror ? Vector3.right : Vector3.left);
                Vector3 flat = new Vector3(v.x, 0, v.z) - forward * CornerAhead - lean * CornerAside;
                var root = new Vector3(flat.x, Floor(flat.x, flat.z), flat.z);
                Rect[] zones = PeekZones(room, root, rotation, mirror, out int score);
                if (score > bestScore) { bestScore = score; best = (root, rotation, mirror, zones); }
            }
        return best;
    }

    // Kafanın göz hizasından göründüğü ve Lees'in önünde kalan yürünebilir hücreler, satır satır birleştirilmiş kutular
    // olarak. score: bunlardan kalçanın saklı kaldığı hücre sayısı.
    static Rect[] PeekZones(Bounds room, Vector3 root, Quaternion rotation, bool mirror, out int score)
    {
        const float cell = .25f;
        Vector3 head = PeekHead(root, rotation, mirror), hips = root + Vector3.up, forward = rotation * Vector3.forward;
        var zones = new System.Collections.Generic.List<Rect>();
        int hidden = 0;
        for (float z = room.min.z; z < room.max.z; z += cell)
        {
            float runStart = float.NaN;
            for (float x = room.min.x; ; x += cell)
            {
                bool inside = x < room.max.x && Sees(new Vector3(x + cell / 2, 0, z + cell / 2));
                if (inside && float.IsNaN(runStart)) runStart = x;
                if (!inside && !float.IsNaN(runStart)) { zones.Add(Rect.MinMaxRect(runStart, z, x, z + cell)); runStart = float.NaN; }
                if (x >= room.max.x) break;
            }
        }
        score = hidden;
        return zones.ToArray();

        bool Sees(Vector3 at)
        {
            if (Vector3.Dot(forward, at - root) < .3f) return false;
            if (!Physics.Raycast(new Vector3(at.x, 2.5f, at.z), Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore) || floor.point.y > room.min.y + .8f) return false;
            Vector3 eye = floor.point + Vector3.up * 1.6f;
            if (Physics.CheckSphere(eye, .1f, ~0, QueryTriggerInteraction.Ignore) || !Clear(eye, head)) return false;
            if (!Clear(eye, hips)) hidden++;
            return true;
        }
    }

    // Kafa uzatma pozunda kafanın yeri: kökten 0,29 m yana (aynasızda karakterin soluna), 1,5 m yukarı (Blender pozundan).
    public static Vector3 PeekHead(Vector3 root, Quaternion rotation, bool mirror) =>
        root + rotation * new Vector3(mirror ? .29f : -.29f, 1.5f, 0);

    // Engelsiz görüş; sahnedeki Lees ve oyuncu sayılmaz.
    public static bool Clear(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        foreach (var hit in Physics.RaycastAll(from, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<LeesEnemyAI>() == null && !hit.collider.CompareTag("Player")) return false;
        return true;
    }

    static Rect Box(float x0, float z0, float x1, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

    public static RoomManager FindLibrary() =>
        Object.FindObjectsByType<RoomManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.roomName == "Office_Room");

    [MenuItem("Senzora/Lees/Saklanma Noktaları/Kütüphaneyi Yerleştir")]
    public static void Build()
    {
        RoomManager room = FindLibrary();
        if (room == null) { Debug.LogError("Office_Room bulunamadı."); return; }
        Undo.RecordObject(room, "Lees saklanma noktaları");
        Transform old = room.transform.Find(ParentName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        room.leesHidingSpots.Clear();

        var parent = new GameObject(ParentName).transform;
        parent.SetParent(room.transform, false);
        Undo.RegisterCreatedObjectUndo(parent.gameObject, "Lees saklanma noktaları");
        Physics.SyncTransforms();
        foreach (var (name, variants) in Spots)
        {
            var spotObject = new GameObject(name);
            spotObject.transform.SetParent(parent, false);
            var first = variants[0];
            spotObject.transform.position = new Vector3(first.x, Floor(first.x, first.z), first.z);
            var spot = spotObject.AddComponent<LeesHidingSpot>();
            for (int i = 0; i < variants.Length; i++)
            {
                V v = variants[i];
                var placed = v.pose == LeesHidingPose.PeekCorner ? PlacePeek(room.GetComponent<BoxCollider>().bounds, v) : default;
                bool mirror = v.pose == LeesHidingPose.PeekCorner ? placed.mirror : v.mirror;
                var anchor = new GameObject($"Hal{i + 1}_{v.pose}{(mirror ? "_Ayna" : "")}").transform;
                anchor.SetParent(spotObject.transform, false);
                if (v.pose == LeesHidingPose.PeekCorner) anchor.SetPositionAndRotation(placed.root, placed.rotation);
                else anchor.SetPositionAndRotation(new Vector3(v.x, v.top ? ShelfTop : Floor(v.x, v.z), v.z), Quaternion.Euler(0, v.yaw, 0));
                Rect[] zones = v.pose == LeesHidingPose.PeekCorner ? placed.zones : v.zones;
                spot.variants.Add(new LeesHidingVariant { anchor = anchor, pose = v.pose, mirror = mirror, zones = zones });
            }
            room.leesHidingSpots.Add(spot);
        }
        EditorUtility.SetDirty(room);
        EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        EditorSceneManager.SaveScene(room.gameObject.scene);
        Debug.Log("LEES LIBRARY LAYOUT OK");
    }

    // Kitaplık uçları mobilyanın dışında; yukarıdan aşağı ilk katı yüzey zemindir.
    static float Floor(float x, float z) =>
        Physics.Raycast(new Vector3(x, 2.5f, z), Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
}
