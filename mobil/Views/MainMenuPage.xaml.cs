using EnglishWords.Services;
using EnglishWords.ViewModels;

namespace EnglishWords.Views;

public partial class MainMenuPage : ContentPage
{
    private readonly MainMenuViewModel _viewModel;
    private readonly SupabaseService _supabaseService;

    public MainMenuPage(MainMenuViewModel viewModel, SupabaseService supabaseService)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _supabaseService = supabaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // İlk açılışta kayıtlı UserId yoksa Kayıt Ekranına yönlendir
        if (!_supabaseService.HasRegisteredUser)
        {
            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync($"//{nameof(RegisterProfilePage)}");
            }
            return;
        }

        await _viewModel.RefreshDashboardAsync();
    }
}
