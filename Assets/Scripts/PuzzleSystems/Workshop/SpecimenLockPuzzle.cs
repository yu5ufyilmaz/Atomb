using System;
using UnityEngine;

// Numune kilidi türleri (KTANE benzeri kitap bulmacaları). Her araştırma kitabının numuneleri kitabın sonundaki
// iki sayfalık kilitli dolapta durur: sol sayfa ipuçları, sağ sayfa kilit. Tür ve içerik dağıtım tohumundan gelir;
// kilit kimliği "tür.tohum" olduğundan kayıttan dönen sayfalardan aynı kilit yeniden kurulur.
// Geiger ve Attempts 2026-12-15'te eklendi; eski türler kayıttan dönen kilitler için kalır ama dağıtıma girmez (SpecimenLocks.Pool).
public enum SpecimenLockKind { Drawer, Rings, Threads, Glyphs, Scale, Geiger, Attempts }

public enum LockVerdict { Pending, NotReady, Wrong, Open }

// Bir kilit türünün saf mantığı ve sağ sayfa yerleşimi. Oyuncunun durumu parça başına bir tamsayıdır
// (SpecimenLockBook tutar); yanlışta durum Initial değerlerine döner.
public interface ISpecimenLockPuzzle
{
    SpecimenLockKind Type { get; }
    int Pieces { get; }
    bool HasTurn { get; }          // sonuç kilit düğmesiyle sınanır; yoksa her tıklama anında sınanır
    bool Draggable { get; }        // parçalar sürüklenir; değilse tıklanır
    string TurnLabel { get; }      // kilit düğmesinin yazısı (HasTurn)
    string GuideLabel { get; }     // eğitim rehberinin ipucu sayfasını gösterirken yazdığı
    string NotReadyMessage { get; }
    string WrongMessage { get; }
    int Initial(int piece);
    bool Ready(int[] values);      // kilit düğmesi sınamaya hazır mı
    Rect PieceRegion(int piece, int[] values);              // sağ sayfa UV'si (alttan yukarı)
    bool Drop(int[] values, int piece, Func<Rect, bool> hit); // sürüklenen parça bırakıldı; durum değiştiyse true
    LockVerdict Click(int[] values, int piece);
    LockVerdict Turn(int[] values);
    // Test ve rehber: düğmeli türde açan değerler, tıklamalı türde tıklama sırası.
    int[] Answer();
}

public static class SpecimenLocks
{
    public static readonly SpecimenLockKind[] Kinds = (SpecimenLockKind[])Enum.GetValues(typeof(SpecimenLockKind));
    // Kitaplara dağıtılan türler (2026-12-15 kullanıcı kararı): Çekmece Düzeni, Sızıntı Raporu, Eski Denemeler.
    public static readonly SpecimenLockKind[] Pool = { SpecimenLockKind.Drawer, SpecimenLockKind.Geiger, SpecimenLockKind.Attempts };

    // Sağ sayfa ortak yerleşimi: üst yarı düzenek (açılınca da görünür), orta kilit düğmesi, alt yarı parçalar.
    // Kilit açılınca alt yarıdaki parçalar gizlenir, numune kartları oraya çıkar.
    public static readonly Rect Notes = new Rect(.09f, .11f, .82f, .74f), Frame = new Rect(.09f, .52f, .82f, .33f),
        Turn = new Rect(.3f, .42f, .4f, .07f), Rewards = new Rect(.1f, .07f, .8f, .33f);
    public const float LowerHalf = .45f;

    // Ödül kartları alt alanda yan yana.
    public static Rect Reward(int index, int count)
    {
        count = Mathf.Max(1, count);
        if (count == 1) return new Rect(.14f, Rewards.y, .72f, Rewards.height);
        float width = Rewards.width / count;
        return new Rect(Rewards.x + index * width + .005f, Rewards.y, width - .01f, Rewards.height);
    }

    // ASCII simgeler: her yazı tipinde var.
    public static readonly string[] Glyphs = { "O", "X", "+", "#", "*", "%", "&", "@", "$", "?", "!", "=", "~", "^", "<", ">" };

    public static ISpecimenLockPuzzle Create(SpecimenLockKind kind, int seed) => kind switch
    {
        SpecimenLockKind.Rings => RingLock.Generate(seed),
        SpecimenLockKind.Threads => ThreadLock.Generate(seed),
        SpecimenLockKind.Glyphs => GlyphLock.Generate(seed),
        SpecimenLockKind.Scale => ScaleLock.Generate(seed),
        SpecimenLockKind.Geiger => GeigerLock.Generate(seed),
        SpecimenLockKind.Attempts => AttemptsLock.Generate(seed),
        _ => DrawerLock.Generate(seed)
    };

    public static string Id(SpecimenLockKind kind, int seed) => kind.ToString().ToLowerInvariant() + "." + seed;

    public static bool TryParseId(string id, out SpecimenLockKind kind, out int seed)
    {
        kind = SpecimenLockKind.Drawer; seed = 0;
        int dot = id?.LastIndexOf('.') ?? -1;
        if (dot <= 0 || !int.TryParse(id.Substring(dot + 1), out seed)) return false;
        string name = id.Substring(0, dot);
        foreach (var k in Kinds) if (k.ToString().ToLowerInvariant() == name) { kind = k; return true; }
        return false;
    }
}
