using EnglishWords.ViewModels;

namespace EnglishWords.Views;

public partial class RegisterProfilePage : ContentPage
{
    private readonly ProfileViewModel _viewModel;

    public RegisterProfilePage(ProfileViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.LoadCurrentProfile();
    }
}
