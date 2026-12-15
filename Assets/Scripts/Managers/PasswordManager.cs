using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

// ISaveable eklendi!
public class PasswordManager : MonoBehaviour, ISaveable
{
    public static PasswordManager Instance;

    [Header("Şifre Üretim Ayarları")]
    [SerializeField]
    private WordPool wordPool;

    [Header("Sembol Ayarları")]
    public string[] symbols = { "+", "-", "/", "√", "%", "<=", "=", "<", ">", ".", ",", ">=" };

    [Header("Makineler")]
    [SerializeField]
    private InteractableRetroOscilloscope oscilloscope;


    [SerializeField]
    private InteractableMassSpectrometer spectrometer;

    [Header("Kitaplar")]
    [SerializeField]
    private List<InteractableBook> allBooksInLevel;

    [Header("Tutorial Ayarları")]
    public string tutorialPassword = "AAAAAAAA_+_999";
    public InteractableNote tutorialNote;

    [Header("Oyun Ayarları")]
    [Tooltip("Kazanmak için gereken RANDOM şifre sayısı (Tutorial hariç)")]
    [SerializeField]
    private int totalPasswordsNeeded = 5;

    [Tooltip("Tahtada onaylanan araştırma deneyi başına bir şifre (tutorial deneyleri hariç); kitaplara kalan = toplam - makineler - bu")]
    [SerializeField]
    private int researchPasswords = 4;
    private const string ResearchPrefix = "research/";

    // Takip Listeleri
    private List<string> requiredPasswords = new List<string>();
    private List<string> discoveredClues = new List<string>();
    private List<string> validatedPasswords = new List<string>();

    // Şifre girildiğinde diğer scriptlere haber verecek eventler
    public event Action<string> OnPasswordSuccess;
    public event Action<string> OnPasswordFailed;

    // YENİ: Bu oturumda kime hangi şifreyi atadığımızın günlüğü (Kaydetmek çok kolaylaşacak)
    public List<GameData.ObjectPasswordPair> currentSessionPasswords =
        new List<GameData.ObjectPasswordPair>();

    public event Action OnGameReadyToFinish;

    // Bulunan şifre deftere ölçüm kartı gibi düşer: Ölçümler bölümünde durur, Turing okuyucusuna takılır.
    public const string NotePrefix = "password/";
    public static bool IsPasswordNote(NotebookBlockData note) => note != null && (note.itemID ?? "").StartsWith(NotePrefix);
    public static NotebookBlockData CreateNote(string password) => new NotebookBlockData
    {
        blockType = NotebookBlockType.RuleClue, itemID = NotePrefix + password, title = password.Replace("_", " "),
        measurementCode = password, description = "Turing'in sol klavyesindeki yuvaya sürükle."
    };
    public bool IsKnown(string password) => password == tutorialPassword || requiredPasswords.Contains(password);

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void OnEnable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RegisterSaveable(this);
        }
    }

    private void OnDisable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.UnregisterSaveable(this);
        }
    }

    private void Start()
    {
        InitializeNewGame();
    }

    public void InitializeNewGame()
    {
        discoveredClues.Clear();
        validatedPasswords.Clear();
        requiredPasswords.Clear();
        currentSessionPasswords.Clear(); // Günlüğü temizle

        Debug.Log("PasswordManager: Yeni oyun başlatılıyor...");

        if (tutorialNote != null)
        {
            tutorialNote.AssignPassword(tutorialPassword); // Sadece şifreyi veriyoruz, sayfa no yok!
        }

        // Kapalı makine şifre almaz (kütle spektrometresi 2026-12-10'dan beri model görünür, bileşeni kapalı).
        if (spectrometer != null && !spectrometer.isActiveAndEnabled)
            spectrometer = null;
        int machineCount = (oscilloscope != null ? 1 : 0) + (spectrometer != null ? 1 : 0);
        int bookCount = totalPasswordsNeeded - machineCount - researchPasswords;

        // --- DİĞER MAKİNELER ---
        if (oscilloscope != null)
        {
            string pass1 = GenerateRandomPassword();
            oscilloscope.AssignPassword(pass1);
            requiredPasswords.Add(pass1);

            currentSessionPasswords.Add(
                new GameData.ObjectPasswordPair
                {
                    objectName = oscilloscope.gameObject.name,
                    password = pass1,
                }
            );
        }

        if (spectrometer != null)
        {
            string pass2 = GenerateRandomPassword();
            spectrometer.AssignPassword(pass2);
            requiredPasswords.Add(pass2);

            currentSessionPasswords.Add(
                new GameData.ObjectPasswordPair
                {
                    objectName = spectrometer.gameObject.name,
                    password = pass2,
                }
            );
        }

        // --- NORMAL KİTAPLAR ---
        var eligibleBooks = allBooksInLevel
            .Where(b =>
                b != null
                && b.canContainPassword
                && b.bookIdentity != null
                && b.bookIdentity.possibleLocations.Count > 0
                && b != tutorialNote
            )
            .ToList();


        var selectedBooks = eligibleBooks.OrderBy(x => Random.value).Take(bookCount).ToList();

        foreach (var book in selectedBooks)
        {
            string bookPass = GenerateRandomPassword();
            int randomLocIndex = Random.Range(0, book.bookIdentity.possibleLocations.Count);

            book.AssignPassword(bookPass, randomLocIndex);
            requiredPasswords.Add(bookPass);

            // HAFIZAYA AL
            currentSessionPasswords.Add(
                new GameData.ObjectPasswordPair
                {
                    objectName = book.gameObject.name,
                    password = bookPass,
                    locationIndex = randomLocIndex,
                }
            );
            Debug.Log($"[Oyun Şifresi - RASTGELE KİTAP] {book.name}: {bookPass}");
        }
    }

    // ==========================================
    // ISAVEABLE ARAYÜZÜ ENTEGRASYONU (YENİ)
    // ==========================================

    public void LoadData(GameData data)
    {
        // Eğer kaydedilmiş şifre yoksa (Yeni Oyun ise) Start()'ın ürettiği şifrelerle devam et
        if (data.savedPasswords == null || data.savedPasswords.Count == 0)
            return;

        Debug.Log("PasswordManager: Kayıtlı veriler yükleniyor. Rastgele şifreler eziliyor...");

        // Start'ın bu oturum için dağıttığı rastgele şifreler sahte sayfa bırakmasın.
        foreach (var book in allBooksInLevel)
            book?.ClearPassword();

        // 1. Listeleri Kayıttan Çek
        this.requiredPasswords = new List<string>(data.requiredPasswords);
        this.discoveredClues = new List<string>(data.discoveredClues);
        this.validatedPasswords = new List<string>(data.validatePasswords);
        this.currentSessionPasswords = new List<GameData.ObjectPasswordPair>(data.savedPasswords);

        // 2. Sahnedeki Objeleri Bul ve Doğru Şifreleri Geri Ata
        foreach (var pair in currentSessionPasswords)
        {
            if (oscilloscope != null && oscilloscope.gameObject.name == pair.objectName)
            {
                oscilloscope.AssignPassword(pair.password);
                continue;
            }

            if (spectrometer != null && spectrometer.gameObject.name == pair.objectName)
            {
                spectrometer.AssignPassword(pair.password);
                continue;
            }

            // Kitapları isminden bul
            InteractableBook foundBook = allBooksInLevel.FirstOrDefault(b =>
                b != null && b.gameObject.name == pair.objectName
            );
            if (foundBook != null)
            {
                foundBook.AssignPassword(pair.password, pair.locationIndex);
            }
        }

        // 3. Defter (Notebook) Arayüzüne Bulunan İpuçlarını Geri Ekle
        if (NotebookUI.Instance != null)
        {
            foreach (string clue in discoveredClues)
            {
                NotebookUI.Instance.ShowPasswordNotification(clue);
            }
        }

        // 4. Kazanma Durumunu Kontrol Et (Eğer oyunu son şifreyi girip kaydettiyse)
        if (validatedPasswords.Count >= totalPasswordsNeeded)
        {
            OnGameReadyToFinish?.Invoke();
        }
    }

    public void SaveData(ref GameData data)
    {
        // Elimizdeki tüm listeleri oyunun kayıt dosyasına geçir
        data.requiredPasswords = new List<string>(this.requiredPasswords);
        data.discoveredClues = new List<string>(this.discoveredClues);
        data.validatePasswords = new List<string>(this.validatedPasswords);
        data.savedPasswords = new List<GameData.ObjectPasswordPair>(this.currentSessionPasswords);
    }

    // ==========================================

    private string GenerateRandomPassword()
    {
        string w = (wordPool != null) ? wordPool.GetRandomWord() : "NULL";
        string s = symbols[Random.Range(0, symbols.Length)];
        string n = Random.Range(0, 1000).ToString("D3");
        return $"{w}_{s}_{n}";
    }

    public void DiscoverClue(string passwordID)
    {
        bool isGamePass = requiredPasswords.Contains(passwordID);
        bool isTutorialPass = (passwordID == tutorialPassword);

        if (!isGamePass && !isTutorialPass)
            return;
        if (discoveredClues.Contains(passwordID))
            return;

        discoveredClues.Add(passwordID);

        if (NotebookUI.Instance != null)
            NotebookUI.Instance.ShowPasswordNotification(passwordID);
    }

    private bool isTutorialPasswordUsed = false;

    public bool ValidatePassword(string passwordID)
    {
        if (passwordID == tutorialPassword)
        {
            Debug.Log("  TUTORIAL ŞİFRESİ (Sayaca eklenmiyor).");
            isTutorialPasswordUsed = true;
            if (MegaphoneSystem.Instance != null)
                MegaphoneSystem.Instance.OnTutorialSolved();
            if (PlayerInteraction.Instance != null && (TutorialManager.Instance == null || !TutorialManager.Instance.IsRunning))
            {
                PlayerInteraction.Instance.DisableTutorialMode();
                Debug.Log("  Tutorial Modu Kapatıldı, tüm etkileşimler açık.");
            }

            OnPasswordSuccess?.Invoke(passwordID); // <--- BUNU EKLE
            return true;
        }

        if (!requiredPasswords.Contains(passwordID))
        {
            if (MegaphoneSystem.Instance != null)
                MegaphoneSystem.Instance.OnFirstMistake();

            OnPasswordFailed?.Invoke(passwordID); // <--- BUNU EKLE (Yanlış şifre durumu)
            return false;
        }

        if (validatedPasswords.Contains(passwordID))
            return true;

        Approve(passwordID);
        OnPasswordSuccess?.Invoke(passwordID); // <--- BUNU EKLE (Doğru şifre durumu)
        return true;
    }

    // Turing'de onaylanan araştırma deneyi kapıya giden bir şifre sayılır; tutorial deneyleri sayılmaz.
    public void ValidateResearch(string questID)
    {
        if (string.IsNullOrEmpty(questID) || questID == ChalkboardTutorial.QuestID || questID == ChalkboardTutorial.RawQuestID)
            return;
        if (!validatedPasswords.Contains(ResearchPrefix + questID))
            Approve(ResearchPrefix + questID);
    }

    private void Approve(string passwordID)
    {
        validatedPasswords.Add(passwordID);
        Debug.Log($"  OYUN ŞİFRESİ ONAYLANDI: {validatedPasswords.Count}/{totalPasswordsNeeded}");

        if (validatedPasswords.Count >= totalPasswordsNeeded)
        {
            if (MegaphoneSystem.Instance != null)
                MegaphoneSystem.Instance.OnFinalCodeEntered();
            OnGameReadyToFinish?.Invoke();
        }
    }

    public bool IsPasswordUsed(string passwordID)
    {
        if (passwordID == tutorialPassword)
            return isTutorialPasswordUsed;
        return validatedPasswords.Contains(passwordID);
    }

    // Getter Metotları
    public int GetValidatedPasswordCount() => validatedPasswords.Count;

    public int GetTotalRequiredCount() => totalPasswordsNeeded;

    public int GetFoundCount() => discoveredClues.Count;

    public List<string> GetDiscoveredClues() => discoveredClues;

    public bool HasFoundAllRequiredPasswords() =>
        validatedPasswords.Count == requiredPasswords.Count;

    // Sahne değişince eski örnek kalmasın; Instance?.X() çağrıları Unity'nin sahte null kontrolünü atlar.
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
