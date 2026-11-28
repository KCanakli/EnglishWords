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
    private string _multipleChoiceStatusText = "Level 1/5 • 10 Soru";

    [ObservableProperty]
    private string _hangmanStatusText = "Level 1/5 • 10 Soru";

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
        MultipleChoiceStatusText = mcState.IsAllLevelsCompleted
            ? $"🏆 5 Level Tamamlandı! ({mcState.LevelCorrectProgress}/40 Doğru)"
            : $"Aktif: {GameEngineService.GetLevelTitle(mcState.CurrentLevel)} • İlerleme: {mcState.LevelCorrectProgress}/{mcState.LevelTotalQuestions}";

        var hmState = await _gameEngineService.LoadOrCreateSessionAsync(GameEngineService.ModeHangman);
        HangmanStatusText = hmState.IsAllLevelsCompleted
            ? $"🏆 5 Level Tamamlandı! ({hmState.LevelCorrectProgress}/40 Doğru)"
            : $"Aktif: {GameEngineService.GetLevelTitle(hmState.CurrentLevel)} • İlerleme: {hmState.LevelCorrectProgress}/{hmState.LevelTotalQuestions}";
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
            "Mevcut Level ilerlemeniz sıfırlanacak ve Level 1'den yeniden başlayacak (Toplam puanınız silinmez). Onaylıyor musunuz?",
            "Evet, Level 1'den Başlat",
            "İptal");

        if (!confirm) return;

        await _gameEngineService.ResetAllSessionsAsync();
        await RefreshDashboardAsync();
        await Shell.Current.DisplayAlert("Hazır! 🎮", "Oyun Level 1'e sıfırlandı. İstediğin oyun modunu seçerek başlayabilirsin!", "Tamam");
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
            await Shell.Current.GoToAsync($"//{nameof(Views.RegisterProfilePage)}");
    }
}
