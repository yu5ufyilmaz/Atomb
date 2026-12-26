using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Desk intro pen without Play: evaluates the intro timeline at a few writing moments, poses the right hand with
// IntroPen.Hold and measures the pencil against the baked hand surface (triangles, not vertices: a pencil through the
// middle of a finger has no skin vertex inside it); saves close-ups of the grip. A grip written to GripFile is tried in
// place of IntroPen.Grip, so a pose can be tuned without recompiling.
public static class IntroPenChecks
{
    const string Folder = "outputs/intro-pen-2026-12-15";
    const string Result = "Temp/intro-pen.result";
    const string GripFile = "Temp/intro-pen-grip.txt"; // written by tools/intro-pen-grip.py: 17 lines "x y z", the order of IntroPen.Grip
    const float DeskTop = 1.322f;
    static readonly float[] Times = { 9.2f, 11f, 12.5f, 13.5f };
    static readonly string[] Fingers = { "thumb", "index", "middle", "ring", "little" };
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [MenuItem("Senzora/Doğrulama/Giriş Kalemi El Çakışması")]
    public static void Run()
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) { File.WriteAllText(Result, "FAIL: Play veya derleme sırasında çalışmaz"); return; }
        if (scene.isDirty) { File.WriteAllText(Result, "FAIL: sahnede kaydedilmemiş değişiklik var"); return; }
        var menu = Object.FindFirstObjectByType<InGameMenuController>();
        var pen = Object.FindFirstObjectByType<IntroPen>();
        if (menu == null || menu.introTimeline == null || menu.playerAnimator == null || pen == null || pen.source == null)
        { File.WriteAllText(Result, "FAIL: InGameMenuController/introTimeline/playerAnimator/IntroPen yok"); return; }
        var director = menu.introTimeline; var player = menu.playerAnimator;
        Vector3[] grip = null;
        if (File.Exists(GripFile))
            grip = File.ReadAllLines(GripFile).Select(line => line.Split('#')[0].Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries))
                .Where(parts => parts.Length == 3).Select(parts => new Vector3(float.Parse(parts[0], Invariant), float.Parse(parts[1], Invariant), float.Parse(parts[2], Invariant))).ToArray();
        if (grip != null && grip.Length != IntroPen.Grip.Length) { File.WriteAllText(Result, $"FAIL: {GripFile} {grip.Length} satır, {IntroPen.Grip.Length} olmalı"); return; }
        Directory.CreateDirectory(Folder);
        var log = new StringBuilder(grip != null ? "grip: " + GripFile + "\n" : "grip: IntroPen.Grip\n");
        var host = new GameObject("Pen Check") { hideFlags = HideFlags.DontSave };
        GameObject copies = null;
        try
        {
            float halfLength = IntroPen.CopyPen(pen.source, host.transform, pen.tipTowardPositive, out float radius);
            log.AppendLine($"pen length {F(halfLength * 200)} cm radius {F(radius * 1000)} mm");
            director.RebuildGraph();
            log.Append("tip above desk mm:");
            for (float time = 8.9f; time < 14.36f; time += 0.3f) // the writing hand should keep the tip near the paper
            {
                director.time = time; director.Evaluate(); IntroHandClearance.KeepOldReach(player);
                IntroPen.Hold(player, 1, halfLength, out var p, out var r, grip);
                log.Append($" {F(time)}s {F((p.y + (r * Vector3.forward).y * halfLength - DeskTop) * 1000)}");
            }
            log.AppendLine();
            foreach (float time in Times)
            {
                director.time = time; director.Evaluate(); IntroHandClearance.KeepOldReach(player);
                IntroPen.Hold(player, 1, halfLength, out var position, out var rotation, grip);
                host.transform.SetPositionAndRotation(position, rotation);
                var tipward = rotation * Vector3.forward; var tip = position + tipward * halfLength;
                copies = new GameObject("Pen Check Skin") { hideFlags = HideFlags.DontSave };
                var surface = HandSurface(player, copies.transform);
                if (time == Times[0]) { Joints(player, log); Depth(surface, tip, tipward, halfLength * 2, radius, player, log); }
                Shots(player, time, time == Times[2]);
                foreach (var filter in copies.GetComponentsInChildren<MeshFilter>()) Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(copies);
            }
        }
        catch (System.Exception problem) { log.AppendLine("FAIL: " + problem); }
        finally
        {
            Object.DestroyImmediate(host);
            if (copies != null) Object.DestroyImmediate(copies);
            director.Stop();
            // Evaluate and Hold leave the scene posed; reload it from disk without saving.
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        }
        File.WriteAllText(Result, log.ToString());
        Debug.Log("INTRO PEN CHECK\n" + log);
    }

    static void Frame(Animator player, out Vector3 across, out Vector3 along, out Vector3 back)
    {
        Vector3 P(HumanBodyBones bone) => player.GetBoneTransform(bone).position;
        along = (P(HumanBodyBones.RightMiddleProximal) - HandRig.Origin(player.GetBoneTransform(HumanBodyBones.RightHand)).position).normalized;
        across = Vector3.ProjectOnPlane(P(HumanBodyBones.RightIndexProximal) - P(HumanBodyBones.RightLittleProximal), along).normalized;
        back = Vector3.Cross(across, along);
    }

    // The right hand's joints in its own frame (mm from the index knuckle): what a grip is designed from.
    static void Joints(Animator player, StringBuilder log)
    {
        Frame(player, out var across, out var along, out var back);
        var origin = player.GetBoneTransform(HumanBodyBones.RightIndexProximal).position;
        string Local(Vector3 p) { p -= origin; return $"({F(Vector3.Dot(p, across) * 1000)} {F(Vector3.Dot(p, along) * 1000)} {F(Vector3.Dot(p, back) * 1000)})"; }
        log.AppendLine($"joints mm (across along back) | wrist {Local(player.GetBoneTransform(HumanBodyBones.RightHand).position)}");
        for (int finger = 0; finger < 5; finger++)
        {
            var j = Enumerable.Range(0, 3).Select(i => player.GetBoneTransform(HumanBodyBones.RightThumbProximal + finger * 3 + i)).ToArray();
            var axis1 = Quaternion.Inverse(j[0].rotation) * (j[1].position - j[0].position);
            var axis2 = Quaternion.Inverse(j[1].rotation) * (j[2].position - j[1].position);
            var tipAxis = j[2].rotation * axis2.normalized;
            log.AppendLine($"  {Fingers[finger]} | {Local(j[0].position)} {Local(j[1].position)} {Local(j[2].position)} | len {F(axis1.magnitude * 1000)} {F(axis2.magnitude * 1000)} | bone axes apart {F(Vector3.Angle(axis1, axis2))} deg | distal dir {Local(origin + tipAxis * 0.001f)} | parent {j[2].parent.name}/{j[1].name} children {j[2].childCount}");
        }
    }

    // The pencil axis against the hand surface every 4 mm: how deep the pencil sits in the flesh (> 0), or how far it is from it.
    static void Depth(List<Vector3[]> surface, Vector3 tip, Vector3 tipward, float length, float radius, Animator player, StringBuilder log)
    {
        Frame(player, out var across, out var along, out var back);
        var ray = (back + across * 0.137f + along * 0.071f).normalized; // out through the back of the hand, off the mesh's edges
        var parts = Parts(player).ToList();
        float worst = float.MinValue;
        log.AppendLine($"pencil vs hand ({surface.Count} triangles) | cm from tip | depth mm (+ in flesh) | nearest part");
        for (float s = 0; s <= length; s += 0.004f)
        {
            var p = tip - tipward * s;
            float gap = surface.Min(t => PointTriangle(p, t[0], t[1], t[2]));
            bool inside = surface.Count(t => RayHits(p, ray, t[0], t[1], t[2])) % 2 == 1;
            float depth = inside ? gap + radius : radius - gap;
            worst = Mathf.Max(worst, depth);
            if (depth > -0.004f)
                log.AppendLine($"  {F(s * 100)} | {F(depth * 1000)}{(inside ? " AXIS INSIDE" : "")} | {parts.OrderBy(part => PointSegment(p, part.a, part.b)).First().name}");
        }
        log.AppendLine($"deepest {F(worst * 1000)} mm");
    }

    // Right finger segments (fingertip = distal joint + one segment) and the palm, to name where the pencil is.
    static IEnumerable<(string name, Vector3 a, Vector3 b)> Parts(Animator player)
    {
        Vector3 P(HumanBodyBones bone) => player.GetBoneTransform(bone).position;
        var wrist = P(HumanBodyBones.RightHand);
        for (int finger = 0; finger < 5; finger++)
        {
            var first = HumanBodyBones.RightThumbProximal + finger * 3;
            Vector3 p1 = P(first), p2 = P(first + 1), p3 = P(first + 2);
            var distal = player.GetBoneTransform(first + 2);
            var tip = p3 + distal.rotation * (Quaternion.Inverse(distal.parent.rotation) * (p3 - p2)) * 0.9f;
            if (finger > 0) yield return ($"palm-{Fingers[finger]}", wrist, p1);
            yield return ($"{Fingers[finger]}-1", p1, p2);
            yield return ($"{Fingers[finger]}-2", p2, p3);
            yield return ($"{Fingers[finger]}-3", p3, tip);
        }
    }

    static float PointSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        return Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude));
    }

    // Closest point on a triangle (Ericson, Real-Time Collision Detection 5.1.5).
    static float PointTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return Vector3.Distance(p, a);
        var bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return Vector3.Distance(p, b);
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return Vector3.Distance(p, a + ab * (d1 / (d1 - d3)));
        var cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return Vector3.Distance(p, c);
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return Vector3.Distance(p, a + ac * (d2 / (d2 - d6)));
        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return Vector3.Distance(p, b + (c - b) * ((d4 - d3) / (d4 - d3 + d5 - d6)));
        float denom = 1 / (va + vb + vc);
        return Vector3.Distance(p, a + ab * (vb * denom) + ac * (vc * denom));
    }

    static bool RayHits(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c) // Moller-Trumbore
    {
        Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(direction, e2);
        float det = Vector3.Dot(e1, h);
        if (Mathf.Abs(det) < 1e-12f) return false;
        var s = origin - a; float u = Vector3.Dot(s, h) / det;
        if (u < 0 || u > 1) return false;
        var q = Vector3.Cross(s, e1); float v = Vector3.Dot(direction, q) / det;
        return v >= 0 && u + v <= 1 && Vector3.Dot(e2, q) / det > 0;
    }

    // Triangles (world space) of every skinned mesh driven by the right hand, within 25 cm of the middle knuckle. Edit
    // mode does not re-skin between Evaluate and Camera.Render, so the shots draw baked copies (under copies) instead.
    static List<Vector3[]> HandSurface(Animator player, Transform copies)
    {
        var knuckle = player.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var result = new List<Vector3[]>();
        foreach (var skin in player.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || !skin.bones.Contains(knuckle)) continue;
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            skin.BakeMesh(mesh, true);
            var toWorld = skin.transform.localToWorldMatrix;
            var points = mesh.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
            var corners = mesh.triangles;
            for (int i = 0; i < corners.Length; i += 3)
                if (Vector3.Distance(points[corners[i]], knuckle.position) < 0.25f)
                    result.Add(new[] { points[corners[i]], points[corners[i + 1]], points[corners[i + 2]] });
            var copy = new GameObject(skin.name) { hideFlags = HideFlags.DontSave };
            copy.transform.SetParent(copies, false);
            copy.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            copy.transform.localScale = skin.transform.lossyScale;
            copy.AddComponent<MeshFilter>().sharedMesh = mesh;
            copy.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            skin.forceRenderingOff = true; // the scene is reloaded from disk afterwards
        }
        return result;
    }

    // From the head camera; with all, also the right hand in its own frame (thumb side, palm, back, fingertips, wrist).
    static void Shots(Animator player, float time, bool all)
    {
        Frame(player, out var across, out var along, out var back);
        string stamp = time.ToString("00.0", Invariant);
        var anchor = player.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "CameraAnchor");
        var grip = new Bounds(player.GetBoneTransform(HumanBodyBones.RightIndexProximal).position - back * 0.03f, Vector3.one * 0.11f);
        if (anchor != null) CloseUp(grip, (anchor.position - grip.center).normalized, $"eye-{stamp}");
        if (!all) return;
        CloseUp(grip, across, "thumb"); CloseUp(grip, -back, "palm"); CloseUp(grip, back, "back");
        CloseUp(grip, along, "tip"); CloseUp(grip, -along, "wrist"); CloseUp(grip, -across, "little");
        CloseUp(grip, (across + along - back * 0.5f).normalized, "pinch"); CloseUp(grip, (across + back - along * 0.3f).normalized, "web");
    }

    static void CloseUp(Bounds bounds, Vector3 from, string name)
    {
        var host = new GameObject("Close Camera") { hideFlags = HideFlags.HideAndDontSave };
        var lens = host.AddComponent<Camera>();
        lens.fieldOfView = 30; lens.nearClipPlane = .02f;
        host.transform.position = bounds.center + from * (bounds.size.magnitude * 1.6f);
        host.transform.LookAt(bounds.center, Mathf.Abs(Vector3.Dot(from, Vector3.up)) < .95f ? Vector3.up : Vector3.forward);
        // Its own light: the desk lamp leaves the palm side black.
        var lamp = new GameObject("Close Light") { hideFlags = HideFlags.HideAndDontSave };
        lamp.transform.SetPositionAndRotation(host.transform.position + host.transform.up * 0.1f, host.transform.rotation);
        var light = lamp.AddComponent<Light>(); light.type = LightType.Point; light.range = 2; light.intensity = 12;
        var target = new RenderTexture(720, 720, 24);
        lens.targetTexture = target;
        lens.Render();
        RenderTexture.active = target;
        var image = new Texture2D(720, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 720, 720), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
        Object.DestroyImmediate(image); lens.targetTexture = null; Object.DestroyImmediate(target);
        Object.DestroyImmediate(lamp); Object.DestroyImmediate(host);
    }

    static string F(float value) => value.ToString("0.0", Invariant);
}
