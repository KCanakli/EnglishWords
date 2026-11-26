using EnglishWords.Models;
using Postgrest;

namespace EnglishWords.Services;

public class SupabaseService
{
    private const string PrefUserId = "UserId";
    private const string PrefFirstName = "FirstName";
    private const string PrefLastName = "LastName";
    private const string PrefGender = "Gender";
    private const string PrefNickname = "Nickname";
    private const string PrefTotalAnswered = "TotalAnswered";
    private const string PrefCorrectCount = "CorrectCount";
    private const string PrefWrongCount = "WrongCount";
    private const string PrefTotalScore = "TotalScore";

    private Supabase.Client? _client;
    private bool _isInitialized;

    public bool HasRegisteredUser =>
        !string.IsNullOrWhiteSpace(Preferences.Default.Get(PrefUserId, string.Empty));

    public string CurrentUserId =>
        Preferences.Default.Get(PrefUserId, string.Empty);

    public UserProfile GetLocalUserProfile()
    {
        return new UserProfile
        {
            Id = Preferences.Default.Get(PrefUserId, string.Empty),
            FirstName = Preferences.Default.Get(PrefFirstName, string.Empty),
            LastName = Preferences.Default.Get(PrefLastName, string.Empty),
            Gender = Preferences.Default.Get(PrefGender, "Kız"),
            Nickname = Preferences.Default.Get(PrefNickname, string.Empty),
            TotalAnswered = Preferences.Default.Get(PrefTotalAnswered, 0),
            CorrectCount = Preferences.Default.Get(PrefCorrectCount, 0),
            WrongCount = Preferences.Default.Get(PrefWrongCount, 0),
            TotalScore = Preferences.Default.Get(PrefTotalScore, 0)
        };
    }

    private void SaveLocalUserProfile(UserProfile profile)
    {
        Preferences.Default.Set(PrefUserId, profile.Id);
        Preferences.Default.Set(PrefFirstName, profile.FirstName);
        Preferences.Default.Set(PrefLastName, profile.LastName);
        Preferences.Default.Set(PrefGender, profile.Gender);
        Preferences.Default.Set(PrefNickname, profile.Nickname);
        Preferences.Default.Set(PrefTotalAnswered, profile.TotalAnswered);
        Preferences.Default.Set(PrefCorrectCount, profile.CorrectCount);
        Preferences.Default.Set(PrefWrongCount, profile.WrongCount);
        Preferences.Default.Set(PrefTotalScore, profile.TotalScore);
    }

    private async Task<Supabase.Client?> GetClientAsync()
    {
        if (!AppConfig.IsSupabaseConfigured)
            return null;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            return null;

        if (_client is not null && _isInitialized)
            return _client;

        try
        {
            var options = new Supabase.SupabaseOptions
            {
                AutoConnectRealtime = false
            };
            _client = new Supabase.Client(AppConfig.SupabaseUrl, AppConfig.SupabaseAnonKey, options);
            await _client.InitializeAsync();
            _isInitialized = true;
            return _client;
        }
        catch
        {
            return null;
        }
    }

    public async Task<(bool Success, bool IsOfflineWarning, string Message)> RegisterOrUpdateUserAsync(
        string firstName,
        string lastName,
        string gender,
        string nickname)
    {
        var profile = GetLocalUserProfile();
        bool isNewUser = string.IsNullOrWhiteSpace(profile.Id);
        if (isNewUser)
        {
            profile.Id = Guid.NewGuid().ToString();
        }

        profile.FirstName = firstName.Trim();
        profile.LastName = lastName.Trim();
        profile.Gender = gender.Trim();
        profile.Nickname = nickname.Trim();

        // Önce yerel cihaz hafızasına kaydet
        SaveLocalUserProfile(profile);

        var client = await GetClientAsync();
        if (client is null)
        {
            return (true, true, "İnternet veya sunucu bağlantısı kurulamadı. Bilgileriniz cihaza kaydedildi; yerel oyuna devam edebilirsiniz.");
        }

        try
        {
            if (isNewUser)
            {
                var response = await client.From<UserProfile>().Insert(profile);
                var inserted = response.Models.FirstOrDefault();
                if (inserted is not null && !string.IsNullOrWhiteSpace(inserted.Id))
                {
                    profile.Id = inserted.Id;
                    SaveLocalUserProfile(profile);
                }
            }
            else
            {
                await client.From<UserProfile>()
                    .Where(u => u.Id == profile.Id)
                    .Set(u => u.FirstName, profile.FirstName)
                    .Set(u => u.LastName, profile.LastName)
                    .Set(u => u.Gender, profile.Gender)
                    .Set(u => u.Nickname, profile.Nickname)
                    .Update();
            }

            return (true, false, "Profil bilgileriniz başarıyla kaydedildi.");
        }
        catch
        {
            return (true, true, "Sunucuya ulaşılamadı ancak profiliniz cihaza kaydedildi. Oyuna devam edebilirsiniz.");
        }
    }

    public async Task<(bool SyncedOnline, string? WarningMessage)> LogAnswerAndUpdateScoreAsync(
        int cardId,
        string gameMode,
        bool isCorrect,
        int hintCount,
        int pointsEarned)
    {
        var profile = GetLocalUserProfile();
        if (string.IsNullOrWhiteSpace(profile.Id))
        {
            profile.Id = Guid.NewGuid().ToString();
        }

        int earned = isCorrect ? Math.Max(0, pointsEarned) : 0;
        profile.TotalAnswered += 1;
        if (isCorrect)
            profile.CorrectCount += 1;
        else
            profile.WrongCount += 1;
        profile.TotalScore += earned;

        SaveLocalUserProfile(profile);

        var client = await GetClientAsync();
        if (client is null)
        {
            return (false, "Çevrimdışı mod: Puanınız cihaza kaydedildi.");
        }

        try
        {
            var log = new AnswerLog
            {
                UserId = profile.Id,
                CardId = cardId,
                GameMode = gameMode,
                IsCorrect = isCorrect,
                HintCount = hintCount,
                PointsEarned = earned,
                CreatedAt = DateTime.UtcNow
            };

            await client.From<AnswerLog>().Insert(log);

            await client.From<UserProfile>()
                .Where(u => u.Id == profile.Id)
                .Set(u => u.TotalAnswered, profile.TotalAnswered)
                .Set(u => u.CorrectCount, profile.CorrectCount)
                .Set(u => u.WrongCount, profile.WrongCount)
                .Set(u => u.TotalScore, profile.TotalScore)
                .Update();

            return (true, null);
        }
        catch
        {
            return (false, "Sunucu bağlantısı kesildi, yerel puanınız korundu.");
        }
    }

    public async Task<(List<LeaderboardEntry> Entries, int UserRank, int TotalUsers, bool IsOffline)> GetLeaderboardAsync()
    {
        var localUser = GetLocalUserProfile();
        var client = await GetClientAsync();

        List<UserProfile> users = new();
        bool isOffline = false;

        if (client is not null)
        {
            try
            {
                var response = await client.From<UserProfile>()
                    .Order(u => u.TotalScore, Constants.Ordering.Descending)
                    .Get();
                users = response.Models;
            }
            catch
            {
                isOffline = true;
            }
        }
        else
        {
            isOffline = true;
        }

        // Yerel kullanıcı listede yoksa veya çevrimdışıysa listeye dahil et
        if (!string.IsNullOrWhiteSpace(localUser.Id))
        {
            var existing = users.FirstOrDefault(u => u.Id == localUser.Id);
            if (existing is null)
            {
                users.Add(localUser);
            }
            else if (localUser.TotalScore > existing.TotalScore)
            {
                existing.TotalScore = localUser.TotalScore;
                existing.CorrectCount = localUser.CorrectCount;
                existing.WrongCount = localUser.WrongCount;
                existing.Nickname = localUser.Nickname;
            }
        }

        var sorted = users
            .OrderByDescending(u => u.TotalScore)
            .ThenByDescending(u => u.CorrectCount)
            .ThenBy(u => u.Nickname)
            .ToList();

        var entries = new List<LeaderboardEntry>(sorted.Count);
        int userRank = 0;

        for (int i = 0; i < sorted.Count; i++)
        {
            var u = sorted[i];
            int rank = i + 1;
            bool isCurrent = !string.IsNullOrWhiteSpace(localUser.Id) && u.Id == localUser.Id;
            if (isCurrent)
                userRank = rank;

            entries.Add(new LeaderboardEntry
            {
                Rank = rank,
                UserId = u.Id,
                Nickname = string.IsNullOrWhiteSpace(u.Nickname) ? "Öğrenci" : u.Nickname,
                CorrectCount = u.CorrectCount,
                WrongCount = u.WrongCount,
                TotalScore = u.TotalScore,
                IsCurrentUser = isCurrent
            });
        }

        return (entries, userRank, entries.Count, isOffline);
    }
}
