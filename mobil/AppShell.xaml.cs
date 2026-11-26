using EnglishWords.Views;

namespace EnglishWords;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(nameof(RegisterProfilePage), typeof(RegisterProfilePage));
        Routing.RegisterRoute(nameof(MultipleChoicePage), typeof(MultipleChoicePage));
        Routing.RegisterRoute(nameof(HangmanPage), typeof(HangmanPage));
        Routing.RegisterRoute(nameof(LeaderboardPage), typeof(LeaderboardPage));
    }
}
