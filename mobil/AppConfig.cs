namespace EnglishWords;

/// <summary>
/// Supabase bağlantı ayarlarını merkezi olarak tutan yapılandırma sınıfı.
/// </summary>
public static class AppConfig
{
    public const string SupabaseUrl = "https://ofhvpucudqdfhawijggl.supabase.co";
    public const string SupabaseAnonKey = "sb_publishable_1xLl1t1ZGfLzQSd-ukU3qA_YNhPaCHD";

    public static bool IsSupabaseConfigured =>
        !string.IsNullOrWhiteSpace(SupabaseUrl) &&
        !SupabaseUrl.Contains("YOUR_PROJECT_ID", StringComparison.OrdinalIgnoreCase) &&
        !string.IsNullOrWhiteSpace(SupabaseAnonKey) &&
        !SupabaseAnonKey.Contains("YOUR_SUPABASE_ANON_KEY", StringComparison.OrdinalIgnoreCase);
}
