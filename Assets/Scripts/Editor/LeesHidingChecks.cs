using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Lees saklanma noktaları: Edit Mode kontrolleri (Play yok). Sonuç Temp/*.result dosyasına PASS ya da hata olarak yazılır.
public static class LeesHidingChecks
{
    const string LogicResult = "Temp/lees-hiding-logic.result";
    static int assertions;
    static void Require(bool value, string message) { assertions++; if (!value) throw new InvalidOperationException("LEES HIDING CHECK: " + message); }

    [MenuItem("Senzora/Lees/Saklanma Noktaları/Mantık Kontrolü")]
    public static void Logic()
    {
        assertions = 0;
        try
        {
            var two = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 2, 2)), Variant(new Rect(3, 0, 2, 2)) };
            Require(LeesHidingSelection.FindVariant(two, new Vector2(1, 1)) == 0, "Birinci zonun içi birinci varyant.");
            Require(LeesHidingSelection.FindVariant(two, new Vector2(4, 1)) == 1, "İkinci zonun içi ikinci varyant.");
            Require(LeesHidingSelection.FindVariant(two, new Vector2(2.5f, 1)) == -1, "Zonlar arası boşluk -1.");

            var overlap = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 3, 3)), Variant(new Rect(1, 1, 3, 3)) };
            Require(LeesHidingSelection.FindVariant(overlap, new Vector2(2, 2)) == 0, "Çakışan zonlarda ilk varyant kazanır.");

            var multi = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 1, 1), new Rect(5, 5, 1, 1)) };
            Require(LeesHidingSelection.FindVariant(multi, new Vector2(5.5f, 5.5f)) == 0, "Birden çok kutulu varyantın ikinci kutusu da eşleşir.");

            Require(!LeesHidingSelection.ShouldSwitch(0, -1), "Alan dışı varyant değiştirmez.");
            Require(!LeesHidingSelection.ShouldSwitch(0, 0), "Aynı varyant değiştirmez.");
            Require(LeesHidingSelection.ShouldSwitch(0, 1), "Farklı varyant değiştirir.");

            var broken = new List<LeesHidingVariant> { new LeesHidingVariant { zones = null }, null, Variant() };
            Require(LeesHidingSelection.FindVariant(broken, Vector2.zero) == -1, "Boş zon ya da boş varyant -1 döner, hata atmaz.");
            Require(LeesHidingSelection.FindVariant(null, Vector2.zero) == -1, "Boş liste -1 döner.");

            Require(LeesHidingSelection.PickPeekLow(.2f) && !LeesHidingSelection.PickPeekLow(.7f), "Yüksek/alçak kafa uzatma yarı yarıya.");
            File.WriteAllText(LogicResult, "PASS " + assertions + " assertions");
        }
        catch (Exception e)
        {
            File.WriteAllText(LogicResult, "FAIL " + e.Message);
            throw;
        }
    }

    static LeesHidingVariant Variant(params Rect[] zones) => new LeesHidingVariant { zones = zones };
}
