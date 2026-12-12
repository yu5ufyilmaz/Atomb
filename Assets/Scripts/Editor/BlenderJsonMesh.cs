#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// tools/blender/* betiklerinin JSON çıktısını (verts, corners, uvs, materials) mesh varlığına çevirir.
// Blender (x, y derinlik, z yukarı) → Unity (x, y yukarı, z derinlik); yansıma olduğundan üçgen sırası çevrilir.
// Normaller aynı malzemede 35° içindeki komşu yüzlerden: sert kenarlar korunur.
public static class BlenderJsonMesh
{
    [Serializable]
    private class Json { public float[] verts, uvs; public int[] corners, materials; }

    public static Mesh Build(string jsonPath, int submeshes, string meshName, string assetPath)
    {
        var d = JsonUtility.FromJson<Json>(File.ReadAllText(jsonPath));
        int count = d.verts.Length / 3;
        var p = new Vector3[count];
        for (int i = 0; i < count; i++) p[i] = new Vector3(d.verts[i * 3], d.verts[i * 3 + 2], d.verts[i * 3 + 1]);
        int tris = d.materials.Length;
        var faceNormal = new Vector3[tris];
        var facesOf = new List<int>[count];
        for (int t = 0; t < tris; t++)
        {
            Vector3 a = p[d.corners[t * 3]], b = p[d.corners[t * 3 + 1]], c = p[d.corners[t * 3 + 2]];
            faceNormal[t] = -Vector3.Cross(b - a, c - a).normalized; // yansıma: sıra çevrilince normal de döner
            for (int k = 0; k < 3; k++) (facesOf[d.corners[t * 3 + k]] ??= new List<int>()).Add(t);
        }
        var positions = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>();
        var sub = new List<int>[submeshes];
        for (int s = 0; s < submeshes; s++) sub[s] = new List<int>();
        for (int t = 0; t < tris; t++)
        {
            int start = positions.Count;
            for (int k = 0; k < 3; k++)
            {
                int ci = t * 3 + k, v = d.corners[ci];
                Vector3 n = Vector3.zero;
                foreach (int f in facesOf[v]) if (d.materials[f] == d.materials[t] && Vector3.Dot(faceNormal[f], faceNormal[t]) > .82f) n += faceNormal[f];
                positions.Add(p[v]); normals.Add(n.normalized); uv.Add(new Vector2(d.uvs[ci * 2], d.uvs[ci * 2 + 1]));
            }
            sub[d.materials[t]].AddRange(new[] { start, start + 2, start + 1 });
        }
        // Var olan varlık Mesh API'siyle yeniden doldurulur (guid ve prefab bağı aynı kalır). 2026-12-11: CopySerialized
        // bellekteki mesh'in seri verisini (sınırlar dahil) değiştiriyor ama GPU tamponunu yenilemiyordu; oyunda eski geometri çiziliyordu.
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        var mesh = existing != null ? existing : new Mesh();
        mesh.Clear(); mesh.name = meshName; mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uv);
        mesh.subMeshCount = submeshes;
        for (int s = 0; s < submeshes; s++) mesh.SetTriangles(sub[s], s);
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        if (existing != null) EditorUtility.SetDirty(mesh);
        else AssetDatabase.CreateAsset(mesh, assetPath);
        return mesh;
    }
}
#endif
