using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Two baked LEES hands gripping the edges of the player's view.</summary>
public sealed class LeesResistanceHands : MonoBehaviour
{
    public Transform leftHand, rightHand;
    public Camera viewCamera;
    public Light fillLight;
    [Range(.2f, .8f)] public float depth = .38f;
    [Range(.5f, 2f)] public float size = 2f;
    public Vector2 leftAnchor = new Vector2(-.13f, .55f); // wrist past the edge: pressure and tremble never show it
    public Vector2 rightAnchor = new Vector2(1.13f, .55f);
    HDAdditionalCameraData focusCamera;
    bool ownsFocus, previousCustomSettings, previousFocusEnabled;
    FrameSettingsOverrideMask previousFocusMask;

    public void Present(LeesResistanceModel model, float endingTime = 0)
    {
        if (model == null || viewCamera == null) { Hide(); return; }
        float reveal = model.State == LeesResistanceModel.Phase.Approaching
            ? Mathf.InverseLerp(model.Settings.approachSeconds * .55f, model.Settings.approachSeconds, model.Elapsed) : 1;
        if (model.State == LeesResistanceModel.Phase.Ready) reveal = 0;
        if (model.State == LeesResistanceModel.Phase.Survived) reveal *= 1 - Mathf.Clamp01(endingTime / .65f);
        bool struggling = model.State == LeesResistanceModel.Phase.Struggling;
        Show(reveal, struggling, model.PullDirection, model.PullStrength / Mathf.Max(1, model.Settings.pullDegreesPerSecond), model.Elapsed, model.Danger);
    }
    /// <summary>The grip without a running struggle: the kill keeps the hands on while it wrenches the head.</summary>
    public void Show(float reveal, bool struggling, int pullDirection, float pull, float elapsed, float danger)
    {
        if (viewCamera == null || reveal <= .001f) { Hide(); return; }
        // The gameplay camera lives under a scaled character skeleton; the workshop camera doesn't.
        // Cancel that inherited scale for both the meshes and their local fill light.
        Vector3 inherited = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(1 / inherited.x, 1 / inherited.y, 1 / inherited.z);
        KeepHandsInFocus();
        if (fillLight != null) fillLight.enabled = true;
        Pose(leftHand, leftAnchor, -1, reveal, struggling, pullDirection, pull, elapsed, danger);
        Pose(rightHand, rightAnchor, 1, reveal, struggling, pullDirection, pull, elapsed, danger);
    }
    void Pose(Transform hand, Vector2 anchor, int side, float reveal, bool struggling, int pullDirection, float pull, float elapsed, float danger)
    {
        if (hand == null) return;
        hand.gameObject.SetActive(true);
        float pressure = struggling && pullDirection == side ? pull : .1f;
        float pulse = Mathf.Sin(elapsed * 18) * pressure;
        // Pressure used to move the hands by millimetres (3 Nov playtest): the pulling hand now digs in, both tremble.
        float tremble = struggling ? .003f + Mathf.Clamp01(danger) * .007f : 0;
        float seed = side * 13.7f;
        Vector2 shake = new Vector2(Mathf.PerlinNoise(elapsed * 11, seed) - .5f, Mathf.PerlinNoise(seed, elapsed * 13) - .5f) * 2 * tremble;
        Vector3 point = viewCamera.ViewportToWorldPoint(new Vector3(anchor.x, anchor.y, depth));
        Vector3 offset = new Vector3(side * ((1 - reveal) * .2f - pressure * .06f) + shake.x,
            (1 - reveal) * .04f + pulse * .006f + shake.y, -pressure * .035f);
        hand.position = point + viewCamera.transform.rotation * offset;
        // Baked palms face local +Z (left) / -Z (right); the trailing 180° turns both palms toward the face.
        hand.rotation = viewCamera.transform.rotation * Quaternion.Euler(side * (20 + pressure * 18),
            side > 0 ? 180 : 0, -(78 + pressure * 8 + pulse * 3 + shake.x * 400)) * Quaternion.Euler(0, 180, 0);
        // Read the actual projection: the main camera uses physical lens / gate-fit settings.
        float viewHeight = Vector3.Distance(viewCamera.ViewportToWorldPoint(new Vector3(.5f, 0, depth)),
            viewCamera.ViewportToWorldPoint(new Vector3(.5f, 1, depth)));
        float projectionScale = viewHeight / (2 * .38f * Mathf.Tan(68 * Mathf.Deg2Rad * .5f));
        hand.localScale = Vector3.one * (size * projectionScale);
    }
    public void Hide()
    {
        if (leftHand != null) leftHand.gameObject.SetActive(false);
        if (rightHand != null) rightHand.gameObject.SetActive(false);
        if (fillLight != null) fillLight.enabled = false;
        if (ownsFocus && focusCamera != null)
        {
            focusCamera.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.DepthOfField, previousFocusEnabled);
            focusCamera.renderingPathCustomFrameSettingsOverrideMask = previousFocusMask;
            focusCamera.customRenderingSettings = previousCustomSettings;
        }
        ownsFocus = false;
    }
    void KeepHandsInFocus()
    {
        if (ownsFocus) return;
        focusCamera = viewCamera.GetComponent<HDAdditionalCameraData>();
        if (focusCamera == null) return;
        previousCustomSettings = focusCamera.customRenderingSettings;
        previousFocusEnabled = focusCamera.renderingPathCustomFrameSettings.IsEnabled(FrameSettingsField.DepthOfField);
        previousFocusMask = focusCamera.renderingPathCustomFrameSettingsOverrideMask;
        // Dormant Inspector overrides must stay dormant when custom rendering was previously off.
        if (!previousCustomSettings) focusCamera.renderingPathCustomFrameSettingsOverrideMask = new FrameSettingsOverrideMask();
        // The game's autofocus follows center-screen world geometry, not these near, collider-free hands.
        focusCamera.customRenderingSettings = true;
        focusCamera.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.DepthOfField] = true;
        focusCamera.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.DepthOfField, false);
        ownsFocus = true;
    }
    void OnDisable() { Hide(); }
}
