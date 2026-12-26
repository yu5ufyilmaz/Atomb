using System;
using UnityEngine;

public class EventLogicController : MonoBehaviour
{
    // Diğer olayların bu olayı dinleyebilmesi için event
    public event Action OnEventTriggered;

    public bool requireAllConditions = true;
    public bool triggerOnlyOnce = true;

    // Diğer scriptlerin okuyabilmesi için public property
    public bool HasTriggered { get; private set; } = false;

    private ICondition[] conditions;
    private IAction[] actions;

    private void Start()
    {
        conditions = GetComponents<ICondition>();
        actions = GetComponents<IAction>();
        Subscribe();
        EvaluateConditions();
    }

    private void OnEnable() { if (conditions != null) { Subscribe(); EvaluateConditions(); } }

    private void Subscribe()
    {
        foreach (var cond in conditions)
        {
            cond.OnConditionChanged -= EvaluateConditions;
            cond.OnConditionChanged += EvaluateConditions;
        }
    }

    private void EvaluateConditions()
    {
        if (!isActiveAndEnabled) return;
        var tutorial = TutorialManager.Instance;
        if (tutorial != null && tutorial.IsRunning && transform.IsChildOf(tutorial.tutorialEventsParent.transform)
            && GameManager.Instance != null && !GameManager.Instance.isGameStarted) return;
        if (HasTriggered && triggerOnlyOnce)
            return;

        if (CheckConditions())
        {
            HasTriggered = true;
            // Kapalı test: oyuncunun nerede ne kadar kaldığı Player.log'dan okunur (Ayarlar > Destek raporu).
            Debug.Log($"[MILESTONE] {TimeSpan.FromSeconds(Time.realtimeSinceStartup):hh\\:mm\\:ss} {gameObject.scene.name}/{name}");
            FireActions();
            OnEventTriggered?.Invoke(); // Görev bittiğinde tüm dinleyicilere bağırır
        }
    }

    // Eğitim ölümü geri sarması: koşulu bir kez sağlanmış adımın eylemleri yeni denemede yeniden oynar.
    public void Replay() { if (actions != null) FireActions(); }

    public void RefreshConditions() { if (conditions != null) EvaluateConditions(); }
    public bool ConditionsAreMet => isActiveAndEnabled && conditions != null && CheckConditions();

    private bool CheckConditions()
    {
        if (conditions.Length == 0)
            return false;

        foreach (var cond in conditions)
        {
            bool met = cond.IsMet();
            if (requireAllConditions && !met)
                return false;
            if (!requireAllConditions && met)
                return true;
        }
        return requireAllConditions;
    }

    private void FireActions()
    {
        foreach (var action in actions)
        {
            if (action is Behaviour behaviour && !behaviour.isActiveAndEnabled) continue;
            action.Execute();
        }
    }

    private void OnDisable()
    {
        if (conditions == null) return;
        foreach (var cond in conditions)
        {
            if (cond != null)
                cond.OnConditionChanged -= EvaluateConditions;
        }
    }
}
