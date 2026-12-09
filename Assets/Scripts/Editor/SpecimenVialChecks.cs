#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Numune şişeleri (spec: docs/superpowers/specs/2026-12-09-period-art-pass-design.md "Numune şişeleri odada").
public static class SpecimenVialChecks
{
    [MenuItem("Senzora/Doğrulama/Numune Şişeleri (Edit Mode)")]
    public static void Run()
    {
        try
        {
            // Seçim: aynı tohum aynı yerler; yer yetiyorsa hepsi farklı; yer azsa baştan döner; yer yoksa boş.
            var a = SpecimenVials.Choose(42, 5, 9);
            Require(a.SequenceEqual(SpecimenVials.Choose(42, 5, 9)), "Aynı tohum farklı yer verdi.");
            Require(a.Distinct().Count() == 5 && a.All(i => i >= 0 && i < 9), "Yer yetiyorken şişeler aynı yere düştü.");
            Require(!SpecimenVials.Choose(43, 5, 9).SequenceEqual(a) || !SpecimenVials.Choose(44, 5, 9).SequenceEqual(a), "Tohum yerleri değiştirmiyor.");
            var few = SpecimenVials.Choose(1, 5, 2);
            Require(few.Length == 5 && few.Distinct().Count() == 2, "Yer azken iki yere dağıtılmalı.");
            Require(SpecimenVials.Choose(1, 3, 0).Length == 0, "Yer yokken şişe konmamalı.");

            var prefab = Resources.Load<GameObject>(SpecimenVials.ResourcePath);
            Require(prefab != null, "Resources/" + SpecimenVials.ResourcePath + " yok.");
            var renderer = prefab.GetComponentInChildren<MeshRenderer>();
            Require(renderer.sharedMaterials.Length == 5 && renderer.sharedMaterials.All(m => m != null), "5 malzeme (cam, sıvı, kapak, etiket, ahşap) bekleniyordu.");
            Require(renderer.bounds.size.y > .08f && renderer.bounds.size.y < .14f, "Şişe boyu gerçekçi değil: " + renderer.bounds.size.y);

            // Yerleştirme: geçici iki yer, üç numune; etiket ve konum kaydı.
            var spots = new List<GameObject>();
            try
            {
                foreach (var (room, drawer) in new[] { ("Ofis", false), ("Kimya laboratuvarı", true) })
                {
                    var go = new GameObject("Test Şişe Yeri " + room);
                    var spot = go.AddComponent<SpecimenSpot>(); spot.room = room; spot.drawer = drawer;
                    spots.Add(go);
                }
                var specimens = new List<NotebookBlockData> {
                    new NotebookBlockData { itemID = "test/n-12", title = "Numune N-12" },
                    new NotebookBlockData { itemID = "test/n-21", title = "Numune N-21" },
                    new NotebookBlockData { itemID = "test/n-08", title = "Numune N-08" } };
                int placed = SpecimenVials.Place(7, specimens, spots.Select(s => s.GetComponent<SpecimenSpot>()));
                Require(placed == 3, "3 şişe bekleniyordu: " + placed);
                foreach (var s in specimens)
                    Require(SpecimenVials.LocationOf(s.itemID) is string l && (l.StartsWith(GameLocalization.Translate("Ofis")) || l.StartsWith(GameLocalization.Translate("Kimya laboratuvarı"))), "Konum kaydı yok: " + s.itemID + " (" + SpecimenVials.LocationOf(s.itemID) + ")");
                Require(SpecimenVials.LocationOf("yok") == null, "Bilinmeyen numunenin konumu olmamalı.");
                Require(spots.Sum(s => s.transform.childCount) == 3, "Şişeler yerlerin altına konmalı.");
                SpecimenVials.Clear();
                Require(spots.Sum(s => s.transform.childCount) == 0 && SpecimenVials.LocationOf("test/n-12") == null, "Clear şişeleri silmedi.");
            }
            finally { SpecimenVials.Clear(); foreach (var s in spots) UnityEngine.Object.DestroyImmediate(s); }
            Debug.Log("SPECIMEN VIALS PASS");
        }
        catch (Exception e) { Debug.LogError("SPECIMEN VIALS FAIL — " + e.Message); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
