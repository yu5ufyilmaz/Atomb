using System;
using UnityEngine;

public class HidingCondition : MonoBehaviour, ICondition
{
    public event Action OnConditionChanged;

    [Tooltip("Hangi dolaba/saklanma alanına girildiğinde tetiklenecek?")]
    public InteractableHidingSpot targetHidingSpot;

    [Tooltip("Oyuncu dolaba GİRDİĞİNDE mi (True), ÇIKTIĞINDA mı (False) tetiklensin?")]
    public bool triggerOnEnter = true;

    private bool conditionMet = false;
    private bool lastOccupiedState = false;
    private bool pendingEdge;
    private PrerequisiteCondition[] prerequisites;

    public bool IsMet() => conditionMet;

    private void Start()
    {
        prerequisites = GetComponents<PrerequisiteCondition>();
        if (targetHidingSpot == null)
        {
            targetHidingSpot = GetComponent<InteractableHidingSpot>();
        }

        if (targetHidingSpot != null)
        {
            lastOccupiedState = targetHidingSpot.IsOccupied; // Mevcut property'den durumu al
        }
    }

    private void Update()
    {
        // Eğer koşul zaten sağlandıysa sistemi yorma
        if (conditionMet || targetHidingSpot == null) 
            return;

        bool currentState = targetHidingSpot.IsOccupied;

        foreach (var prereq in prerequisites)
            if (!prereq.IsMet())
            {
                // Ön koşul açılmadan yapılan geçiş kaybolmasın: eğitimde Guderian giderken (006 öncesi) dolaptan
                // erken çıkan oyuncu 007'yi hiç tetikleyemiyor, akış "çıkabilirsin" repliğinde kilitleniyordu.
                if (currentState != lastOccupiedState) pendingEdge = currentState == triggerOnEnter;
                lastOccupiedState = currentState;
                return;
            }

        // Dolabın dolu/boş durumunda bir değişiklik olduysa[cite: 2]
        if (currentState != lastOccupiedState || pendingEdge)
        {
            pendingEdge = false;
            // İstenen duruma (Girme veya Çıkma) ulaşıldıysa[cite: 2]
            if (currentState == triggerOnEnter)
            {
                conditionMet = true;
                OnConditionChanged?.Invoke(); // EventLogicController'a haber ver
            }
            lastOccupiedState = currentState;
        }
    }
}
