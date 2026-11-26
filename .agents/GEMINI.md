# EnglishWords Projesi Kuralları ve Kalıcı Hafıza

Bu dosya, `c:\Projeler\SebnemCalisma\EnglishWords` projesinin mimarisini, kurallarını ve dağıtım yapısını kalıcı olarak saklar.

## 1. Klasör Yapısı ve Dağıtım
- **`mobil/` (`c:\Projeler\SebnemCalisma\EnglishWords\mobil`):**
  - .NET 9.0 MAUI Android (`net9.0-android`) uygulaması (`global.json` -> `9.0.321`).
  - `<ApplicationId>com.englishwords</ApplicationId>` (`sebnem` kelimesi yer almaz).
  - İmzalı APK çıktısı: `mobil/bin/Debug/net9.0-android/com.englishwords-Signed.apk`.
- **`www/` (`c:\Projeler\SebnemCalisma\EnglishWords\www`):**
  - Vercel statik web uygulaması (`index.html`, `css/styles.css`, `js/app.js`, `cards/card_01..40.png`, `data/cards.json`, `vercel.json`).
  - Vercel üzerinde `Root Directory: www` seçilerek çalışır. Statik dağıtım hatası (`STATIC_BUILD_NO_OUT_DIR`) olmaması için `www` içinde `package.json` bulundurulmaz ve `vercel.json` içinde `"outputDirectory": "."` kullanılır.
- **GitHub Reposu:** `https://github.com/KCanakli/EnglishWords.git` (`main` branch).

## 2. Supabase Ortak Veritabanı
- **URL:** `https://ofhvpucudqdfhawijggl.supabase.co`
- **Publishable Anon Key:** `sb_publishable_1xLl1t1ZGfLzQSd-ukU3qA_YNhPaCHD`
- **Tablolar (`mobil/supabase_schema.sql`):**
  - `public.users`: `id`, `first_name`, `last_name`, `gender`, `nickname`, `total_answered`, `correct_count`, `wrong_count`, `total_score`, `created_at`
  - `public.answer_logs`: `id`, `user_id`, `card_id`, `game_mode`, `is_correct`, `hint_count`, `points_earned`, `answered_at`

## 3. Oyun Kuralları (Mobil ve Web Birebir Senkron)
1. **Çoktan Seçmeli Modu:** Her soru için **30 saniye** süre, İngilizce sesli okuma, 4 Türkçe şık, doğru cevap **+10 puan**.
2. **Harf Tahmin (Hangman) Modu:** Her soru için **90 saniye** süre, **6 Kalp (`❤️`)**, A-Z klavye, klavyeyi kilitlemeyen **4 saniyelik sınırsız İpucu bandı**, `Math.Max(1, 10 - hintCount)` dinamik puanlama.
3. **8 / 4 Tekrar Kuyruğu:**
   - Doğru cevap: Kart **8 soru sonrasına** (oturum başına en fazla 1 kez) eklenir.
   - Yanlış cevap veya süre bitimi: **0 puan**, kart **4 soru sonrasına** (kalan < 4 ise en sona) eklenir.
4. **Liderlik Tablosu:** Yalnızca `nickname`, doğru/yanlış sayıları ve `total_score` görünür; ilk 3 sıraya `🥇, 🥈, 🥉` verilir ve kullanıcının kendi sırası `Sıralamanız: X / Y` olarak vurgulanır.
