namespace EnglishWords.Models;

public class GameState
{
    public string GameMode { get; set; } = string.Empty;

    /// <summary>
    /// 1: Level 1 (10 soru)
    /// 2: Level 2 (20 soru: 2xL2 + 2xL1, hatasız)
    /// 3: Level 3 (30 soru: 2xL3 + 2xL2 + 1xL1, hatasız)
    /// 4: Level 4 (40 soru: 2xL4 + 2xL3 + 1xL2 + 1xL1, hatasız)
    /// 5: Süper Level (40 soru karışık, en kısa sürede en çok doğru)
    /// </summary>
    public int CurrentLevel { get; set; } = 1;

    /// <summary>
    /// Mevcut level için sıradaki soruların Kart ID kuyruğu.
    /// </summary>
    public List<int> Queue { get; set; } = new();

    /// <summary>
    /// Mevcut level'ın toplam soru sayısı (L1:10, L2:20, L3:30, L4:40, L5:40).
    /// </summary>
    public int LevelTotalQuestions { get; set; } = 10;

    /// <summary>
    /// Mevcut level'da şu ana kadar doğru cevaplanan soru sayısı (L2-L4'te yanlışta 0'lanır).
    /// </summary>
    public int LevelCorrectProgress { get; set; }

    /// <summary>
    /// Mevcut level'da geçen toplam süre (saniye).
    /// </summary>
    public int LevelElapsedSeconds { get; set; }

    /// <summary>
    /// 5. Level (Süper Level) tamamlandığında elde edilen doğru sayısı ve süre.
    /// </summary>
    public int SuperLevelBestCorrect { get; set; }
    public int SuperLevelBestTimeSeconds { get; set; }

    /// <summary>
    /// Oturum genel toplam geçen süre (saniye).
    /// </summary>
    public int TotalElapsedSeconds { get; set; }

    public List<int> SolvedCardIds { get; set; } = new();
    public int SessionScore { get; set; }
    public int SessionCorrectCount { get; set; }
    public int SessionWrongCount { get; set; }
    public int CurrentStreak { get; set; }
    public bool IsAllLevelsCompleted { get; set; }
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
}
