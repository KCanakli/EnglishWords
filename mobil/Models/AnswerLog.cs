using Postgrest.Attributes;
using Postgrest.Models;

namespace EnglishWords.Models;

[Table("answer_logs")]
public class AnswerLog : BaseModel
{
    [PrimaryKey("id", false)]
    public long Id { get; set; }

    [Column("user_id")]
    public string UserId { get; set; } = string.Empty;

    [Column("card_id")]
    public int CardId { get; set; }

    [Column("game_mode")]
    public string GameMode { get; set; } = string.Empty;

    [Column("is_correct")]
    public bool IsCorrect { get; set; }

    [Column("hint_count")]
    public int HintCount { get; set; }

    [Column("points_earned")]
    public int PointsEarned { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
