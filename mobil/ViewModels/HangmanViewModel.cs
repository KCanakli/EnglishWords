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
    private DateTime _questionStartTimeUtc;
    private bool _isTransitioning;

    public event Action? RequestCardShake;

    public ObservableCollection<LetterButtonItem> LetterButtons { get; } = new();
    public ObservableCollection<string> Hearts { get; } = new();

    [ObservableProperty]
    private CardItem? _currentCard;

    [ObservableProperty]
    private int _currentLevel = 1;

    [ObservableProperty]
    private string _levelBadgeText = "LEVEL 1 (10 Soru)";

    [ObservableProperty]
    private string _levelRuleText = "1. Level'daki 10 sorunun tamamını doğru tamamla!";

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
    private string _progressText = "Level 1 • 0/10";

    [ObservableProperty]
    private string _feedbackMessage = string.Empty;

    [ObservableProperty]
    private string _feedbackColor = "#16A34A";

    [ObservableProperty]
    private bool _hasFeedback;

    [ObservableProperty]
    private bool _isSessionCompleted;

    [ObservableProperty]
    private string _completedSummaryText = string.Empty;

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
            CurrentLevel = _state.CurrentLevel;
            LevelBadgeText = GameEngineService.GetLevelTitle(_state.CurrentLevel);
            LevelRuleText = GameEngineService.GetLevelRuleSubtitle(_state.CurrentLevel);
            SessionScore = _state.SessionScore;
            CurrentStreak = _state.CurrentStreak;
            int totalInLvl = Math.Max(1, _state.LevelTotalQuestions);
            int mins = _state.LevelElapsedSeconds / 60;
            int secs = _state.LevelElapsedSeconds % 60;
            ProgressText = $"Lv.{_state.CurrentLevel}/5 • Doğru: {_state.LevelCorrectProgress}/{totalInLvl} • ⏱️ {mins:D2}:{secs:D2}";
        }
    }

    private int GetQuestionElapsedSeconds()
    {
        int elapsed = (int)Math.Round((DateTime.UtcNow - _questionStartTimeUtc).TotalSeconds);
        return Math.Clamp(elapsed, 1, QuestionTimeLimitSeconds);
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

        if (_state is null || _state.IsAllLevelsCompleted || _state.Queue.Count == 0)
        {
            IsSessionCompleted = true;
            CurrentCard = null;
            MaskedWordDisplay = string.Empty;
            if (_state is not null)
            {
                int mins = _state.LevelElapsedSeconds / 60;
                int secs = _state.LevelElapsedSeconds % 60;
                CompletedSummaryText = $"5. Level (Süper Level) Tamamlandı!\n✅ Doğru: {_state.LevelCorrectProgress}/40  |  ⏱️ Süre: {mins:D2}:{secs:D2}";
            }
            return;
        }

        IsSessionCompleted = false;
        int nextCardId = _state.Queue[0];
        CurrentCard = _allCards.FirstOrDefault(c => c.Id == nextCardId) ?? _allCards.First();
        UpdateMaskedWord(revealAll: false);
        SyncCounters();
        _questionStartTimeUtc = DateTime.UtcNow;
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

        string targetEnglish = CurrentCard.English;
        UpdateMaskedWord(revealAll: true);
        RequestCardShake?.Invoke();

        var res = await _gameEngineService.ProcessAnswerAsync(
            _state,
            CurrentCard.Id,
            isCorrect: false,
            hintCount: HintCount,
            pointsEarned: 0,
            questionElapsedSeconds: QuestionTimeLimitSeconds);

        FeedbackColor = "#DC2626";
        FeedbackMessage = res.LevelRestarted
            ? $"⏰ Süre Doldu! Doğru Cevap: {targetEnglish}\n{res.LevelStatusMessage}"
            : $"⏰ Süre Doldu (90 sn)! Doğru Cevap: {targetEnglish}";
        HasFeedback = true;

        UpdateOfflineBanner((res.SyncedOnline, res.WarningMessage));
        SyncCounters();

        await Task.Delay(res.LevelRestarted ? 2400 : 2000);
        LoadNextCardFromQueue();
    }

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

                int elapsedSec = GetQuestionElapsedSeconds();
                int earnedPoints = Math.Max(1, 10 - HintCount);
                try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(80)); } catch { }

                var res = await _gameEngineService.ProcessAnswerAsync(
                    _state,
                    CurrentCard.Id,
                    isCorrect: true,
                    hintCount: HintCount,
                    pointsEarned: earnedPoints,
                    questionElapsedSeconds: elapsedSec);

                FeedbackColor = "#15803D";
                FeedbackMessage = res.LevelAdvanced || res.GameCompleted
                    ? res.LevelStatusMessage
                    : $"Harika! Doğru Tamamladın (+{earnedPoints} Puan • {elapsedSec} sn) 🎉";
                HasFeedback = true;

                UpdateOfflineBanner((res.SyncedOnline, res.WarningMessage));
                SyncCounters();

                await Task.Delay((res.LevelAdvanced || res.GameCompleted) ? 2200 : 1100);
                LoadNextCardFromQueue();
            }
        }
        else
        {
            btn.BackgroundColor = "#E2E8F0";
            btn.BorderColor = "#CBD5E1";
            btn.TextColor = "#94A3B8";

            LivesRemaining = Math.Max(0, LivesRemaining - 1);
            UpdateHeartsDisplay();
            RequestCardShake?.Invoke();

            if (LivesRemaining <= 0)
            {
                _isTransitioning = true;
                StopQuestionTimer();
                _hintCts?.Cancel();
                IsHintBannerVisible = false;

                int elapsedSec = GetQuestionElapsedSeconds();
                string targetEnglish = CurrentCard.English;
                UpdateMaskedWord(revealAll: true);

                var res = await _gameEngineService.ProcessAnswerAsync(
                    _state,
                    CurrentCard.Id,
                    isCorrect: false,
                    hintCount: HintCount,
                    pointsEarned: 0,
                    questionElapsedSeconds: elapsedSec);

                FeedbackColor = "#DC2626";
                FeedbackMessage = res.LevelRestarted
                    ? $"Kalpler Bitti! Doğru Cevap: {targetEnglish}\n{res.LevelStatusMessage}"
                    : $"Kalpler Bitti! Doğru Cevap: {targetEnglish}";
                HasFeedback = true;

                UpdateOfflineBanner((res.SyncedOnline, res.WarningMessage));
                SyncCounters();

                await Task.Delay(res.LevelRestarted ? 2400 : 2000);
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
            "Yeni Oyun (Level 1'den Başla)",
            "Harf tahmin oyunu ilerlemeniz Level 1'den yeniden başlayacak (Toplam puanınız korunur). Devam edilsin mi?",
            "Evet, Level 1'den Başla",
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
