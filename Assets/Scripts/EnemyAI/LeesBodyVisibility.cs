using UnityEngine;

// Saklanma pozlarında tek göz ışını yetmez: kafa rafın arkasındayken görünen bir el de "görünür" sayılmalı.
// Doğuş ve hal değişimi bu testle güvenli sayılır; "fark edildi" testi CheckIfVisible olarak kalır.
public static class LeesBodyVisibility
{
    private static readonly HumanBodyBones[] Bones = { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.Hips };

    public static bool AnyVisible(Animator animator, Camera camera, LayerMask obstacles, Transform self)
    {
        if (camera == null || self == null) return false;
        if (animator == null || !animator.isHuman) return Visible(self.position + Vector3.up * 1.5f, camera, obstacles, self);
        foreach (var bone in Bones)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null && Visible(t.position, camera, obstacles, self)) return true;
        }
        return false;
    }

    // LeesEnemyAI.IsPositionVisibleToPlayer ile aynı ölçüt: genişletilmiş ekran payı, noktadan kameraya ters ışın.
    private static bool Visible(Vector3 point, Camera camera, LayerMask obstacles, Transform self)
    {
        Vector3 vp = camera.WorldToViewportPoint(point);
        if (vp.z <= 0 || vp.x < -.2f || vp.x > 1.2f || vp.y < -.2f || vp.y > 1.2f) return false;
        // Lees'in kendi gövdesi ve oyuncu engel sayılmaz; arada başka bir şey varsa görünmez.
        Vector3 toCamera = camera.transform.position - point;
        int count = self.gameObject.scene.GetPhysicsScene().Raycast(point, toCamera.normalized, Hits, toCamera.magnitude, obstacles, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (Hits[i].transform.root != self.root && !Hits[i].transform.CompareTag("Player")) return false;
        return true;
    }

    private static readonly RaycastHit[] Hits = new RaycastHit[8];
}
