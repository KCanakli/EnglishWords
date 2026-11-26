using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishWords.Models;
using EnglishWords.Services;

namespace EnglishWords.ViewModels;

public partial class LeaderboardViewModel : ObservableObject
{
    private readonly SupabaseService _supabaseService;

    public ObservableCollection<LeaderboardEntry> Entries { get; } = new();

    [ObservableProperty]
    private string _userRankText = "Sıralamanız: - / -";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isOfflineNoticeVisible;

    [ObservableProperty]
    private string _offlineNoticeText = string.Empty;

    public LeaderboardViewModel(SupabaseService supabaseService)
    {
        _supabaseService = supabaseService;
    }

    [RelayCommand]
    public async Task LoadLeaderboardAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            var (entries, userRank, totalUsers, isOffline) = await _supabaseService.GetLeaderboardAsync();

            Entries.Clear();
            foreach (var item in entries)
            {
                Entries.Add(item);
            }

            UserRankText = userRank > 0
                ? $"Sıralamanız: {userRank} / {totalUsers}"
                : $"Toplam Öğrenci: {totalUsers}";

            IsOfflineNoticeVisible = isOffline;
            OfflineNoticeText = isOffline
                ? "Çevrimdışı görünüm: Sunucu bağlantısı kurulamadı, cihazınızdaki yerel puanınız gösteriliyor."
                : string.Empty;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (Shell.Current is not null)
            await Shell.Current.GoToAsync("//MainMenuPage");
    }
}
