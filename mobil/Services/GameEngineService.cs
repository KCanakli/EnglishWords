using System.Text.Json;
using EnglishWords.Models;

namespace EnglishWords.Services;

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
        Path.Combine(FileSystem.AppDataDirectory, $"game_state_{mode}.json");

    public bool HasSavedSession(string mode)
    {
        var path = GetStateFilePath(mode);
        return File.Exists(path);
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
                if (loaded is not null && loaded.Queue.Count > 0)
                {
                    return loaded;
                }
            }
            catch
            {
                // Bozuk dosya durumunda yeni oturum başlat
            }
        }

        var cards = await _cardRepository.GetCardsAsync();
        var shuffledIds = cards
            .Select(c => c.Id)
            .OrderBy(_ => _random.Next())
            .ToList();

        var freshState = new GameState
        {
            GameMode = mode,
            Queue = shuffledIds,
            SolvedCardIds = new List<int>(),
            RepeatedOnceCardIds = new List<int>(),
            SessionScore = 0,
            SessionCorrectCount = 0,
            SessionWrongCount = 0,
            CurrentStreak = 0,
            LastUpdatedUtc = DateTime.UtcNow
        };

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
    /// Cevap sonucuna göre kuyruk algoritmasını çalıştırır, yerel durumu kaydeder ve Supabase'e loglar.
    /// - Doğru cevap: Kart mevcut sıradan 8 soru sonrasına (oturum başına en fazla 1 tekrar olacak şekilde) eklenir.
    /// - Yanlış cevap: 0 puan. Kart mevcut sıradan 4 soru sonrasına (kalan soru 4'ten azsa en sona) eklenir.
    /// </summary>
    public async Task<(bool SyncedOnline, string? WarningMessage)> ProcessAnswerAsync(
        GameState state,
        int cardId,
        bool isCorrect,
        int hintCount,
        int pointsEarned)
    {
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

            if (!state.SolvedCardIds.Contains(cardId))
            {
                state.SolvedCardIds.Add(cardId);
            }

            // Oturum başına en fazla 1 kez 8 soru sonrasına tekrar ekle
            if (!state.RepeatedOnceCardIds.Contains(cardId))
            {
                state.RepeatedOnceCardIds.Add(cardId);
                int insertIdx = Math.Min(state.Queue.Count, 8);
                state.Queue.Insert(insertIdx, cardId);
            }
        }
        else
        {
            state.SessionWrongCount += 1;
            state.CurrentStreak = 0;

            // Yanlış cevap: 4 soru sonrasına (kalan soru 4'ten azsa kuyruğun en sonuna) ekle
            int insertIdx = Math.Min(state.Queue.Count, 4);
            state.Queue.Insert(insertIdx, cardId);
        }

        await SaveSessionAsync(state);

        return await _supabaseService.LogAnswerAndUpdateScoreAsync(
            cardId,
            state.GameMode,
            isCorrect,
            hintCount,
            finalPoints);
    }
}
