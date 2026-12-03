using System.Collections;
using UnityEngine;

// Defterden sonra: kamera numune kitabının raf levhasına döner, ilk fener şarjıyla serbest kalır; kitap ondan sonra yanıp söner.
public sealed partial class ChalkboardTutorial
{
    private const float TargetLookSeconds = 2;
    public const string FlashlightSubtitleID = "megaphone_flashlight_0";
    private float targetSeenFor;
    private bool flashlightStarted;
    private LookAction flashlightFocus;

    private void BeginFlashlightLesson()
    {
        flashlightStarted = true;
        StartCoroutine(FlashlightLesson());
    }

    private IEnumerator FlashlightLesson()
    {
        flashlightFocus = gameObject.AddComponent<LookAction>();
        flashlightFocus.lookTarget = ShelfSign(sampleBook);
        flashlightFocus.headTurnDuration = 1.4f;
        flashlightFocus.waitUntilInput = false;
        flashlightFocus.autoReleaseTime = float.MaxValue;
        flashlightFocus.Execute();
        GlobalSubtitleManager.Instance?.Show(FlashlightSubtitleID, required: true);
        ControlsUIManager.Instance?.ShowMachineUI(ControlsUIManager.MachineType.FlashlightLesson);
        // DynomaFlashLight aynı karede aynı basışı okuyup şarj eder; ders yalnız ilk basışı bekler.
        while (!GameInput.Pressed("ChargeFlashlight")) yield return null;
        EndFlashlightLesson();
        flashlightCharged.ReceiveSignal();
    }

    private void EndFlashlightLesson()
    {
        if (flashlightFocus == null) return;
        Destroy(flashlightFocus);
        flashlightFocus = null;
        ControlsUIManager.Instance?.HideControls();
    }

    // ResearchTrialBookTitles.ApplyShelfSigns levhayı kitabın "RAF" atasının altına koyar; kitap taşınırsa levha da onunla gelir.
    private static Transform ShelfSign(InteractableBook book)
    {
        for (var shelf = book.transform.parent; shelf != null; shelf = shelf.parent)
            if (shelf.name.StartsWith("RAF"))
            {
                var sign = shelf.Find("Araştırma Raf İsimliği");
                return sign != null ? sign : book.transform;
            }
        return book.transform;
    }
}
