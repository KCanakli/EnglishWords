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

## 3. Oyun Kuralları (Mobil ve Web Birebir Senkron — 5-Level & Şampiyonluk Mimarisi)
1. **Çoktan Seçmeli Modu:** Her soru için **30 saniye** süre, İngilizce sesli okuma, 4 Türkçe şık, doğru cevap **+10 puan**.
2. **Harf Tahmin (Hangman) Modu:** Her soru için **90 saniye** süre, **6 Kalp (`❤️`)**, A-Z klavye, klavyeyi kilitlemeyen **4 saniyelik sınırsız İpucu bandı**, `Math.Max(1, 10 - hintCount)` dinamik puanlama.
3. **5-Level İlerleme ve Ağırlıklı Soru Kuyruğu:**
   - 40 soru 10'ar adetlik 4 havuza bölünür: Level 1 (`1..10`), Level 2 (`11..20`), Level 3 (`21..30`), Level 4 (`31..40`).
   - **Level 1 (10 Soru):** İlk 10 soru sorulur. Tüm sorulara doğru cevap verilene kadar 2. Level'a geçilmez (yanlış yapılan soru Level 1 kuyruğunun sonuna tekrar eklenir).
   - **Level 2 (20 Soru — Hatasız):** Level 2 (10 soru) + Level 1 (10 soru) birlikte **`2 soru Level 2'den + 2 soru Level 1'den`** örüntüsüyle sorulur. 20 sorunun tamamı arka arkaya doğru cevaplanmalıdır; her yanlışta Level 2 en baştan (`0/20`) başlar.
   - **Level 3 (30 Soru — Hatasız):** Level 3 (10) + Level 2 (10) + Level 1 (10) soruları **`2 soru L3 + 2 soru L2 + 1 soru L1`** ağırlıklı örüntüsüyle (toplam 30 soru) sorulur. Arka arkaya doğru cevaplanmalıdır; her yanlışta Level 3 en baştan (`0/30`) başlar.
   - **Level 4 (40 Soru — Hatasız):** Level 4 (10) + Level 3 (10) + Level 2 (10) + Level 1 (10) soruları **`2 soru L4 + 2 soru L3 + 1 soru L2 + 1 soru L1`** ağırlıklı örüntüsüyle (toplam 40 soru) sorulur. Arka arkaya doğru cevaplanmalıdır; her yanlışta Level 4 en baştan (`0/40`) başlar.
   - **Level 5 — 🌟 Süper Level (40 Karışık Soru):** 40 sorunun tamamı tamamen karışık olarak sorulur.
4. **Şampiyonluk Sıralaması (Liderlik Tablosu):**
   - Her sorunun çözüm süresi (saniye) kronometreyle ölçülür ve Supabase `answer_logs` üzerinde kaydedilir.
   - Sıralama: **En kısa zamanda en çok doğru soru çözen (`CorrectCount DESC`, `ElapsedSeconds ASC`)** öğrenci **Şampiyon (`🥇`)** olur. Listede sadece `nickname`, ulaştığı Level rozeti, doğru/yanlış sayısı, çözüm süresi (`⏱️ dk:sn`) ve puan görünür.
