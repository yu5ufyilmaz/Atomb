using UnityEngine;

// Numune şişesinin konabileceği yer (masa üstü ya da açılabilir çekmece). Sahneye Senzora/Numune Şişeleri menüsüyle konur.
[DisallowMultipleComponent]
public sealed class SpecimenSpot : MonoBehaviour
{
    [Tooltip("Oda adı (Türkçe kaynak; yerelleştirme tablosundan çevrilir).")]
    public string room = "Ofis";
    [Tooltip("Çekmecenin içinde mi? (Çekmeceyle birlikte hareket etsin diye çekmecenin çocuğu olmalı.)")]
    public bool drawer;
    [Tooltip("Gizli dosya (değişken yerli kitap) yeri mi? Değilse numune şişesi yeri.")]
    public bool book;
    [Tooltip("Mobilyanın adı (ör. \"Kütüphane masası\"); boşsa oda adı. Çekmece mi üstü mü yazılmaz, oyuncu kendisi bakar.")]
    public string surface;

    public string Label => GameLocalization.Translate(string.IsNullOrWhiteSpace(surface) ? room : surface);
}
