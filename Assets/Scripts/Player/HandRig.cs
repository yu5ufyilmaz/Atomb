using UnityEngine;

// Tutuş tablolarının (fener, kalem) kurulduğu nokta: Senekas'ın bileği öne alınmadan önceki eklem yeri. Kurulum elde GripOrigin bırakır;
// yoksa eklemin kendisi kullanılır. Böylece bilek taşınınca nesne avuçta aynı yerde kalır.
public static class HandRig
{
    public const string OriginName = "GripOrigin";
    public const string OldWristName = "OldWrist"; // ön kolda eski eklem yeri; eski bileğe göre yapılmış klipler buraya bakar
    public static Transform Origin(Transform hand) { var origin = hand.Find(OriginName); return origin != null ? origin : hand; }
}
