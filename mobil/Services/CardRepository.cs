using System.Text.Json;
using EnglishWords.Models;

namespace EnglishWords.Services;

public class CardRepository
{
    private List<CardItem>? _cachedCards;

    public async Task<IReadOnlyList<CardItem>> GetCardsAsync()
    {
        if (_cachedCards is not null && _cachedCards.Count > 0)
            return _cachedCards;

        using var stream = await FileSystem.OpenAppPackageFileAsync("cards.json");
        using var reader = new StreamReader(stream);
        var json = await reader.ReadToEndAsync();

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        _cachedCards = JsonSerializer.Deserialize<List<CardItem>>(json, options) ?? new List<CardItem>();
        return _cachedCards;
    }

    public async Task<CardItem?> GetCardByIdAsync(int id)
    {
        var cards = await GetCardsAsync();
        return cards.FirstOrDefault(c => c.Id == id);
    }
}
