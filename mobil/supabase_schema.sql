-- Supabase SQL Editor üzerinde çalıştırılacak tablo şeması (Faz 2, 3 ve 4)

CREATE EXTENSION IF NOT EXISTS "pgcrypto";

-- 1. Kullanıcılar ve İstatistikler Tablosu
CREATE TABLE IF NOT EXISTS public.users (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    first_name TEXT NOT NULL,
    last_name TEXT NOT NULL,
    gender TEXT NOT NULL,
    nickname TEXT NOT NULL,
    total_answered INTEGER NOT NULL DEFAULT 0,
    correct_count INTEGER NOT NULL DEFAULT 0,
    wrong_count INTEGER NOT NULL DEFAULT 0,
    total_score INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- 2. Cevap Logları Tablosu
CREATE TABLE IF NOT EXISTS public.answer_logs (
    id BIGSERIAL PRIMARY KEY,
    user_id UUID NOT NULL REFERENCES public.users(id) ON DELETE CASCADE,
    card_id INTEGER NOT NULL,
    game_mode TEXT NOT NULL,
    is_correct BOOLEAN NOT NULL,
    hint_count INTEGER NOT NULL DEFAULT 0,
    points_earned INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Anonim erişim (Eğitim oyunu için RLS politikaları)
ALTER TABLE public.users ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.answer_logs ENABLE ROW LEVEL SECURITY;

CREATE POLICY "Allow anonymous read users" ON public.users FOR SELECT USING (true);
CREATE POLICY "Allow anonymous insert users" ON public.users FOR INSERT WITH CHECK (true);
CREATE POLICY "Allow anonymous update users" ON public.users FOR UPDATE USING (true);

CREATE POLICY "Allow anonymous read answer_logs" ON public.answer_logs FOR SELECT USING (true);
CREATE POLICY "Allow anonymous insert answer_logs" ON public.answer_logs FOR INSERT WITH CHECK (true);
