using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishWords.Services;

namespace EnglishWords.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    private readonly SupabaseService _supabaseService;

    public List<string> GenderOptions { get; } = new()
    {
        "Kız",
        "Erkek",
        "Belirtmek İstemiyorum"
    };

    [ObservableProperty]
    private string _firstName = string.Empty;

    [ObservableProperty]
    private string _lastName = string.Empty;

    [ObservableProperty]
    private string _selectedGender = "Kız";

    [ObservableProperty]
    private string _nickname = string.Empty;

    [ObservableProperty]
    private string _pageTitle = "Öğrenci Kaydı";

    [ObservableProperty]
    private string _subtitleText = "Oyuna başlamak için bilgilerini gir ve rumuzunu seç!";

    [ObservableProperty]
    private bool _isEditMode;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public ProfileViewModel(SupabaseService supabaseService)
    {
        _supabaseService = supabaseService;
    }

    public void LoadCurrentProfile()
    {
        var profile = _supabaseService.GetLocalUserProfile();
        IsEditMode = !string.IsNullOrWhiteSpace(profile.Id);

        if (IsEditMode)
        {
            PageTitle = "Profilimi Düzenle";
            SubtitleText = "Bilgilerini ve rumuzunu istediğin zaman güncelleyebilirsin.";
            FirstName = profile.FirstName;
            LastName = profile.LastName;
            SelectedGender = string.IsNullOrWhiteSpace(profile.Gender) ? "Kız" : profile.Gender;
            Nickname = profile.Nickname;
        }
        else
        {
            PageTitle = "Hoş Geldin! 🎉";
            SubtitleText = "Oyuna başlamak için profilini oluştur.";
            SelectedGender = "Kız";
        }
        StatusMessage = string.Empty;
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (IsBusy) return;

        if (string.IsNullOrWhiteSpace(FirstName) ||
            string.IsNullOrWhiteSpace(LastName) ||
            string.IsNullOrWhiteSpace(Nickname) ||
            string.IsNullOrWhiteSpace(SelectedGender))
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.DisplayAlert("Eksik Bilgi", "Lütfen Ad, Soyad, Cinsiyet ve Rumuz alanlarının tamamını doldurun.", "Tamam");
            }
            return;
        }

        try
        {
            IsBusy = true;
            var result = await _supabaseService.RegisterOrUpdateUserAsync(FirstName, LastName, SelectedGender, Nickname);

            if (result.IsOfflineWarning && Shell.Current is not null)
            {
                await Shell.Current.DisplayAlert("Bilgi", result.Message, "Devam Et");
            }

            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync("//MainMenuPage");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (IsEditMode && Shell.Current is not null)
        {
            await Shell.Current.GoToAsync("//MainMenuPage");
        }
    }
}
