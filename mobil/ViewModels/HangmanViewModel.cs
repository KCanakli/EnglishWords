using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishWords.Models;
using EnglishWords.Services;

namespace EnglishWords.ViewModels;

public partial class LetterButtonItem : ObservableObject
{
    public char Letter { get; set; }
    public string Display => Letter.ToString();

    [ObservableProperty]
    private bool _isEnabled = true;

    [ObservableProperty]
    private string _backgroundColor = "#FFFFFF";

    [ObservableProperty]
    private string _borderColor = "#94A3B8";

    [ObservableProperty]
    private string _textColor = "#0F172A";
}

public partial class HangmanViewModel : ObservableObject
{
    public const int MaxLives = 6;
    public const int QuestionTimeLimitSeconds = 90;

    private readonly CardRepository _cardRepository;
    private readonly GameEngineService _gameEngineService;
    private readonly SupabaseService _supabaseService;

    private GameState? _state;
    private IReadOnlyList<CardItem> _allCards = Array.Empty<CardItem>();
    private readonly HashSet<char> _guessedLetters = new();
    private CancellationTokenSource? _hintCts;
    private CancellationTokenSource? _timerCts;
    private bool _isTransitioning;

    public event Action? RequestCardShake;

    public ObservableCollection<LetterButtonItem> LetterButtons { get; } = new();
    public ObservableCollection<string> Hearts { get; } = new();

    [ObservableProperty]
    private CardItem? _currentCard;

    [ObservableProperty]
    private int _remainingSeconds = QuestionTimeLimitSeconds;

    [ObservableProperty]
    private string _timerText = "⏱️ 90 sn";

    [ObservableProperty]
    private double _timerProgress = 1.0;

    [ObservableProperty]
    private string _timerBadgeBackground = "#F3E8FF";

    [ObservableProperty]
    private string _timerBadgeBorder = "#C084FC";

    [ObservableProperty]
    private string _timerBadgeTextColor = "#6B21A8";

    [ObservableProperty]
    private string _maskedWordDisplay = string.Empty;

    [ObservableProperty]
    private int _livesRemaining = MaxLives;

    [ObservableProperty]
    private int _hintCount;

    [ObservableProperty]
    private int _potentialPoints = 10;

    [ObservableProperty]
    private string _potentialPointsBadge = "🏆 +10 Puan";

    [ObservableProperty]
    private bool _isHintBannerVisible;

    [ObservableProperty]
    private string _hintBannerText = string.Empty;

    [ObservableProperty]
    private int _totalScore;

    [ObservableProperty]
    private int _sessionScore;

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private string _progressText = "40 Kart";

    [ObservableProperty]
    private string _feedbackMessage = string.Empty;

    [ObservableProperty]
    private string _feedbackColor = "#16A34A";

    [ObservableProperty]
    private bool _hasFeedback;

    [ObservableProperty]
    private bool _isSessionCompleted;

    [ObservableProperty]
    private bool _isOfflineBannerVisible;

    [ObservableProperty]
    private string _offlineBannerText = string.Empty;

    public HangmanViewModel(
        CardRepository cardRepository,
        GameEngineService gameEngineService,
        SupabaseService supabaseService)
    {
        _cardRepository = cardRepository;
        _gameEngineService = gameEngineService;
        _supabaseService = supabaseService;
    }

    public async Task InitializeAsync(bool forceNewGame = false)
    {
        _allCards = await _cardRepository.GetCardsAsync();
        _state = await _gameEngineService.LoadOrCreateSessionAsync(GameEngineService.ModeHangman, forceNewGame);
        SyncCounters();
        LoadNextCardFromQueue();
    }

    private void SyncCounters()
    {
        var profile = _supabaseService.GetLocalUserProfile();
        TotalScore = profile.TotalScore;
        if (_state is not null)
        {
            SessionScore = _state.SessionScore;
            CurrentStreak = _state.CurrentStreak;
            ProgressText = $"Çözülen: {_state.SolvedCardIds.Count}/40 • Kuyruk: {_state.Queue.Count}";
        }
    }

    private void UpdateHeartsDisplay()
    {
        Hearts.Clear();
        for (int i = 0; i < MaxLives; i++)
        {
            Hearts.Add(i < LivesRemaining ? "❤️" : "🖤");
        }
    }

    private void UpdatePotentialPoints()
    {
        PotentialPoints = Math.Max(1, 10 - HintCount);
        PotentialPointsBadge = $"🏆 +{PotentialPoints} Puan";
    }

    private void BuildKeyboard()
    {
        LetterButtons.Clear();
        for (char c = 'A'; c <= 'Z'; c++)
        {
            LetterButtons.Add(new LetterButtonItem { Letter = c });
        }
    }

    private void UpdateMaskedWord(bool revealAll = false)
    {
        if (CurrentCard is null)
        {
            MaskedWordDisplay = string.Empty;
            return;
        }

        var phrase = CurrentCard.English.ToUpperInvariant();
        var words = phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var renderedWords = new List<string>(words.Length);

        foreach (var word in words)
        {
            var chars = new List<string>(word.Length);
            foreach (char ch in word)
            {
                if (!char.IsLetter(ch) || revealAll || _guessedLetters.Contains(ch))
                {
                    chars.Add(ch.ToString());
                }
                else
                {
                    chars.Add("_");
                }
            }
            renderedWords.Add(string.Join(" ", chars));
        }

        // Kelimeler arası boşluklar net görünsün
        MaskedWordDisplay = string.Join("    ", renderedWords);
    }

    private bool IsAllLettersGuessed()
    {
        if (CurrentCard is null) return false;
        foreach (char ch in CurrentCard.English.ToUpperInvariant())
        {
            if (char.IsLetter(ch) && !_guessedLetters.Contains(ch))
                return false;
        }
        return true;
    }

    private void LoadNextCardFromQueue()
    {
        StopQuestionTimer();
        _hintCts?.Cancel();
        IsHintBannerVisible = false;
        HintBannerText = string.Empty;
        HasFeedback = false;
        FeedbackMessage = string.Empty;
        _isTransitioning = false;
        _guessedLetters.Clear();

        LivesRemaining = MaxLives;
        UpdateHeartsDisplay();

        HintCount = 0;
        UpdatePotentialPoints();
        BuildKeyboard();

        if (_state is null || _state.Queue.Count == 0)
        {
            IsSessionCompleted = true;
            CurrentCard = null;
            MaskedWordDisplay = string.Empty;
            return;
        }

        IsSessionCompleted = false;
        int nextCardId = _state.Queue[0];
        CurrentCard = _allCards.FirstOrDefault(c => c.Id == nextCardId) ?? _allCards.First();
        UpdateMaskedWord(revealAll: false);
        SyncCounters();
        StartQuestionTimer();
    }

    public void StopQuestionTimer()
    {
        _timerCts?.Cancel();
        _timerCts = null;
    }

    private void UpdateTimerVisuals(int secondsLeft)
    {
        RemainingSeconds = secondsLeft;
        TimerText = $"⏱️ {secondsLeft} sn";
        TimerProgress = Math.Clamp((double)secondsLeft / QuestionTimeLimitSeconds, 0.0, 1.0);

        if (secondsLeft <= 15)
        {
            TimerBadgeBackground = "#FEE2E2";
            TimerBadgeBorder = "#EF4444";
            TimerBadgeTextColor = "#B91C1C";
        }
        else if (secondsLeft <= 30)
        {
            TimerBadgeBackground = "#FEF3C7";
            TimerBadgeBorder = "#F59E0B";
            TimerBadgeTextColor = "#B45309";
        }
        else
        {
            TimerBadgeBackground = "#F3E8FF";
            TimerBadgeBorder = "#C084FC";
            TimerBadgeTextColor = "#6B21A8";
        }
    }

    private void StartQuestionTimer()
    {
        StopQuestionTimer();
        UpdateTimerVisuals(QuestionTimeLimitSeconds);

        _timerCts = new CancellationTokenSource();
        var token = _timerCts.Token;
        _ = RunCountdownAsync(token);
    }

    private async Task RunCountdownAsync(CancellationToken token)
    {
        try
        {
            for (int sec = QuestionTimeLimitSeconds - 1; sec >= 0; sec--)
            {
                await Task.Delay(1000, token);
                if (token.IsCancellationRequested)
                    return;

                UpdateTimerVisuals(sec);

                if (sec == 0)
                {
                    await HandleTimeoutAsync();
                    return;
                }
            }
        }
        catch (TaskCanceledException)
        {
            // Soru tamamlandığında veya sayfadan çıkıldığında iptal edilir
        }
    }

    private async Task HandleTimeoutAsync()
    {
        if (_isTransitioning || CurrentCard is null || _state is null)
            return;

        _isTransitioning = true;
        StopQuestionTimer();
        _hintCts?.Cancel();
        IsHintBannerVisible = false;

        UpdateMaskedWord(revealAll: true);
        FeedbackColor = "#DC2626";
        FeedbackMessage = $"⏰ Süre Doldu (90 sn)! Doğru Cevap: {CurrentCard.English}";
        HasFeedback = true;

        RequestCardShake?.Invoke();

        var syncRes = await _gameEngineService.ProcessAnswerAsync(
            _state,
            CurrentCard.Id,
            isCorrect: false,
            hintCount: HintCount,
            pointsEarned: 0);

        UpdateOfflineBanner(syncRes);
        SyncCounters();

        await Task.Delay(2000);
        LoadNextCardFromQueue();
    }

    /// <summary>
    /// Yardım / Cevabı Gör butonu:
    /// Öğrenci sınırsız kez basabilir. Her basışta hintCount 1 artar, kazanılabilecek puan Math.Max(1, 10 - hintCount) olarak güncellenir.
    /// Doğru İngilizce cevap klavyeyi kilitlemeyen bilgi bandında 4 saniye görünür ve otomatik kaybolur.
    /// </summary>
    [RelayCommand]
    private async Task ShowHintAsync()
    {
        if (CurrentCard is null || _isTransitioning)
            return;

        HintCount += 1;
        UpdatePotentialPoints();

        _hintCts?.Cancel();
        _hintCts = new CancellationTokenSource();
        var token = _hintCts.Token;

        HintBannerText = $"💡 İpucu (4 sn):  {CurrentCard.English.ToUpperInvariant()}";
        IsHintBannerVisible = true;

        try
        {
            await Task.Delay(4000, token);
            if (!token.IsCancellationRequested)
            {
                IsHintBannerVisible = false;
            }
        }
        catch (TaskCanceledException)
        {
            // Yeni ipucu basıldığında veya yeni soruya geçildiğinde iptal edilir
        }
    }

    [RelayCommand]
    private async Task GuessLetterAsync(LetterButtonItem? btn)
    {
        if (btn is null || !btn.IsEnabled || _isTransitioning || CurrentCard is null || _state is null)
            return;

        btn.IsEnabled = false;
        char letter = char.ToUpperInvariant(btn.Letter);
        _guessedLetters.Add(letter);

        string targetUpper = CurrentCard.English.ToUpperInvariant();
        bool containsLetter = targetUpper.Contains(letter);

        if (containsLetter)
        {
            // Seçilen doğru harf yeşil
            btn.BackgroundColor = "#22C55E";
            btn.BorderColor = "#15803D";
            btn.TextColor = "#FFFFFF";

            UpdateMaskedWord(revealAll: false);

            if (IsAllLettersGuessed())
            {
                _isTransitioning = true;
                StopQuestionTimer();
                _hintCts?.Cancel();
                IsHintBannerVisible = false;

                int earnedPoints = Math.Max(1, 10 - HintCount);
                FeedbackColor = "#15803D";
                FeedbackMessage = $"Harika! Doğru Tamamladın (+{earnedPoints} Puan) 🎉";
                HasFeedback = true;

                try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(80)); } catch { }

                var syncRes = await _gameEngineService.ProcessAnswerAsync(
                    _state,
                    CurrentCard.Id,
                    isCorrect: true,
                    hintCount: HintCount,
                    pointsEarned: earnedPoints);

                UpdateOfflineBanner(syncRes);
                SyncCounters();

                await Task.Delay(1100);
                LoadNextCardFromQueue();
            }
        }
        else
        {
            // Seçilen yanlış harf soluk gri ve pasif
            btn.BackgroundColor = "#E2E8F0";
            btn.BorderColor = "#CBD5E1";
            btn.TextColor = "#94A3B8";

            LivesRemaining = Math.Max(0, LivesRemaining - 1);
            UpdateHeartsDisplay();
            RequestCardShake?.Invoke();

            if (LivesRemaining <= 0)
            {
                // 6 hak doldu: soru yanlış sayılır ve doğru cevap 2 saniye gösterilir
                _isTransitioning = true;
                StopQuestionTimer();
                _hintCts?.Cancel();
                IsHintBannerVisible = false;

                UpdateMaskedWord(revealAll: true);
                FeedbackColor = "#DC2626";
                FeedbackMessage = $"Kalpler Bitti! Doğru Cevap: {CurrentCard.English}";
                HasFeedback = true;

                var syncRes = await _gameEngineService.ProcessAnswerAsync(
                    _state,
                    CurrentCard.Id,
                    isCorrect: false,
                    hintCount: HintCount,
                    pointsEarned: 0);

                UpdateOfflineBanner(syncRes);
                SyncCounters();

                await Task.Delay(2000);
                LoadNextCardFromQueue();
            }
        }
    }

    private void UpdateOfflineBanner((bool SyncedOnline, string? WarningMessage) syncRes)
    {
        if (!syncRes.SyncedOnline && !string.IsNullOrWhiteSpace(syncRes.WarningMessage))
        {
            OfflineBannerText = syncRes.WarningMessage;
            IsOfflineBannerVisible = true;
        }
        else
        {
            IsOfflineBannerVisible = false;
        }
    }

    [RelayCommand]
    private async Task StartNewGameAsync()
    {
        if (Shell.Current is null) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Yeni Oyun",
            "Harf tahmin oyunu ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Toplam puanınız korunur). Devam edilsin mi?",
            "Evet, Yeni Oyun",
            "İptal");

        if (!confirm) return;

        await InitializeAsync(forceNewGame: true);
    }

    [RelayCommand]
    private async Task GoBackToMenuAsync()
    {
        StopQuestionTimer();
        _hintCts?.Cancel();
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync("//MainMenuPage");
    }
}
