using EnglishWords.Views;

namespace EnglishWords;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // RegisterProfilePage ve MainMenuPage AppShell.xaml içinde ShellContent olarak zaten tanımlıdır.
        // Aynı route adını tekrar Routing.RegisterRoute ile kaydetmek Android'de açılışta ArgumentException fırlatır!
        Routing.RegisterRoute(nameof(MultipleChoicePage), typeof(MultipleChoicePage));
        Routing.RegisterRoute(nameof(HangmanPage), typeof(HangmanPage));
        Routing.RegisterRoute(nameof(LeaderboardPage), typeof(LeaderboardPage));
    }
}
