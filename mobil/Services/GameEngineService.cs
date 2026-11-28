using System.Text.Json;
using EnglishWords.Models;

namespace EnglishWords.Services;

public class LevelProcessResult
{
    public bool SyncedOnline { get; set; }
    public string? WarningMessage { get; set; }
    public bool LevelRestarted { get; set; }
    public bool LevelAdvanced { get; set; }
    public bool GameCompleted { get; set; }
    public int PreviousLevel { get; set; }
    public int NewLevel { get; set; }
    public string LevelStatusMessage { get; set; } = string.Empty;
}

public class GameEngineService
{
    public const string ModeMultipleChoice = "multiple_choice";
    public const string ModeHangman = "hangman";

    private readonly CardRepository _cardRepository;
    private readonly SupabaseService _supabaseService;
    private readonly Random _random = new();

    public GameEngineService(CardRepository cardRepository, SupabaseService supabaseService)
    {
        _cardRepository = cardRepository;
        _supabaseService = supabaseService;
    }

    public string GetStateFilePath(string mode) =>
        Path.Combine(FileSystem.AppDataDirectory, $"game_state_v2_{mode}.json");

    public static string GetLevelTitle(int level) => level switch
    {
        1 => "LEVEL 1 (10 Soru)",
        2 => "LEVEL 2 (20 Soru • Hatasız)",
        3 => "LEVEL 3 (30 Soru • Hatasız)",
        4 => "LEVEL 4 (40 Soru • Hatasız)",
        5 => "🌟 SÜPER LEVEL (40 Karışık)",
        _ => $"LEVEL {level}"
    };

    public static string GetLevelRuleSubtitle(int level) => level switch
    {
        1 => "1. Level'daki 10 sorunun tamamını doğru tamamla!",
        2 => "2 Soru L2 + 2 Soru L1 • Yanlışta Level 2 baştan başlar!",
        3 => "2 Soru L3 + 2 Soru L2 + 1 Soru L1 • Yanlışta Level 3 baştan başlar!",
        4 => "2 Soru L4 + 2 Soru L3 + 1'er L2/L1 • Yanlışta Level 4 baştan başlar!",
        5 => "🏆 Şampiyonluk Turu: 40 Karışık Soru • En Kısa Sürede En Çok Doğru!",
        _ => string.Empty
    };

    /// <summary>
    /// 40 soruyu 10'ar adetlik 4 havuza böler:
    /// Level 1: Kart 1..10
    /// Level 2: Kart 11..20
    /// Level 3: Kart 21..30
    /// Level 4: Kart 31..40
    /// İlgili level'ın ağırlıklı soru örüntüsüne göre kuyruğu üretir.
    /// </summary>
    public List<int> BuildLevelQueue(int level)
    {
        var l1 = Enumerable.Range(1, 10).OrderBy(_ => _random.Next()).ToList();
        var l2 = Enumerable.Range(11, 10).OrderBy(_ => _random.Next()).ToList();
        var l3 = Enumerable.Range(21, 10).OrderBy(_ => _random.Next()).ToList();
        var l4 = Enumerable.Range(31, 10).OrderBy(_ => _random.Next()).ToList();

        if (level == 1)
        {
            // Level 1: İlk 10 soru
            return l1;
        }

        if (level == 2)
        {
            // Level 2 (20 soru): 2 soru Level 2'den, 2 soru Level 1'den
            var q = new List<int>(20);
            int i2 = 0, i1 = 0;
            while (i2 < l2.Count || i1 < l1.Count)
            {
                for (int k = 0; k < 2 && i2 < l2.Count; k++) q.Add(l2[i2++]);
                for (int k = 0; k < 2 && i1 < l1.Count; k++) q.Add(l1[i1++]);
            }
            return q;
        }

        if (level == 3)
        {
            // Level 3 (30 soru): 2 soru Level 3'ten, 2 soru Level 2'den, 1 soru Level 1'den (kalan L1 soruları da dahil toplam 30 soru)
            var q = new List<int>(30);
            int i3 = 0, i2 = 0, i1 = 0;
            while (i3 < l3.Count || i2 < l2.Count || i1 < l1.Count)
            {
                for (int k = 0; k < 2 && i3 < l3.Count; k++) q.Add(l3[i3++]);
                for (int k = 0; k < 2 && i2 < l2.Count; k++) q.Add(l2[i2++]);
                for (int k = 0; k < 1 && i1 < l1.Count; k++) q.Add(l1[i1++]);
            }
            return q;
        }

        if (level == 4)
        {
            // Level 4 (40 soru): 2 soru Level 4'ten, 2 soru Level 3'ten, 1 soru Level 2'den, 1 soru Level 1'den (kalan L2/L1 dahil toplam 40 soru)
            var q = new List<int>(40);
            int i4 = 0, i3 = 0, i2 = 0, i1 = 0;
            while (i4 < l4.Count || i3 < l3.Count || i2 < l2.Count || i1 < l1.Count)
            {
                for (int k = 0; k < 2 && i4 < l4.Count; k++) q.Add(l4[i4++]);
                for (int k = 0; k < 2 && i3 < l3.Count; k++) q.Add(l3[i3++]);
                for (int k = 0; k < 1 && i2 < l2.Count; k++) q.Add(l2[i2++]);
                for (int k = 0; k < 1 && i1 < l1.Count; k++) q.Add(l1[i1++]);
            }
            return q;
        }

        // Level 5 (Süper Level): 40 sorunun tamamı tamamen karışık
        return Enumerable.Range(1, 40).OrderBy(_ => _random.Next()).ToList();
    }

    public void ConfigureLevel(GameState state, int level)
    {
        state.CurrentLevel = level;
        state.Queue = BuildLevelQueue(level);
        state.LevelTotalQuestions = state.Queue.Count;
        state.LevelCorrectProgress = 0;
        state.LevelElapsedSeconds = 0;
        state.IsAllLevelsCompleted = false;
    }

    public async Task<GameState> LoadOrCreateSessionAsync(string mode, bool forceNewGame = false)
    {
        var path = GetStateFilePath(mode);

        if (!forceNewGame && File.Exists(path))
        {
            try
            {
                var json = await File.ReadAllTextAsync(path);
                var loaded = JsonSerializer.Deserialize<GameState>(json);
                if (loaded is not null && (loaded.Queue.Count > 0 || loaded.IsAllLevelsCompleted))
                {
                    if (loaded.CurrentLevel < 1 || loaded.CurrentLevel > 5)
                    {
                        ConfigureLevel(loaded, 1);
                    }
                    return loaded;
                }
            }
            catch
            {
                // Bozuk dosya durumunda yeni oturum başlat
            }
        }

        var freshState = new GameState
        {
            GameMode = mode,
            SolvedCardIds = new List<int>(),
            SessionScore = 0,
            SessionCorrectCount = 0,
            SessionWrongCount = 0,
            CurrentStreak = 0,
            TotalElapsedSeconds = 0,
            LastUpdatedUtc = DateTime.UtcNow
        };
        ConfigureLevel(freshState, 1);

        await SaveSessionAsync(freshState);
        return freshState;
    }

    public async Task SaveSessionAsync(GameState state)
    {
        try
        {
            state.LastUpdatedUtc = DateTime.UtcNow;
            var path = GetStateFilePath(state.GameMode);
            var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(path, json);
        }
        catch
        {
            // Dosya yazma hatası oyunu durdurmamalı
        }
    }

    public async Task ResetAllSessionsAsync()
    {
        foreach (var mode in new[] { ModeMultipleChoice, ModeHangman })
        {
            var path = GetStateFilePath(mode);
            if (File.Exists(path))
            {
                try { File.Delete(path); } catch { }
            }
            await LoadOrCreateSessionAsync(mode, forceNewGame: true);
        }
    }

    /// <summary>
    /// 5-Level kurallarına göre cevabı işler:
    /// - Level 1: İlk 10 sorunun tamamına doğru cevap verilene kadar 2. level'a geçilmez (yanlış yapılan soru Level 1 kuyruğunun sonuna eklenir).
    /// - Level 2, 3, 4: O level'daki tüm soruların arka arkaya doğru cevaplanması gerekir. Her yanlış cevapta o level EN BAŞTAN başlar!
    /// - Level 5 (Süper Level): 40 soru karışık sorulur; en kısa zamanda en çok doğru soru çözen Şampiyon olur.
    /// </summary>
    public async Task<LevelProcessResult> ProcessAnswerAsync(
        GameState state,
        int cardId,
        bool isCorrect,
        int hintCount,
        int pointsEarned,
        int questionElapsedSeconds)
    {
        var result = new LevelProcessResult
        {
            PreviousLevel = state.CurrentLevel,
            NewLevel = state.CurrentLevel
        };

        int clampedElapsed = Math.Clamp(questionElapsedSeconds, 1, 120);
        state.LevelElapsedSeconds += clampedElapsed;
        state.TotalElapsedSeconds += clampedElapsed;

        if (state.Queue.Count > 0 && state.Queue[0] == cardId)
        {
            state.Queue.RemoveAt(0);
        }
        else
        {
            state.Queue.Remove(cardId);
        }

        int finalPoints = isCorrect ? Math.Max(1, pointsEarned) : 0;

        if (isCorrect)
        {
            state.SessionScore += finalPoints;
            state.SessionCorrectCount += 1;
            state.CurrentStreak += 1;
            state.LevelCorrectProgress += 1;

            if (!state.SolvedCardIds.Contains(cardId))
            {
                state.SolvedCardIds.Add(cardId);
            }

            if (state.Queue.Count == 0)
            {
                if (state.CurrentLevel < 5)
                {
                    int nextLevel = state.CurrentLevel + 1;
                    ConfigureLevel(state, nextLevel);
                    result.LevelAdvanced = true;
                    result.NewLevel = nextLevel;
                    result.LevelStatusMessage = nextLevel == 5
                        ? "🌟 Tebrikler! 4. Level Bitti! Şimdi 5. LEVEL (SÜPER LEVEL - 40 Karışık Soru) Başlıyor!"
                        : $"🎉 Tebrikler! Level {result.PreviousLevel} Tamamlandı! LEVEL {nextLevel} Başlıyor!";
                }
                else
                {
                    // 5. Level (Süper Level) tamamlandı!
                    state.IsAllLevelsCompleted = true;
                    if (state.LevelCorrectProgress > state.SuperLevelBestCorrect ||
                        (state.LevelCorrectProgress == state.SuperLevelBestCorrect &&
                         (state.SuperLevelBestTimeSeconds == 0 || state.LevelElapsedSeconds < state.SuperLevelBestTimeSeconds)))
                    {
                        state.SuperLevelBestCorrect = state.LevelCorrectProgress;
                        state.SuperLevelBestTimeSeconds = state.LevelElapsedSeconds;
                    }
                    result.GameCompleted = true;
                    result.LevelStatusMessage = $"🏆 SÜPER LEVEL TAMAMLANDI! {state.LevelCorrectProgress}/40 Doğru • Süre: {state.LevelElapsedSeconds} sn";
                }
            }
        }
        else
        {
            state.SessionWrongCount += 1;
            state.CurrentStreak = 0;

            if (state.CurrentLevel == 1)
            {
                // 1. Level: Tüm sorulara doğru cevap verilene kadar 2. level'a geçilmez -> yanlış yapılan soru tekrar sorulmak üzere kuyruk sonuna eklenir
                state.Queue.Add(cardId);
                result.LevelStatusMessage = "1. Level: Tüm sorular doğru olana kadar bu soru tekrar sorulacak!";
            }
            else if (state.CurrentLevel >= 2 && state.CurrentLevel <= 4)
            {
                // 2., 3. ve 4. Level: Tüm sorular arka arkaya doğru cevaplanmalı; her yanlış cevapta level en baştan başlar!
                int lvl = state.CurrentLevel;
                ConfigureLevel(state, lvl);
                result.LevelRestarted = true;
                result.LevelStatusMessage = $"⚠️ Level {lvl}'de hata yaptın! Kural gereği Level {lvl} en baştan (0/{state.LevelTotalQuestions}) başladı!";
            }
            else
            {
                // 5. Level (Süper Level): 40 karışık soru devam eder, eğer son soruysa tamamlanır
                if (state.Queue.Count == 0)
                {
                    state.IsAllLevelsCompleted = true;
                    result.GameCompleted = true;
                    result.LevelStatusMessage = $"🏆 SÜPER LEVEL TAMAMLANDI! {state.LevelCorrectProgress}/40 Doğru • Süre: {state.LevelElapsedSeconds} sn";
                }
            }
        }

        await SaveSessionAsync(state);

        var sync = await _supabaseService.LogAnswerAndUpdateScoreAsync(
            cardId,
            state.GameMode,
            isCorrect,
            hintCount,
            finalPoints,
            clampedElapsed,
            state.CurrentLevel);

        result.SyncedOnline = sync.SyncedOnline;
        result.WarningMessage = sync.WarningMessage;
        return result;
    }
}
