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
            // Biraz yukarıdan, kamera yönünde: masa lambası gibi, göze doğrudan vurmaz.
            go.transform.localPosition = new Vector3(0f, .15f, -.05f);
            go.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            readingLight = go.GetComponent<Light>();
            readingLight.type = LightType.Spot;
            readingLight.spotAngle = 75f;
            readingLight.innerSpotAngle = 35f;
            readingLight.lightUnit = UnityEngine.Rendering.LightUnit.Lumen;
            readingLight.range = 1.5f;
            readingLight.shadows = LightShadows.None;
            readingLight.color = new Color(1f, .92f, .8f);
            readingLight.intensity = 0f;
            readingLight.enabled = false;
        }
        if (readingLight == null) return;
        if (readingFade != null && readingFadeOwner != null) readingFadeOwner.StopCoroutine(readingFade);
        readingFadeOwner = this;
        readingFade = StartCoroutine(FadeReading(on ? readingLightLumen : 0f));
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
