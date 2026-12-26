using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class GameData
{
    public Vector3 playerPosition;
    public Quaternion playerRotation;
    public float playerLookYaw, playerLookPitch;

    public string lastSavedTime;

    public List<string> triggeredEvents = new List<string>();
    public List<string> solvedPuzzles = new List<string>();
    public List<string> discoveredClues = new List<string>();
    public List<string> requiredPasswords = new List<string>();
    public List<string> validatePasswords = new List<string>();
    public List<string> savedLorePages = new List<string>();

    public List<ObjectPasswordPair> savedPasswords = new List<ObjectPasswordPair>();
    public bool wasAttackInProgress;
    // Saldırı kayıtta yarıda kalmaz: yüklenince aynı odada baştan başlar.
    public string attackEnemy;
    public string attackRoom;
    public bool attackWasAmbush;
    public float remainingGlobalCooldown;
    public float savedPressure;

    // ==========================================
    // YENİ EKLENENLER: ELEKTRİK VE IŞIK SİSTEMİ
    // ==========================================
    public bool isBreakerTripped;
    public int breakerCycleCount;
    public List<LightSaveData> savedLights = new List<LightSaveData>();


    public SynthesisBoardSaveData savedChalkboard;
    public PuzzleSessionData puzzleSession;

    [Header("Defter Çalışma Alanı")]
    public List<NotebookPageSaveData> notebookPages = new List<NotebookPageSaveData>();
    public List<NotebookBlockData> notebookQuests = new List<NotebookBlockData>();
    public int currentNotebookPage;


    public GameData()
    {
        playerPosition = Vector3.zero;
        playerRotation = Quaternion.identity;
        lastSavedTime = "";
        wasAttackInProgress = false;
        remainingGlobalCooldown = 0f;
        isBreakerTripped = false;
        breakerCycleCount = 0;
        savedPressure = 0f;
    }

    [System.Serializable]
    public struct ObjectPasswordPair
    {
        public string objectName;
        public string password;
        public int locationIndex;
    }

    [System.Serializable]
    public struct LightSaveData
    {
        public string lightID; // ARTIK İSİM DEĞİL, ID TUTUYORUZ
        public bool isOn;
    }
}
