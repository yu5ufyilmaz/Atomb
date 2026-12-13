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
    static readonly Rect South = Box(XW, ZS, XE, 3.85f), SouthEast = Box(19, ZS, XE, 3.3f), SouthOfG = Box(14.1f, ZS, XE, 3.9f),
        Aisle = Box(14.1f, 4.75f, 20.15f, 7.26f), WestLow = Box(XW, 2.3f, 14.1f, 4.75f), WestMid = Box(XW, 4.75f, 14.1f, 7.26f),
        WestMidLow = Box(XW, 3.6f, 14.1f, 7.26f), WestHigh = Box(XW, 7.26f, 14.1f, ZN),
        WestStrip = Box(XW, 2.3f, 14.5f, ZN), SouthWest = Box(XW, ZS, 14.5f, 2.3f),
        North = Box(14.1f, 8.15f, XE, ZN), East = Box(20.15f, 3.3f, XE, ZN), EastAisle = Box(20.15f, 3.3f, XE, 7.26f),
        EastAisleWide = Box(20.15f, 3.9f, XE, 8.2f), EastHigh = Box(20.15f, 7.26f, XE, 9.3f),
        TopWest = Box(XW, ZS, 14.1f, ZN), TopEast = Box(20.15f, ZS, XE, ZN);

    struct V { public float x, z, yaw; public LeesHidingPose pose; public bool mirror, top; public Rect[] zones; }
    static V Peek(float x, float z, float yaw, bool mirror, params Rect[] zones) => new V { x = x, z = z, yaw = yaw, pose = LeesHidingPose.PeekCorner, mirror = mirror, zones = zones };
    static V Stand(float x, float z, float yaw, params Rect[] zones) => new V { x = x, z = z, yaw = yaw, pose = LeesHidingPose.StandEnd, zones = zones };
    static V Top(float x, float z, float yaw, params Rect[] zones) => new V { x = x, z = z, yaw = yaw, pose = LeesHidingPose.CrouchTop, top = true, zones = zones };

    static readonly (string name, V[] variants)[] Spots =
    {
        ("S1_G_DoguUcu", new[] { Peek(20.45f, 3.6f, 225, false, South, WestLow), Peek(20.45f, 5.0f, 270, true, Aisle, WestMid, WestHigh), Stand(20.45f, 3.75f, 0, East, North) }),
        ("S2_K_DoguUcu", new[] { Peek(20.4f, 7.0f, 270, false, Aisle, WestMidLow), Peek(20.4f, 8.4f, 270, true, North, WestHigh), Stand(20.4f, 7.7f, 160, East, SouthEast) }),
        ("S3_K_BatiUcu", new[] { Peek(13.8f, 7.0f, 90, true, Aisle, EastAisle), Peek(13.8f, 8.4f, 90, false, North, EastHigh), Stand(13.8f, 7.7f, 250, WestStrip, WestHigh, SouthWest) }),
        ("S4_G_BatiUcu", new[] { Peek(13.8f, 4.95f, 90, false, Aisle, EastAisleWide), Peek(13.8f, 3.65f, 110, true, SouthOfG), Stand(13.8f, 4.3f, 270, WestStrip, SouthWest) }),
        // Tepedeki Lees yüksekte olduğu için yanlardan da görülür: rafın batı ve doğu ucunda o tarafa dönük çömelir.
        ("S5_K_Tepesi", new[] { Top(17.1f, 7.45f, 180, Aisle), Top(17.1f, 7.95f, 0, North), Top(14.5f, 7.7f, 270, TopWest), Top(19.75f, 7.7f, 90, TopEast) }),
    };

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
                var anchor = new GameObject($"Hal{i + 1}_{v.pose}{(v.mirror ? "_Ayna" : "")}").transform;
                anchor.SetParent(spotObject.transform, false);
                anchor.SetPositionAndRotation(new Vector3(v.x, v.top ? ShelfTop : Floor(v.x, v.z), v.z), Quaternion.Euler(0, v.yaw, 0));
                spot.variants.Add(new LeesHidingVariant { anchor = anchor, pose = v.pose, mirror = v.mirror, zones = v.zones });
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
