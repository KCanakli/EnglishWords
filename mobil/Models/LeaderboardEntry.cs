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
    public intElapsedInfo ElapsedInfo { get; set; } = new();
    public int ElapsedSeconds { get; set; }
    public int ReachedLevel { get; set; } = 1;

    public string TimeDisplay
    {
        get
        {
            if (ElapsedSeconds <= 0)
                return "⏱️ --:--";
            int mins = ElapsedSeconds / 60;
            int secs = ElapsedSeconds % 60;
            return $"⏱️ {mins:D2}:{secs:D2}";
        }
    }

    public string LevelBadgeDisplay => ReachedLevel >= 5 ? "🌟 Süper Level" : $"Lv.{ReachedLevel}";

    public bool IsCurrentUser { get; set; }
    public string RowBackgroundColor => IsCurrentUser ? "#FEF08A" : "#FFFFFF";
    public string RowBorderColor => IsCurrentUser ? "#F59E0B" : "#E2E8F0";
}

public class intElapsedInfo { }
