namespace EnglishWords.Models;

public class GameState
{
    public string GameMode { get; set; } = string.Empty;
    public List<int> Queue { get; set; } = new();
    public List<int> SolvedCardIds { get; set; } = new();
    public List<int> RepeatedOnceCardIds { get; set; } = new();
    public int SessionScore { get; set; }
    public int SessionCorrectCount { get; set; }
    public int SessionWrongCount { get; set; }
    public int CurrentStreak { get; set; }
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
}
