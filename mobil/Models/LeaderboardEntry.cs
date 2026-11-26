namespace EnglishWords.Models;

public class LeaderboardEntry
{
    public int Rank { get; set; }
    public string RankDisplay => Rank switch
    {
        1 => "🥇",
        2 => "🥈",
        3 => "🥉",
        _ => $"#{Rank}"
    };
    public string UserId { get; set; } = string.Empty;
    public string Nickname { get; set; } = string.Empty;
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int TotalScore { get; set; }
    public bool IsCurrentUser { get; set; }
    public string RowBackgroundColor => IsCurrentUser ? "#FEF08A" : "#FFFFFF";
    public string RowBorderColor => IsCurrentUser ? "#F59E0B" : "#E2E8F0";
}
