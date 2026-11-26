using EnglishWords.ViewModels;

namespace EnglishWords.Views;

public partial class MultipleChoicePage : ContentPage
{
    private readonly MultipleChoiceViewModel _viewModel;

    public MultipleChoicePage(MultipleChoiceViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _viewModel.RequestCardShake += OnRequestCardShake;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.InitializeAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopQuestionTimer();
    }

    private async void OnRequestCardShake()
    {
        if (QuestionCardBorder is null) return;
        try
        {
            await QuestionCardBorder.TranslateTo(-14, 0, 50, Easing.Linear);
            await QuestionCardBorder.TranslateTo(14, 0, 50, Easing.Linear);
            await QuestionCardBorder.TranslateTo(-10, 0, 45, Easing.Linear);
            await QuestionCardBorder.TranslateTo(10, 0, 45, Easing.Linear);
            await QuestionCardBorder.TranslateTo(0, 0, 40, Easing.Linear);
        }
        catch
        {
            QuestionCardBorder.TranslationX = 0;
        }
    }
}
