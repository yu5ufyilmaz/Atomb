using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

public partial class InteractableBook
{
    // Tüm kitaplar tek ışığı paylaşır; aynı anda yalnız bir kitap okunur.
    static Light readingLight;
    static Coroutine readingFade;
    static MonoBehaviour readingFadeOwner;

    void FadeReadingLight(bool on)
    {
        if (readingLight == null && cameraTransform != null)
        {
            var go = new GameObject("Book Reading Light", typeof(Light), typeof(HDAdditionalLightData));
            go.transform.SetParent(cameraTransform, false);
            readingLight = go.GetComponent<Light>();
            // Geniş dikdörtgen alan ışığı: ortada sıcak nokta bırakmadan iki sayfayı eşit, yumuşak aydınlatır.
            readingLight.type = LightType.Rectangle;
            readingLight.areaSize = new Vector2(.6f, .4f);
            readingLight.lightUnit = UnityEngine.Rendering.LightUnit.Lumen;
            readingLight.range = 1.2f;
            readingLight.shadows = LightShadows.None;
            readingLight.color = new Color(1f, .93f, .82f);
            readingLight.intensity = 0f;
            readingLight.enabled = false;
            // Panel kamera ile kitap arasında: speküler yansıması sayfaya beyaz bir parlama basıp renk örneklerini siliyordu.
            go.GetComponent<HDAdditionalLightData>().affectSpecular = false;
            // Kameraya yapışık alan ışığı volumetric sisle her karede pahalıydı (2026-12-12 optimizasyon taraması).
            go.GetComponent<HDAdditionalLightData>().affectsVolumetric = false;
        }
        if (readingLight == null) return;
        if (on)
        {
            // Kamera ile kitabın açık duruşu arasında, hafif yukarıda; panel kitabın ortasına bakar.
            Vector3 book = viewPositionOffset;
            readingLight.transform.localPosition = book * .45f + Vector3.up * .08f;
            readingLight.transform.localRotation = Quaternion.LookRotation(book - readingLight.transform.localPosition, Vector3.up);
        }
        if (readingFade != null && readingFadeOwner != null) readingFadeOwner.StopCoroutine(readingFade);
        readingFadeOwner = this;
        readingFade = StartCoroutine(FadeReading(on ? readingLightLm : 0f));
    }

    IEnumerator FadeReading(float target)
    {
        readingLight.enabled = true;
        float from = readingLight.intensity;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / .4f)
        {
            readingLight.intensity = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        readingLight.intensity = target;
        readingLight.enabled = target > 0f;
        readingFade = null;
    }
}
