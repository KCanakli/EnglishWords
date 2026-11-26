using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishWords.Services;

namespace EnglishWords.ViewModels;

public partial class MainMenuViewModel : ObservableObject
{
    private readonly SupabaseService _supabaseService;
    private readonly GameEngineService _gameEngineService;

    [ObservableProperty]
    private string _nickname = "Öğrenci";

    [ObservableProperty]
    private string _fullName = string.Empty;

    [ObservableProperty]
    private int _totalScore;

    [ObservableProperty]
    private int _totalAnswered;

    [ObservableProperty]
    private int _correctCount;

    [ObservableProperty]
    private int _wrongCount;

    [ObservableProperty]
    private string _multipleChoiceStatusText = "40 Kart • Hemen Başla";

    [ObservableProperty]
    private string _hangmanStatusText = "40 Kart • Hemen Başla";

    public MainMenuViewModel(SupabaseService supabaseService, GameEngineService gameEngineService)
    {
        _supabaseService = supabaseService;
        _gameEngineService = gameEngineService;
    }

    public async Task RefreshDashboardAsync()
    {
        var profile = _supabaseService.GetLocalUserProfile();
        Nickname = string.IsNullOrWhiteSpace(profile.Nickname) ? "Öğrenci" : profile.Nickname;
        FullName = $"{profile.FirstName} {profile.LastName}".Trim();
        TotalScore = profile.TotalScore;
        TotalAnswered = profile.TotalAnswered;
        CorrectCount = profile.CorrectCount;
        WrongCount = profile.WrongCount;

        var mcState = await _gameEngineService.LoadOrCreateSessionAsync(GameEngineService.ModeMultipleChoice);
        MultipleChoiceStatusText = mcState.SolvedCardIds.Count > 0
            ? $"Kaldığın Yerden Devam Et ({mcState.SolvedCardIds.Count}/40 Çözüldü • 🔥 {mcState.CurrentStreak} Seri)"
            : "40 Kart • Yeni Oturuma Başla";

        var hmState = await _gameEngineService.LoadOrCreateSessionAsync(GameEngineService.ModeHangman);
        HangmanStatusText = hmState.SolvedCardIds.Count > 0
            ? $"Kaldığın Yerden Devam Et ({hmState.SolvedCardIds.Count}/40 Çözüldü • 🔥 {hmState.CurrentStreak} Seri)"
            : "40 Kart • Yeni Oturuma Başla";
    }

    [RelayCommand]
    private async Task StartMultipleChoiceAsync()
    {
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync(nameof(Views.MultipleChoicePage));
    }

    [RelayCommand]
    private async Task StartHangmanAsync()
    {
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync(nameof(Views.HangmanPage));
    }

    [RelayCommand]
    private async Task StartNewGameAsync()
    {
        if (Shell.Current is null) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Yeni Oyun Başlat",
            "Mevcut oyun ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Toplam puanınız silinmez). Onaylıyor musunuz?",
            "Evet, Sıfırla",
            "İptal");

        if (!confirm) return;

        await _gameEngineService.ResetAllSessionsAsync();
        await RefreshDashboardAsync();
        await Shell.Current.DisplayAlert("Hazır! 🎮", "40 kart yeniden karıştırıldı. İstediğin oyun modunu seçerek başlayabilirsin!", "Tamam");
    }

    [RelayCommand]
    private async Task OpenLeaderboardAsync()
    {
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync(nameof(Views.LeaderboardPage));
    }

    [RelayCommand]
    private async Task OpenProfileAsync()
    {
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync(nameof(Views.RegisterProfilePage));
    }
}
