using EnglishWords.Services;
using EnglishWords.ViewModels;
using EnglishWords.Views;
using Microsoft.Extensions.Logging;

namespace EnglishWords;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>();

        // Services (Singleton)
        builder.Services.AddSingleton<CardRepository>();
        builder.Services.AddSingleton<SupabaseService>();
        builder.Services.AddSingleton<GameEngineService>();

        // ViewModels
        builder.Services.AddTransient<ProfileViewModel>();
        builder.Services.AddTransient<MainMenuViewModel>();
        builder.Services.AddTransient<MultipleChoiceViewModel>();
        builder.Services.AddTransient<HangmanViewModel>();
        builder.Services.AddTransient<LeaderboardViewModel>();

        // Pages
        builder.Services.AddTransient<RegisterProfilePage>();
        builder.Services.AddTransient<MainMenuPage>();
        builder.Services.AddTransient<MultipleChoicePage>();
        builder.Services.AddTransient<HangmanPage>();
        builder.Services.AddTransient<LeaderboardPage>();

        return builder.Build();
    }
}
