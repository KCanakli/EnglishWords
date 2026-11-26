using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishWords.Models;
using EnglishWords.Services;

namespace EnglishWords.ViewModels;

public partial class ChoiceOptionItem : ObservableObject
{
    public int CardId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }

    [ObservableProperty]
    private string _backgroundColor = "#FFFFFF";

    [ObservableProperty]
    private string _borderColor = "#CBD5E1";

    [ObservableProperty]
    private string _textColor = "#1E293B";
}

public partial class MultipleChoiceViewModel : ObservableObject
{
    public const int QuestionTimeLimitSeconds = 30;

    private readonly CardRepository _cardRepository;
    private readonly GameEngineService _gameEngineService;
    private readonly SupabaseService _supabaseService;
    private readonly Random _random = new();

    private GameState? _state;
    private IReadOnlyList<CardItem> _allCards = Array.Empty<CardItem>();
    private CancellationTokenSource? _timerCts;

    public event Action? RequestCardShake;

    public ObservableCollection<ChoiceOptionItem> Options { get; } = new();

    [ObservableProperty]
    private CardItem? _currentCard;

    [ObservableProperty]
    private int _remainingSeconds = QuestionTimeLimitSeconds;

    [ObservableProperty]
    private string _timerText = "⏱️ 30 sn";

    [ObservableProperty]
    private double _timerProgress = 1.0;

    [ObservableProperty]
    private string _timerBadgeBackground = "#E0F2FE";

    [ObservableProperty]
    private string _timerBadgeBorder = "#38BDF8";

    [ObservableProperty]
    private string _timerBadgeTextColor = "#0369A1";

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
    private bool _isOptionsEnabled = true;

    [ObservableProperty]
    private bool _isSessionCompleted;

    [ObservableProperty]
    private bool _isOfflineBannerVisible;

    [ObservableProperty]
    private string _offlineBannerText = string.Empty;

    public MultipleChoiceViewModel(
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
        _state = await _gameEngineService.LoadOrCreateSessionAsync(GameEngineService.ModeMultipleChoice, forceNewGame);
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

    private void LoadNextCardFromQueue()
    {
        StopQuestionTimer();
        HasFeedback = false;
        FeedbackMessage = string.Empty;
        IsOptionsEnabled = true;

        if (_state is null || _state.Queue.Count == 0)
        {
            IsSessionCompleted = true;
            CurrentCard = null;
            Options.Clear();
            return;
        }

        IsSessionCompleted = false;
        int nextCardId = _state.Queue[0];
        var card = _allCards.FirstOrDefault(c => c.Id == nextCardId) ?? _allCards.First();
        CurrentCard = card;

        var distractors = _allCards
            .Where(c => c.Id != card.Id)
            .OrderBy(_ => _random.Next())
            .Take(3)
            .ToList();

        var choiceList = new List<ChoiceOptionItem>
        {
            new() { CardId = card.Id, Text = card.Turkish, IsCorrect = true }
        };

        foreach (var d in distractors)
        {
            choiceList.Add(new ChoiceOptionItem
            {
                CardId = d.Id,
                Text = d.Turkish,
                IsCorrect = false
            });
        }

        Options.Clear();
        foreach (var item in choiceList.OrderBy(_ => _random.Next()))
        {
            Options.Add(item);
        }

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

        if (secondsLeft <= 7)
        {
            TimerBadgeBackground = "#FEE2E2";
            TimerBadgeBorder = "#EF4444";
            TimerBadgeTextColor = "#B91C1C";
        }
        else if (secondsLeft <= 15)
        {
            TimerBadgeBackground = "#FEF3C7";
            TimerBadgeBorder = "#F59E0B";
            TimerBadgeTextColor = "#B45309";
        }
        else
        {
            TimerBadgeBackground = "#E0F2FE";
            TimerBadgeBorder = "#38BDF8";
            TimerBadgeTextColor = "#0369A1";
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
            // Soru cevaplandığında veya sayfadan çıkıldığında iptal edilir
        }
    }

    private async Task HandleTimeoutAsync()
    {
        if (!IsOptionsEnabled || CurrentCard is null || _state is null)
            return;

        IsOptionsEnabled = false;
        StopQuestionTimer();

        var correctOpt = Options.FirstOrDefault(o => o.IsCorrect);
        if (correctOpt is not null)
        {
            correctOpt.BackgroundColor = "#22C55E";
            correctOpt.BorderColor = "#15803D";
            correctOpt.TextColor = "#FFFFFF";
        }

        FeedbackColor = "#DC2626";
        FeedbackMessage = $"⏰ Süre Doldu (30 sn)! Doğrusu: {CurrentCard.Turkish}";
        HasFeedback = true;

        RequestCardShake?.Invoke();

        var syncRes = await _gameEngineService.ProcessAnswerAsync(
            _state,
            CurrentCard.Id,
            isCorrect: false,
            hintCount: 0,
            pointsEarned: 0);

        if (!syncRes.SyncedOnline && !string.IsNullOrWhiteSpace(syncRes.WarningMessage))
        {
            OfflineBannerText = syncRes.WarningMessage;
            IsOfflineBannerVisible = true;
        }
        else
        {
            IsOfflineBannerVisible = false;
        }

        SyncCounters();

        await Task.Delay(1700);
        LoadNextCardFromQueue();
    }

    [RelayCommand]
    private async Task SpeakEnglishAsync()
    {
        if (CurrentCard is null || string.IsNullOrWhiteSpace(CurrentCard.English))
            return;

        try
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var enLocale = locales.FirstOrDefault(l =>
                l.Language.StartsWith("en", StringComparison.OrdinalIgnoreCase));

            var speechOptions = new SpeechOptions
            {
                Pitch = 1.0f,
                Volume = 1.0f,
                Locale = enLocale
            };

            await TextToSpeech.Default.SpeakAsync(CurrentCard.English, speechOptions);
        }
        catch
        {
            // TTS desteklenmeyen cihazda sessizce devam et
        }
    }

    [RelayCommand]
    private async Task SelectOptionAsync(ChoiceOptionItem? selected)
    {
        if (selected is null || !IsOptionsEnabled || CurrentCard is null || _state is null)
            return;

        IsOptionsEnabled = false;
        StopQuestionTimer();
        bool isCorrect = selected.IsCorrect;

        if (isCorrect)
        {
            selected.BackgroundColor = "#22C55E";
            selected.BorderColor = "#15803D";
            selected.TextColor = "#FFFFFF";

            FeedbackColor = "#15803D";
            FeedbackMessage = "Harika! Doğru Cevap (+10 Puan) 🎉";
            HasFeedback = true;

            try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(75)); } catch { }
        }
        else
        {
            selected.BackgroundColor = "#EF4444";
            selected.BorderColor = "#B91C1C";
            selected.TextColor = "#FFFFFF";

            var correctOpt = Options.FirstOrDefault(o => o.IsCorrect);
            if (correctOpt is not null)
            {
                correctOpt.BackgroundColor = "#22C55E";
                correctOpt.BorderColor = "#15803D";
                correctOpt.TextColor = "#FFFFFF";
            }

            FeedbackColor = "#DC2626";
            FeedbackMessage = $"Yanlış! Doğrusu: {CurrentCard.Turkish}";
            HasFeedback = true;

            RequestCardShake?.Invoke();
        }

        var syncRes = await _gameEngineService.ProcessAnswerAsync(
            _state,
            CurrentCard.Id,
            isCorrect,
            hintCount: 0,
            pointsEarned: isCorrect ? 10 : 0);

        if (!syncRes.SyncedOnline && !string.IsNullOrWhiteSpace(syncRes.WarningMessage))
        {
            OfflineBannerText = syncRes.WarningMessage;
            IsOfflineBannerVisible = true;
        }
        else
        {
            IsOfflineBannerVisible = false;
        }

        SyncCounters();

        await Task.Delay(isCorrect ? 900 : 1500);
        LoadNextCardFromQueue();
    }

    [RelayCommand]
    private async Task StartNewGameAsync()
    {
        if (Shell.Current is null) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Yeni Oyun",
            "Çoktan seçmeli oyun ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Toplam puanınız korunur). Devam edilsin mi?",
            "Evet, Yeni Oyun",
            "İptal");

        if (!confirm) return;

        await InitializeAsync(forceNewGame: true);
    }

    [RelayCommand]
    private async Task GoBackToMenuAsync()
    {
        StopQuestionTimer();
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync("//MainMenuPage");
    }
}
