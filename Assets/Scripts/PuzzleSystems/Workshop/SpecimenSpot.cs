using UnityEngine;

// Numune şişesinin konabileceği yer (masa üstü ya da açılabilir çekmece). Sahneye Senzora/Numune Şişeleri menüsüyle konur.
[DisallowMultipleComponent]
public sealed class SpecimenSpot : MonoBehaviour
{
    [Tooltip("Oda adı (Türkçe kaynak; yerelleştirme tablosundan çevrilir).")]
    public string room = "Ofis";
    [Tooltip("Çekmecenin içinde mi? (Çekmeceyle birlikte hareket etsin diye çekmecenin çocuğu olmalı.)")]
    public bool drawer;

    public string Label => GameLocalization.Translate(room) + " · " + GameLocalization.Translate(drawer ? "çekmece" : "masa üstü");
}
