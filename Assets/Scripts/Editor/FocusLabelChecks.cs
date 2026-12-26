#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Kitaba bakınca ekranda adı yazar (yalnız kitap/defter/dosya; şişelerde yok).
public static class FocusLabelChecks
{
    [MenuItem("Senzora/Doğrulama/Odak Etiketi (Edit Mode)")]
    public static void Run()
    {
        var go = new GameObject("Odak Test Kitabı");
        try
        {
            var identity = go.AddComponent<PuzzleBookIdentity>(); identity.title = "Sönük Tepkiler"; identity.location = "Raf 3";
            var book = go.AddComponent<InteractableBook>();
            string title = GameLocalization.Translate("Sönük Tepkiler");
            Require(book.FocusTitle == title, "Odak etiketi yalnız kitap adı olmalı (raf defterde): " + book.FocusTitle);
            // Tutorial'ın yanıp sönme vurgusu OnFocus/OnLoseFocus çağırır: isim etiketi buna bağlı olmamalı.
            book.emissionIntensity = 0;
            FocusLabel.Hide(); book.OnFocus();
            Require(!FocusLabel.Visible, "Vurgu (OnFocus) isim etiketini açmamalı; etiket yalnız oyuncunun bakışıyla.");
            book.OnLoseFocus();
            identity.location = "";
            Require(book.FocusTitle == title, "Yer yokken yalnız başlık: " + book.FocusTitle);
            FocusLabel.Show(book.FocusTitle);
            Require(FocusLabel.Visible && FocusLabel.Text == title, "Etiket görünmedi.");
            FocusLabel.Hide();
            Require(!FocusLabel.Visible, "Etiket gizlenmedi.");
            identity.title = "";
            Require(string.IsNullOrEmpty(book.FocusTitle), "Başlıksız kitapta etiket olmamalı.");
            Debug.Log("FOCUS LABEL PASS");
        }
        catch (Exception e) { Debug.LogError("FOCUS LABEL FAIL — " + e.Message); }
        finally { FocusLabel.Hide(); UnityEngine.Object.DestroyImmediate(go); FocusLabel.DestroyForTests(); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
