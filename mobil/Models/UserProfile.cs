using Postgrest.Attributes;
using Postgrest.Models;

namespace EnglishWords.Models;

[Table("users")]
public class UserProfile : BaseModel
{
    [PrimaryKey("id", false)]
    public string Id { get; set; } = string.Empty;

    [Column("first_name")]
    public string FirstName { get; set; } = string.Empty;

    [Column("last_name")]
    public string LastName { get; set; } = string.Empty;

    [Column("gender")]
    public string Gender { get; set; } = string.Empty;

    [Column("nickname")]
    public string Nickname { get; set; } = string.Empty;

    [Column("total_answered")]
    public int TotalAnswered { get; set; }

    [Column("correct_count")]
    public int CorrectCount { get; set; }

    [Column("wrong_count")]
    public int WrongCount { get; set; }

    [Column("total_score")]
    public int TotalScore { get; set; }
}
