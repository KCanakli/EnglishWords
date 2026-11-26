namespace EnglishWords.Models;

public class CardItem
{
    public int Id { get; set; }
    public string English { get; set; } = string.Empty;
    public string Turkish { get; set; } = string.Empty;
    public string ImageFile { get; set; } = string.Empty;
}
