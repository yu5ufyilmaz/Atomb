using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// World-space controls share a solid, lit backing and raised frame on the board.
public sealed class PhysicalBoardFixture : MonoBehaviour
{
    private Material material;

    // depth: gövdenin tahtaya doğru kalınlığı (canvas birimi); rafta duran cihazlar için büyütülür.
    public static void Attach(Transform parent, string label, Vector2 center, Vector2 size, Color color, float depth = 12)
    {
        var root = new GameObject(label + " Gövdesi");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = center;
        var fixture = root.AddComponent<PhysicalBoardFixture>();
        fixture.material = new Material(Shader.Find("HDRP/Lit")) { name = label + " / Gövde Malzemesi" };
        fixture.material.SetColor("_BaseColor", color);
        fixture.material.SetFloat("_Metallic", .25f);
        fixture.material.SetFloat("_Smoothness", .25f);
        HDMaterial.ValidateMaterial(fixture.material);
        fixture.Box(label + " Arkalığı", new Vector3(0, 0, depth / 2 + 2), new Vector3(size.x, size.y, depth));
        fixture.Box("Üst Çerçeve", new Vector3(0, size.y / 2 + 4, 2), new Vector3(size.x + 16, 8, 14));
        fixture.Box("Alt Çerçeve", new Vector3(0, -size.y / 2 - 4, 2), new Vector3(size.x + 16, 8, 14));
        fixture.Box("Sol Çerçeve", new Vector3(-size.x / 2 - 4, 0, 2), new Vector3(8, size.y, 14));
        fixture.Box("Sağ Çerçeve", new Vector3(size.x / 2 + 4, 0, 2), new Vector3(8, size.y, 14));
    }

    // Tek kutu (ör. makine kaidesi); konum ve boy canvas biriminde, +z tahtaya doğru.
    public static void Block(Transform parent, string label, Vector3 center, Vector3 size, Color color)
    {
        var root = new GameObject(label);
        root.transform.SetParent(parent, false);
        var fixture = root.AddComponent<PhysicalBoardFixture>();
        fixture.material = new Material(Shader.Find("HDRP/Lit")) { name = label + " / Malzeme" };
        fixture.material.SetColor("_BaseColor", color);
        fixture.material.SetFloat("_Smoothness", .2f);
        HDMaterial.ValidateMaterial(fixture.material);
        fixture.Box(label, center, size);
    }

    // Ön yüze çıkıntılı tuş dizisi (süs); konumlar canvas biriminde, -z oyuncuya doğru.
    public static void Keys(Transform parent, string label, Vector2 origin, int columns, int rows, Vector2 pitch, Vector3 keySize, Color color)
    {
        var root = new GameObject(label);
        root.transform.SetParent(parent, false);
        var fixture = root.AddComponent<PhysicalBoardFixture>();
        fixture.material = new Material(Shader.Find("HDRP/Lit")) { name = label + " / Tuş Malzemesi" };
        fixture.material.SetColor("_BaseColor", color);
        fixture.material.SetFloat("_Smoothness", .35f);
        HDMaterial.ValidateMaterial(fixture.material);
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
                fixture.Box("Tuş", new Vector3(origin.x + column * pitch.x, origin.y - row * pitch.y, -keySize.z / 2), keySize);
    }

    private void Box(string label, Vector3 position, Vector3 size)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = label; box.transform.SetParent(transform, false);
        box.transform.localPosition = position; box.transform.localScale = size;
        var collider = box.GetComponent<Collider>(); collider.enabled = false;
        if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private void OnDestroy()
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
    }
}
