/**
 * EnglishWords - Vercel Web Uygulaması (5-Level & Şampiyonluk Mimarisi)
 * - Level 1 (10 Soru): Kart 1..10. Tüm sorular doğru cevaplanana kadar 2. level'a geçilmez (yanlış yapılan tekrar sorulur).
 * - Level 2 (20 Soru): 2 soru Level 2'den + 2 soru Level 1'den (10 L2 + 10 L1). Arka arkaya hatasız tamamlanmalı; yanlışta Level 2 en baştan başlar!
 * - Level 3 (30 Soru): 2 soru Level 3'ten + 2 soru Level 2'den + 1 soru Level 1'den (10 L3 + 10 L2 + 10 L1). Arka arkaya hatasız tamamlanmalı; yanlışta Level 3 en baştan başlar!
 * - Level 4 (40 Soru): 2 soru Level 4'ten + 2 soru Level 3'ten + 1 soru Level 2'den + 1 soru Level 1'den (10 L4 + 10 L3 + 10 L2 + 10 L1). Arka arkaya hatasız tamamlanmalı; yanlışta Level 4 en baştan başlar!
 * - Level 5 - Süper Level (40 Soru): 40 sorunun tamamı karışık sorulur.
 * - Şampiyon: En kısa zamanda en çok doğru soru çözen öğrenci olur.
 */

const APP_CONFIG = {
  supabaseUrl: "https://ofhvpucudqdfhawijggl.supabase.co",
  supabaseAnonKey: "sb_publishable_1xLl1t1ZGfLzQSd-ukU3qA_YNhPaCHD",
  mcTimeLimitSec: 30,
  hmTimeLimitSec: 90,
  hmMaxLives: 6
};

const STORAGE_KEYS = {
  userProfile: "ew_user_profile_v1",
  stateMc: "ew_game_state_mc_v2",
  stateHm: "ew_game_state_hm_v2"
};

let allCards = [];
let currentUser = null;

// Çoktan Seçmeli Oturum Değişkenleri
let mcState = null;
let mcCurrentCard = null;
let mcLocked = false;
let mcTimerId = null;
let mcRemainingSec = APP_CONFIG.mcTimeLimitSec;
let mcQuestionStartMs = 0;

// Harf Tahmin (Hangman) Oturum Değişkenleri
let hmState = null;
let hmCurrentCard = null;
let hmGuessedLetters = new Set();
let hmLives = APP_CONFIG.hmMaxLives;
let hmHintCount = 0;
let hmLocked = false;
let hmTimerId = null;
let hmRemainingSec = APP_CONFIG.hmTimeLimitSec;
let hmHintTimeoutId = null;
let hmQuestionStartMs = 0;

// ==================== BAŞLATMA ====================

document.addEventListener("DOMContentLoaded", async () => {
  bindEvents();
  await loadCardsCatalog();
  loadLocalUser();

  if (!currentUser || !currentUser.id) {
    showProfileView(false);
  } else {
    showMainMenuView();
  }
});

async function loadCardsCatalog() {
  try {
    const res = await fetch("/data/cards.json");
    allCards = await res.json();
  } catch (err) {
    console.error("cards.json yüklenemedi:", err);
    allCards = [];
  }
}

function bindEvents() {
  document.getElementById("btnSaveProfile").addEventListener("click", onSaveProfile);
  document.getElementById("btnCancelProfile").addEventListener("click", () => showMainMenuView());

  document.getElementById("btnStartMc").addEventListener("click", () => startMultipleChoice(false));
  document.getElementById("btnStartHm").addEventListener("click", () => startHangman(false));
  document.getElementById("btnOpenLeaderboard").addEventListener("click", () => showLeaderboardView());
  document.getElementById("btnOpenProfile").addEventListener("click", () => showProfileView(true));
  document.getElementById("btnResetAllSessions").addEventListener("click", onResetAllSessionsFromMenu);

  document.getElementById("btnMcBack").addEventListener("click", () => {
    stopMcTimer();
    showMainMenuView();
  });
  document.getElementById("btnMcNewGame").addEventListener("click", onConfirmNewMcGame);
  document.getElementById("btnMcRestartDone").addEventListener("click", () => startMultipleChoice(true));
  document.getElementById("btnMcSpeak").addEventListener("click", () => {
    if (mcCurrentCard) speakEnglishText(mcCurrentCard.English);
  });

  document.getElementById("btnHmBack").addEventListener("click", () => {
    stopHmTimer();
    clearHmHintBanner();
    showMainMenuView();
  });
  document.getElementById("btnHmNewGame").addEventListener("click", onConfirmNewHmGame);
  document.getElementById("btnHmRestartDone").addEventListener("click", () => startHangman(true));
  document.getElementById("btnHmHint").addEventListener("click", onShowHangmanHint);
  document.getElementById("btnHmSpeak").addEventListener("click", () => {
    if (hmCurrentCard) speakEnglishText(hmCurrentCard.English);
  });

  document.getElementById("btnLbBack").addEventListener("click", () => showMainMenuView());
  document.getElementById("btnLbRefresh").addEventListener("click", () => loadLeaderboardData());

  document.addEventListener("keydown", (e) => {
    const hmSection = document.getElementById("view-hm");
    if (hmSection.classList.contains("hidden") || hmLocked || !hmCurrentCard) return;
    const key = e.key ? e.key.toUpperCase() : "";
    if (/^[A-Z]$/.test(key)) {
      const btn = document.querySelector(`.key-btn[data-letter="${key}"]`);
      if (btn && !btn.disabled) {
        btn.click();
      }
    }
  });
}

// ==================== SUPABASE REST İSTEMCİSİ ====================

function supabaseHeaders(preferReturn = false) {
  const headers = {
    "apikey": APP_CONFIG.supabaseAnonKey,
    "Authorization": `Bearer ${APP_CONFIG.supabaseAnonKey}`,
    "Content-Type": "application/json"
  };
  if (preferReturn) {
    headers["Prefer"] = "return=representation";
  }
  return headers;
}

async function supabaseRegisterOrUpdateUser(profileData) {
  const url = `${APP_CONFIG.supabaseUrl}/rest/v1/users`;
  if (!profileData.id) {
    const payload = {
      first_name: profileData.firstName,
      last_name: profileData.lastName,
      gender: profileData.gender,
      nickname: profileData.nickname,
      total_answered: profileData.totalAnswered || 0,
      correct_count: profileData.correctCount || 0,
      wrong_count: profileData.wrongCount || 0,
      total_score: profileData.totalScore || 0
    };
    const res = await fetch(url, {
      method: "POST",
      headers: supabaseHeaders(true),
      body: JSON.stringify(payload)
    });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    const rows = await res.json();
    if (rows && rows.length > 0) {
      profileData.id = rows[0].id;
    }
  } else {
    const patchUrl = `${url}?id=eq.${encodeURIComponent(profileData.id)}`;
    const res = await fetch(patchUrl, {
      method: "PATCH",
      headers: supabaseHeaders(true),
      body: JSON.stringify({
        first_name: profileData.firstName,
        last_name: profileData.lastName,
        gender: profileData.gender,
        nickname: profileData.nickname
      })
    });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
  }
  return profileData;
}

async function supabaseRecordAnswerAndScore(cardId, gameMode, isCorrect, hintCount, pointsEarned, elapsedSec, currentLevel) {
  if (!currentUser) return { synced: false };

  const clampedSec = Math.max(1, Math.min(300, elapsedSec || 5));
  currentUser.totalAnswered = (currentUser.totalAnswered || 0) + 1;
  if (isCorrect) {
    currentUser.correctCount = (currentUser.correctCount || 0) + 1;
  } else {
    currentUser.wrongCount = (currentUser.wrongCount || 0) + 1;
  }
  currentUser.totalScore = (currentUser.totalScore || 0) + pointsEarned;
  currentUser.elapsedSeconds = (currentUser.elapsedSeconds || 0) + clampedSec;
  currentUser.reachedLevel = Math.max(currentUser.reachedLevel || 1, currentLevel || 1);
  saveLocalUser(currentUser);

  try {
    if (currentUser.id.startsWith("local-")) {
      const tempCopy = { ...currentUser, id: null };
      await supabaseRegisterOrUpdateUser(tempCopy);
      if (tempCopy.id) {
        currentUser.id = tempCopy.id;
        saveLocalUser(currentUser);
      }
    }

    // Süre ve İpucu Kodlaması (Mobil APK ile %100 uyumlu: elapsedSec * 100 + hintCount)
    const encodedHintAndDuration = (clampedSec * 100) + Math.min(99, hintCount || 0);

    const logRes = await fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/answer_logs`, {
      method: "POST",
      headers: supabaseHeaders(false),
      body: JSON.stringify({
        user_id: currentUser.id,
        card_id: cardId,
        game_mode: `${gameMode}_L${currentLevel || 1}`,
        is_correct: isCorrect,
        hint_count: encodedHintAndDuration,
        points_earned: pointsEarned
      })
    });

    const userRes = await fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/users?id=eq.${encodeURIComponent(currentUser.id)}`, {
      method: "PATCH",
      headers: supabaseHeaders(false),
      body: JSON.stringify({
        total_answered: currentUser.totalAnswered,
        correct_count: currentUser.correctCount,
        wrong_count: currentUser.wrongCount,
        total_score: currentUser.totalScore
      })
    });

    if (!logRes.ok || !userRes.ok) {
      throw new Error("Supabase log/score update failed");
    }

    setOfflineBanner(null);
    return { synced: true };
  } catch (err) {
    console.warn("Çevrimdışı devam ediliyor:", err);
    setOfflineBanner("İnternet bağlantısı yok: Puanınız ve süreniz cihazda kaydedildi.");
    return { synced: false };
  }
}

function setOfflineBanner(msg) {
  const banner = document.getElementById("globalOfflineBanner");
  if (!msg) {
    banner.textContent = "";
    banner.classList.add("hidden");
  } else {
    banner.textContent = `⚠️ ${msg}`;
    banner.classList.remove("hidden");
  }
}

// ==================== KULLANICI & PROFİL ====================

function loadLocalUser() {
  try {
    const raw = localStorage.getItem(STORAGE_KEYS.userProfile);
    currentUser = raw ? JSON.parse(raw) : null;
  } catch {
    currentUser = null;
  }
}

function saveLocalUser(userObj) {
  currentUser = userObj;
  localStorage.setItem(STORAGE_KEYS.userProfile, JSON.stringify(userObj));
}

function showView(viewId) {
  document.querySelectorAll(".view").forEach(v => v.classList.add("hidden"));
  document.getElementById(viewId).classList.remove("hidden");
}

function showProfileView(isEditMode) {
  showView("view-profile");
  const titleEl = document.getElementById("profilePageTitle");
  const cancelBtn = document.getElementById("btnCancelProfile");
  const errBox = document.getElementById("profileErrorBox");
  errBox.classList.add("hidden");

  if (isEditMode && currentUser) {
    titleEl.textContent = "Profilimi Düzenle";
    cancelBtn.classList.remove("hidden");
    document.getElementById("inpFirstName").value = currentUser.firstName || "";
    document.getElementById("inpLastName").value = currentUser.lastName || "";
    document.getElementById("inpGender").value = currentUser.gender || "Belirtmek İstemiyorum";
    document.getElementById("inpNickname").value = currentUser.nickname || "";
  } else {
    titleEl.textContent = "Öğrenci Kaydı";
    cancelBtn.classList.add("hidden");
  }
}

async function onSaveProfile() {
  const firstName = document.getElementById("inpFirstName").value.trim();
  const lastName = document.getElementById("inpLastName").value.trim();
  const gender = document.getElementById("inpGender").value;
  const nickname = document.getElementById("inpNickname").value.trim();
  const errBox = document.getElementById("profileErrorBox");

  if (!firstName || !lastName || !nickname) {
    errBox.textContent = "Lütfen Ad, Soyad ve Rumuz (Nickname) alanlarını doldurun.";
    errBox.classList.remove("hidden");
    return;
  }

  errBox.classList.add("hidden");
  const btn = document.getElementById("btnSaveProfile");
  btn.disabled = true;
  btn.textContent = "⏳ Kaydediliyor...";

  const profileData = {
    id: currentUser && currentUser.id && !currentUser.id.startsWith("local-") ? currentUser.id : null,
    firstName,
    lastName,
    gender,
    nickname,
    totalAnswered: currentUser ? currentUser.totalAnswered || 0 : 0,
    correctCount: currentUser ? currentUser.correctCount || 0 : 0,
    wrongCount: currentUser ? currentUser.wrongCount || 0 : 0,
    totalScore: currentUser ? currentUser.totalScore || 0 : 0,
    elapsedSeconds: currentUser ? currentUser.elapsedSeconds || 0 : 0,
    reachedLevel: currentUser ? currentUser.reachedLevel || 1 : 1
  };

  try {
    await supabaseRegisterOrUpdateUser(profileData);
    setOfflineBanner(null);
  } catch (err) {
    if (!profileData.id) {
      profileData.id = "local-" + Date.now();
    }
    setOfflineBanner("Supabase'e şu an ulaşılamadı; profiliniz cihazınıza kaydedildi.");
  }

  saveLocalUser(profileData);
  btn.disabled = false;
  btn.textContent = "🚀 Kaydet ve Başla";
  showMainMenuView();
}

// ==================== 5-LEVEL OYUN MOTORU ====================

function getLevelTitle(level) {
  switch (level) {
    case 1: return "LEVEL 1 (10 Soru)";
    case 2: return "LEVEL 2 (20 Soru • Hatasız)";
    case 3: return "LEVEL 3 (30 Soru • Hatasız)";
    case 4: return "LEVEL 4 (40 Soru • Hatasız)";
    case 5: return "🌟 SÜPER LEVEL (40 Karışık)";
    default: return `LEVEL ${level}`;
  }
}

function getLevelRuleSubtitle(level) {
  switch (level) {
    case 1: return "1. Level'daki 10 sorunun tamamını doğru tamamla!";
    case 2: return "2 Soru L2 + 2 Soru L1 • Yanlışta Level 2 baştan başlar!";
    case 3: return "2 Soru L3 + 2 Soru L2 + 1 Soru L1 • Yanlışta Level 3 baştan başlar!";
    case 4: return "2 Soru L4 + 2 Soru L3 + 1'er L2/L1 • Yanlışta Level 4 baştan başlar!";
    case 5: return "🏆 Şampiyonluk Turu: 40 Karışık Soru • En Kısa Sürede En Çok Doğru!";
    default: return "";
  }
}

function formatDuration(sec) {
  const s = Math.max(0, Math.floor(sec || 0));
  const mins = String(Math.floor(s / 60)).padStart(2, "0");
  const secs = String(s % 60).padStart(2, "0");
  return `${mins}:${secs}`;
}

function shuffleArray(arr) {
  const copy = [...arr];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

function rangeIds(start, count) {
  const arr = [];
  for (let i = 0; i < count; i++) arr.push(start + i);
  return arr;
}

/**
 * 40 soruyu 10'ar adetlik 4 havuza böler ve ilgili level'ın ağırlıklı soru sırasını oluşturur:
 * Level 1: 1..10 (10 soru)
 * Level 2: 2xL2 + 2xL1 (20 soru)
 * Level 3: 2xL3 + 2xL2 + 1xL1 + kalan L1 (30 soru)
 * Level 4: 2xL4 + 2xL3 + 1xL2 + 1xL1 + kalan L2/L1 (40 soru)
 * Level 5 (Süper Level): 1..40 tamamen karışık (40 soru)
 */
function buildLevelQueue(level) {
  const l1 = shuffleArray(rangeIds(1, 10));
  const l2 = shuffleArray(rangeIds(11, 10));
  const l3 = shuffleArray(rangeIds(21, 10));
  const l4 = shuffleArray(rangeIds(31, 10));

  if (level === 1) {
    return l1;
  }

  if (level === 2) {
    const q = [];
    let i2 = 0, i1 = 0;
    while (i2 < l2.length || i1 < l1.length) {
      for (let k = 0; k < 2 && i2 < l2.length; k++) q.push(l2[i2++]);
      for (let k = 0; k < 2 && i1 < l1.length; k++) q.push(l1[i1++]);
    }
    return q;
  }

  if (level === 3) {
    const q = [];
    let i3 = 0, i2 = 0, i1 = 0;
    while (i3 < l3.length || i2 < l2.length || i1 < l1.length) {
      for (let k = 0; k < 2 && i3 < l3.length; k++) q.push(l3[i3++]);
      for (let k = 0; k < 2 && i2 < l2.length; k++) q.push(l2[i2++]);
      for (let k = 0; k < 1 && i1 < l1.length; k++) q.push(l1[i1++]);
    }
    return q;
  }

  if (level === 4) {
    const q = [];
    let i4 = 0, i3 = 0, i2 = 0, i1 = 0;
    while (i4 < l4.length || i3 < l3.length || i2 < l2.length || i1 < l1.length) {
      for (let k = 0; k < 2 && i4 < l4.length; k++) q.push(l4[i4++]);
      for (let k = 0; k < 2 && i3 < l3.length; k++) q.push(l3[i3++]);
      for (let k = 0; k < 1 && i2 < l2.length; k++) q.push(l2[i2++]);
      for (let k = 0; k < 1 && i1 < l1.length; k++) q.push(l1[i1++]);
    }
    return q;
  }

  return shuffleArray(rangeIds(1, 40));
}

function configureLevel(state, level) {
  state.currentLevel = level;
  state.queue = buildLevelQueue(level);
  state.levelTotalQuestions = state.queue.length;
  state.levelCorrectProgress = 0;
  state.levelElapsedSeconds = 0;
  state.isAllLevelsCompleted = false;
}

function loadOrCreateSession(gameMode, forceNew) {
  const key = gameMode === "multiple_choice" ? STORAGE_KEYS.stateMc : STORAGE_KEYS.stateHm;
  if (!forceNew) {
    try {
      const raw = localStorage.getItem(key);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (parsed && Array.isArray(parsed.queue) && parsed.currentLevel >= 1 && parsed.currentLevel <= 5) {
          return parsed;
        }
      }
    } catch { }
  }

  const freshState = {
    gameMode,
    currentLevel: 1,
    queue: [],
    levelTotalQuestions: 10,
    levelCorrectProgress: 0,
    levelElapsedSeconds: 0,
    totalElapsedSeconds: 0,
    solvedCardIds: [],
    sessionScore: 0,
    currentStreak: 0,
    isAllLevelsCompleted: false
  };
  configureLevel(freshState, 1);
  saveSession(freshState);
  return freshState;
}

function saveSession(state) {
  const key = state.gameMode === "multiple_choice" ? STORAGE_KEYS.stateMc : STORAGE_KEYS.stateHm;
  localStorage.setItem(key, JSON.stringify(state));
}

function processLevelAnswer(state, cardId, isCorrect, pointsEarned, elapsedSec) {
  const res = {
    previousLevel: state.currentLevel,
    newLevel: state.currentLevel,
    levelAdvanced: false,
    levelRestarted: false,
    gameCompleted: false,
    statusMessage: ""
  };

  const clampedSec = Math.max(1, Math.min(120, elapsedSec || 3));
  state.levelElapsedSeconds = (state.levelElapsedSeconds || 0) + clampedSec;
  state.totalElapsedSeconds = (state.totalElapsedSeconds || 0) + clampedSec;

  if (state.queue.length > 0 && state.queue[0] === cardId) {
    state.queue.shift();
  } else {
    const idx = state.queue.indexOf(cardId);
    if (idx !== -1) state.queue.splice(idx, 1);
  }

  if (isCorrect) {
    state.currentStreak = (state.currentStreak || 0) + 1;
    state.sessionScore = (state.sessionScore || 0) + pointsEarned;
    state.levelCorrectProgress = (state.levelCorrectProgress || 0) + 1;

    if (!state.solvedCardIds.includes(cardId)) {
      state.solvedCardIds.push(cardId);
    }

    if (state.queue.length === 0) {
      if (state.currentLevel < 5) {
        const nextLevel = state.currentLevel + 1;
        configureLevel(state, nextLevel);
        res.levelAdvanced = true;
        res.newLevel = nextLevel;
        res.statusMessage = nextLevel === 5
          ? "🌟 Tebrikler! 4. Level Bitti! Şimdi 5. LEVEL (SÜPER LEVEL - 40 Karışık Soru) Başlıyor!"
          : `🎉 Tebrikler! Level ${res.previousLevel} Tamamlandı! LEVEL ${nextLevel} Başlıyor!`;
      } else {
        state.isAllLevelsCompleted = true;
        res.gameCompleted = true;
        res.statusMessage = `🏆 SÜPER LEVEL TAMAMLANDI! ${state.levelCorrectProgress}/40 Doğru • Süre: ${formatDuration(state.levelElapsedSeconds)}`;
      }
    }
  } else {
    state.currentStreak = 0;

    if (state.currentLevel === 1) {
      // 1. Level: Tüm sorulara doğru cevap verilene kadar 2. level'a geçme -> yanlış yapılan soruyu kuyruk sonuna ekle
      state.queue.push(cardId);
      res.statusMessage = "1. Level: Tüm sorular doğru olana kadar bu soru tekrar sorulacak!";
    } else if (state.currentLevel >= 2 && state.currentLevel <= 4) {
      // 2., 3. ve 4. Level: Tüm sorular arka arkaya doğru cevaplanmalı; her yanlışta level en baştan başlar!
      const lvl = state.currentLevel;
      configureLevel(state, lvl);
      res.levelRestarted = true;
      res.statusMessage = `⚠️ Level ${lvl}'de hata yaptın! Kural gereği Level ${lvl} en baştan (0/${state.levelTotalQuestions}) başladı!`;
    } else {
      // 5. Level (Süper Level): 40 karışık soru devam eder
      if (state.queue.length === 0) {
        state.isAllLevelsCompleted = true;
        res.gameCompleted = true;
        res.statusMessage = `🏆 SÜPER LEVEL TAMAMLANDI! ${state.levelCorrectProgress}/40 Doğru • Süre: ${formatDuration(state.levelElapsedSeconds)}`;
      }
    }
  }

  saveSession(state);
  return res;
}

function showMainMenuView() {
  stopMcTimer();
  stopHmTimer();
  showView("view-menu");

  if (currentUser) {
    document.getElementById("lblWelcome").textContent = `Merhaba, ${currentUser.nickname}! 👋`;
    document.getElementById("lblMenuTotalScore").textContent = `⭐ ${currentUser.totalScore || 0}`;
    document.getElementById("lblMenuStats").textContent =
      `Toplam Çözülen: ${currentUser.totalAnswered || 0}  |  ✅ Doğru: ${currentUser.correctCount || 0}  |  ⏱️ Süre: ${formatDuration(currentUser.elapsedSeconds || 0)}`;
  }

  const mc = loadOrCreateSession("multiple_choice", false);
  const hm = loadOrCreateSession("hangman", false);

  document.getElementById("lblMcProgress").textContent =
    mc.isAllLevelsCompleted
      ? `🏆 5 Level Tamamlandı! (${mc.levelCorrectProgress}/40 Doğru)`
      : `Aktif: ${getLevelTitle(mc.currentLevel)} • İlerleme: ${mc.levelCorrectProgress}/${mc.levelTotalQuestions}`;

  document.getElementById("lblHmProgress").textContent =
    hm.isAllLevelsCompleted
      ? `🏆 5 Level Tamamlandı! (${hm.levelCorrectProgress}/40 Doğru)`
      : `Aktif: ${getLevelTitle(hm.currentLevel)} • İlerleme: ${hm.levelCorrectProgress}/${hm.levelTotalQuestions}`;
}

function onResetAllSessionsFromMenu() {
  if (!confirm("Level ilerlemeniz sıfırlanacak ve Level 1'den yeniden başlayacak (Supabase'deki toplam puanınız silinmez). Devam etmek istiyor musunuz?")) {
    return;
  }
  loadOrCreateSession("multiple_choice", true);
  loadOrCreateSession("hangman", true);
  showMainMenuView();
}

// ==================== SESLİ OKUMA (WEB SPEECH API) ====================

function speakEnglishText(text) {
  if (!("speechSynthesis" in window) || !text) return;
  try {
    window.speechSynthesis.cancel();
    const utter = new SpeechSynthesisUtterance(text);
    utter.lang = "en-US";
    utter.rate = 0.95;
    window.speechSynthesis.speak(utter);
  } catch { }
}

function triggerShake(elementId) {
  const el = document.getElementById(elementId);
  if (!el) return;
  el.classList.remove("shake");
  void el.offsetWidth;
  el.classList.add("shake");
}

// ==================== MOD 1: ÇOKTAN SEÇMELİ (30 SANİYE) ====================

function startMultipleChoice(forceNew) {
  stopMcTimer();
  mcState = loadOrCreateSession("multiple_choice", forceNew);
  showView("view-mc");
  loadNextMcCard();
}

function onConfirmNewMcGame() {
  if (!confirm("Çoktan seçmeli oyun ilerlemeniz Level 1'den yeniden başlayacak (Toplam puanınız korunur). Devam edilsin mi?")) {
    return;
  }
  startMultipleChoice(true);
}

function syncMcHeader() {
  document.getElementById("mcStreakBadge").textContent = `🔥 ${mcState ? mcState.currentStreak : 0} Seri`;
  document.getElementById("mcScoreBadge").textContent = `⭐ ${currentUser ? currentUser.totalScore || 0 : 0}`;
  if (mcState) {
    document.getElementById("mcLevelBadge").textContent = getLevelTitle(mcState.currentLevel);
    document.getElementById("mcLevelRuleText").textContent = getLevelRuleSubtitle(mcState.currentLevel);
    document.getElementById("mcProgressText").textContent =
      `Lv.${mcState.currentLevel}/5 • Doğru: ${mcState.levelCorrectProgress}/${mcState.levelTotalQuestions} • Kalan: ${mcState.queue.length} • ⏱️ ${formatDuration(mcState.levelElapsedSeconds)}`;
  }
}

function loadNextMcCard() {
  stopMcTimer();
  mcLocked = false;

  const feedbackBox = document.getElementById("mcFeedbackBox");
  feedbackBox.classList.add("hidden");

  syncMcHeader();

  if (!mcState || mcState.isAllLevelsCompleted || mcState.queue.length === 0) {
    document.getElementById("mcCompletedBox").classList.remove("hidden");
    document.getElementById("mcQuestionArea").classList.add("hidden");
    if (mcState) {
      document.getElementById("mcCompletedSummary").textContent =
        `5. Level (Süper Level) Tamamlandı! ✅ Doğru: ${mcState.levelCorrectProgress}/40 | ⏱️ Süre: ${formatDuration(mcState.levelElapsedSeconds)}`;
    }
    return;
  }

  document.getElementById("mcCompletedBox").classList.add("hidden");
  document.getElementById("mcQuestionArea").classList.remove("hidden");

  const nextId = mcState.queue[0];
  mcCurrentCard = allCards.find(c => c.Id === nextId) || allCards[0];

  document.getElementById("mcCardImage").src = `/cards/${mcCurrentCard.ImageFile}`;
  document.getElementById("mcEnglishText").textContent = mcCurrentCard.English;

  const distractors = shuffleArray(allCards.filter(c => c.Id !== mcCurrentCard.Id)).slice(0, 3);
  const options = shuffleArray([
    { cardId: mcCurrentCard.Id, text: mcCurrentCard.Turkish, isCorrect: true },
    ...distractors.map(d => ({ cardId: d.Id, text: d.Turkish, isCorrect: false }))
  ]);

  const container = document.getElementById("mcOptionsContainer");
  container.innerHTML = "";

  options.forEach(opt => {
    const btn = document.createElement("button");
    btn.className = "option-btn";
    btn.textContent = opt.text;
    btn.dataset.correct = opt.isCorrect ? "1" : "0";
    btn.addEventListener("click", () => onSelectMcOption(btn, opt));
    container.appendChild(btn);
  });

  mcQuestionStartMs = Date.now();
  startMcTimer();
}

function startMcTimer() {
  stopMcTimer();
  mcRemainingSec = APP_CONFIG.mcTimeLimitSec;
  updateMcTimerUI();

  mcTimerId = setInterval(() => {
    mcRemainingSec -= 1;
    updateMcTimerUI();

    if (mcRemainingSec <= 0) {
      stopMcTimer();
      onMcTimeout();
    }
  }, 1000);
}

function stopMcTimer() {
  if (mcTimerId) {
    clearInterval(mcTimerId);
    mcTimerId = null;
  }
}

function updateMcTimerUI() {
  const badge = document.getElementById("mcTimerBadge");
  const fill = document.getElementById("mcTimerFill");

  badge.textContent = `⏱️ ${mcRemainingSec} sn`;
  const pct = Math.max(0, Math.min(100, (mcRemainingSec / APP_CONFIG.mcTimeLimitSec) * 100));
  fill.style.width = `${pct}%`;

  badge.classList.remove("badge-timer-warn", "badge-timer-danger");
  fill.classList.remove("fill-warn", "fill-danger");

  if (mcRemainingSec <= 7) {
    badge.classList.add("badge-timer-danger");
    fill.classList.add("fill-danger");
  } else if (mcRemainingSec <= 15) {
    badge.classList.add("badge-timer-warn");
    fill.classList.add("fill-warn");
  }
}

async function onMcTimeout() {
  if (mcLocked || !mcCurrentCard || !mcState) return;
  mcLocked = true;

  document.querySelectorAll("#mcOptionsContainer .option-btn").forEach(b => {
    b.disabled = true;
    if (b.dataset.correct === "1") {
      b.classList.add("opt-correct");
    }
  });

  const correctTr = mcCurrentCard.Turkish;
  const cardId = mcCurrentCard.Id;
  const res = processLevelAnswer(mcState, cardId, false, 0, APP_CONFIG.mcTimeLimitSec);

  const msg = res.levelRestarted
    ? `⏰ Süre Doldu! Doğrusu: ${correctTr}\n${res.statusMessage}`
    : `⏰ Süre Doldu (30 sn)! Doğrusu: ${correctTr}`;

  showFeedback("mcFeedbackBox", msg, false);
  triggerShake("mcCardBox");

  syncMcHeader();
  await supabaseRecordAnswerAndScore(cardId, "multiple_choice", false, 0, 0, APP_CONFIG.mcTimeLimitSec, mcState.currentLevel);
  syncMcHeader();

  setTimeout(() => loadNextMcCard(), res.levelRestarted ? 2300 : 1700);
}

async function onSelectMcOption(clickedBtn, option) {
  if (mcLocked || !mcCurrentCard || !mcState) return;
  mcLocked = true;
  stopMcTimer();

  const elapsedSec = Math.max(1, Math.min(APP_CONFIG.mcTimeLimitSec, Math.round((Date.now() - mcQuestionStartMs) / 1000)));
  const allBtns = document.querySelectorAll("#mcOptionsContainer .option-btn");
  allBtns.forEach(b => (b.disabled = true));

  const correctTr = mcCurrentCard.Turkish;
  const cardId = mcCurrentCard.Id;
  const pts = option.isCorrect ? 10 : 0;
  const res = processLevelAnswer(mcState, cardId, option.isCorrect, pts, elapsedSec);

  if (option.isCorrect) {
    clickedBtn.classList.add("opt-correct");
    const msg = (res.levelAdvanced || res.gameCompleted)
      ? res.statusMessage
      : `Harika! Doğru Cevap (+10 Puan • ${elapsedSec} sn) 🎉`;
    showFeedback("mcFeedbackBox", msg, true);
    if (navigator.vibrate) {
      try { navigator.vibrate(70); } catch { }
    }
  } else {
    clickedBtn.classList.add("opt-wrong");
    allBtns.forEach(b => {
      if (b.dataset.correct === "1") b.classList.add("opt-correct");
    });
    const msg = res.levelRestarted
      ? `Yanlış! Doğrusu: ${correctTr}\n${res.statusMessage}`
      : `Yanlış! Doğrusu: ${correctTr}`;
    showFeedback("mcFeedbackBox", msg, false);
    triggerShake("mcCardBox");
  }

  syncMcHeader();
  await supabaseRecordAnswerAndScore(cardId, "multiple_choice", option.isCorrect, 0, pts, elapsedSec, mcState.currentLevel);
  syncMcHeader();

  const delayMs = (res.levelAdvanced || res.levelRestarted) ? 2200 : (option.isCorrect ? 950 : 1550);
  setTimeout(() => loadNextMcCard(), delayMs);
}

// ==================== MOD 2: HARF TAHMİN / HANGMAN (90 SANİYE) ====================

function startHangman(forceNew) {
  stopHmTimer();
  clearHmHintBanner();
  hmState = loadOrCreateSession("hangman", forceNew);
  showView("view-hm");
  loadNextHmCard();
}

function onConfirmNewHmGame() {
  if (!confirm("Harf tahmin oyunu ilerlemeniz Level 1'den yeniden başlayacak (Toplam puanınız korunur). Devam edilsin mi?")) {
    return;
  }
  startHangman(true);
}

function syncHmHeader() {
  document.getElementById("hmStreakBadge").textContent = `🔥 ${hmState ? hmState.currentStreak : 0} Seri`;
  const potentialPts = Math.max(1, 10 - hmHintCount);
  document.getElementById("hmPointsBadge").textContent = `🏆 +${potentialPts} Puan`;
  document.getElementById("hmHintCounter").textContent = `İpucu: ${hmHintCount}`;

  let heartsStr = "";
  for (let i = 0; i < APP_CONFIG.hmMaxLives; i++) {
    heartsStr += i < hmLives ? "❤️" : "🖤";
  }
  document.getElementById("hmHeartsRow").textContent = heartsStr;

  if (hmState) {
    document.getElementById("hmLevelBadge").textContent = getLevelTitle(hmState.currentLevel);
    document.getElementById("hmLevelRuleText").textContent = getLevelRuleSubtitle(hmState.currentLevel);
    document.getElementById("hmProgressText").textContent =
      `Lv.${hmState.currentLevel}/5 • Doğru: ${hmState.levelCorrectProgress}/${hmState.levelTotalQuestions} • ⏱️ ${formatDuration(hmState.levelElapsedSeconds)}`;
  }
}

function renderHmMaskedWord(revealAll = false) {
  if (!hmCurrentCard) return;
  const upper = hmCurrentCard.English.toUpperCase();
  const words = upper.split(" ").filter(Boolean);

  const renderedWords = words.map(word => {
    const chars = [];
    for (const ch of word) {
      if (!/[A-Z]/.test(ch) || revealAll || hmGuessedLetters.has(ch)) {
        chars.push(ch);
      } else {
        chars.push("_");
      }
    }
    return chars.join(" ");
  });

  document.getElementById("hmMaskedWord").innerHTML = renderedWords.join("&nbsp;&nbsp;&nbsp;&nbsp;");
}

function isAllHmLettersGuessed() {
  if (!hmCurrentCard) return false;
  const upper = hmCurrentCard.English.toUpperCase();
  for (const ch of upper) {
    if (/[A-Z]/.test(ch) && !hmGuessedLetters.has(ch)) {
      return false;
    }
  }
  return true;
}

function buildHmKeyboard() {
  const container = document.getElementById("hmKeyboardContainer");
  container.innerHTML = "";
  for (let code = 65; code <= 90; code++) {
    const letter = String.fromCharCode(code);
    const btn = document.createElement("button");
    btn.className = "key-btn";
    btn.textContent = letter;
    btn.dataset.letter = letter;
    btn.addEventListener("click", () => onGuessHmLetter(btn, letter));
    container.appendChild(btn);
  }
}

function loadNextHmCard() {
  stopHmTimer();
  clearHmHintBanner();
  hmLocked = false;
  hmGuessedLetters.clear();
  hmLives = APP_CONFIG.hmMaxLives;
  hmHintCount = 0;

  document.getElementById("hmFeedbackBox").classList.add("hidden");
  syncHmHeader();

  if (!hmState || hmState.isAllLevelsCompleted || hmState.queue.length === 0) {
    document.getElementById("hmCompletedBox").classList.remove("hidden");
    document.getElementById("hmQuestionArea").classList.add("hidden");
    if (hmState) {
      document.getElementById("hmCompletedSummary").textContent =
        `5. Level (Süper Level) Tamamlandı! ✅ Doğru: ${hmState.levelCorrectProgress}/40 | ⏱️ Süre: ${formatDuration(hmState.levelElapsedSeconds)}`;
    }
    return;
  }

  document.getElementById("hmCompletedBox").classList.add("hidden");
  document.getElementById("hmQuestionArea").classList.remove("hidden");

  const nextId = hmState.queue[0];
  hmCurrentCard = allCards.find(c => c.Id === nextId) || allCards[0];

  document.getElementById("hmCardImage").src = `/cards/${hmCurrentCard.ImageFile}`;
  document.getElementById("hmTurkishText").textContent = hmCurrentCard.Turkish;

  renderHmMaskedWord(false);
  buildHmKeyboard();
  hmQuestionStartMs = Date.now();
  startHmTimer();
}

function startHmTimer() {
  stopHmTimer();
  hmRemainingSec = APP_CONFIG.hmTimeLimitSec;
  updateHmTimerUI();

  hmTimerId = setInterval(() => {
    hmRemainingSec -= 1;
    updateHmTimerUI();

    if (hmRemainingSec <= 0) {
      stopHmTimer();
      onHmTimeout();
    }
  }, 1000);
}

function stopHmTimer() {
  if (hmTimerId) {
    clearInterval(hmTimerId);
    hmTimerId = null;
  }
}

function updateHmTimerUI() {
  const badge = document.getElementById("hmTimerBadge");
  const fill = document.getElementById("hmTimerFill");

  badge.textContent = `⏱️ ${hmRemainingSec} sn`;
  const pct = Math.max(0, Math.min(100, (hmRemainingSec / APP_CONFIG.hmTimeLimitSec) * 100));
  fill.style.width = `${pct}%`;

  badge.classList.remove("badge-timer-warn", "badge-timer-danger");
  fill.classList.remove("fill-warn", "fill-danger");

  if (hmRemainingSec <= 15) {
    badge.classList.add("badge-timer-danger");
    fill.classList.add("fill-danger");
  } else if (hmRemainingSec <= 30) {
    badge.classList.add("badge-timer-warn");
    fill.classList.add("fill-warn");
  }
}

function onShowHangmanHint() {
  if (hmLocked || !hmCurrentCard) return;

  hmHintCount += 1;
  syncHmHeader();

  if (hmHintTimeoutId) {
    clearTimeout(hmHintTimeoutId);
  }

  const banner = document.getElementById("hmHintBanner");
  banner.textContent = `💡 İpucu (4 sn):  ${hmCurrentCard.English.toUpperCase()}`;
  banner.classList.remove("hidden");

  hmHintTimeoutId = setTimeout(() => {
    banner.classList.add("hidden");
    hmHintTimeoutId = null;
  }, 4000);
}

function clearHmHintBanner() {
  if (hmHintTimeoutId) {
    clearTimeout(hmHintTimeoutId);
    hmHintTimeoutId = null;
  }
  const banner = document.getElementById("hmHintBanner");
  if (banner) banner.classList.add("hidden");
}

async function onGuessHmLetter(btn, letter) {
  if (hmLocked || btn.disabled || !hmCurrentCard || !hmState) return;

  btn.disabled = true;
  hmGuessedLetters.add(letter);

  const upperTarget = hmCurrentCard.English.toUpperCase();
  if (upperTarget.includes(letter)) {
    btn.classList.add("key-correct");
    renderHmMaskedWord(false);

    if (isAllHmLettersGuessed()) {
      hmLocked = true;
      stopHmTimer();
      clearHmHintBanner();

      const elapsedSec = Math.max(1, Math.min(APP_CONFIG.hmTimeLimitSec, Math.round((Date.now() - hmQuestionStartMs) / 1000)));
      const earnedPoints = Math.max(1, 10 - hmHintCount);
      const cardId = hmCurrentCard.Id;
      const res = processLevelAnswer(hmState, cardId, true, earnedPoints, elapsedSec);

      const msg = (res.levelAdvanced || res.gameCompleted)
        ? res.statusMessage
        : `Harika! Doğru Tamamladın (+${earnedPoints} Puan • ${elapsedSec} sn) 🎉`;
      showFeedback("hmFeedbackBox", msg, true);
      if (navigator.vibrate) {
        try { navigator.vibrate(80); } catch { }
      }

      syncHmHeader();
      await supabaseRecordAnswerAndScore(cardId, "hangman", true, hmHintCount, earnedPoints, elapsedSec, hmState.currentLevel);
      syncHmHeader();

      setTimeout(() => loadNextHmCard(), (res.levelAdvanced || res.gameCompleted) ? 2200 : 1150);
    }
  } else {
    btn.classList.add("key-wrong");
    hmLives = Math.max(0, hmLives - 1);
    syncHmHeader();
    triggerShake("hmCardBox");

    if (hmLives <= 0) {
      hmLocked = true;
      stopHmTimer();
      clearHmHintBanner();

      const elapsedSec = Math.max(1, Math.min(APP_CONFIG.hmTimeLimitSec, Math.round((Date.now() - hmQuestionStartMs) / 1000)));
      const targetEn = hmCurrentCard.English;
      const cardId = hmCurrentCard.Id;
      renderHmMaskedWord(true);

      const res = processLevelAnswer(hmState, cardId, false, 0, elapsedSec);
      const msg = res.levelRestarted
        ? `Kalpler Bitti! Doğru Cevap: ${targetEn}\n${res.statusMessage}`
        : `Kalpler Bitti! Doğru Cevap: ${targetEn}`;
      showFeedback("hmFeedbackBox", msg, false);

      syncHmHeader();
      await supabaseRecordAnswerAndScore(cardId, "hangman", false, hmHintCount, 0, elapsedSec, hmState.currentLevel);
      syncHmHeader();

      setTimeout(() => loadNextHmCard(), res.levelRestarted ? 2400 : 2000);
    }
  }
}

async function onHmTimeout() {
  if (hmLocked || !hmCurrentCard || !hmState) return;
  hmLocked = true;
  clearHmHintBanner();

  const targetEn = hmCurrentCard.English;
  const cardId = hmCurrentCard.Id;
  renderHmMaskedWord(true);

  const res = processLevelAnswer(hmState, cardId, false, 0, APP_CONFIG.hmTimeLimitSec);
  const msg = res.levelRestarted
    ? `⏰ Süre Doldu! Doğru Cevap: ${targetEn}\n${res.statusMessage}`
    : `⏰ Süre Doldu (90 sn)! Doğru Cevap: ${targetEn}`;
  showFeedback("hmFeedbackBox", msg, false);
  triggerShake("hmCardBox");

  syncHmHeader();
  await supabaseRecordAnswerAndScore(cardId, "hangman", false, hmHintCount, 0, APP_CONFIG.hmTimeLimitSec, hmState.currentLevel);
  syncHmHeader();

  setTimeout(() => loadNextHmCard(), res.levelRestarted ? 2400 : 2000);
}

function showFeedback(boxId, message, isSuccess) {
  const box = document.getElementById(boxId);
  box.textContent = message;
  box.style.borderColor = isSuccess ? "#15803D" : "#DC2626";
  box.style.color = isSuccess ? "#15803D" : "#DC2626";
  box.classList.remove("hidden");
}

// ==================== FAZ 4: LİDERLİK TABLOSU (ŞAMPİYON: EN KISA SÜREDE EN ÇOK DOĞRU) ====================

async function showLeaderboardView() {
  showView("view-leaderboard");
  await loadLeaderboardData();
}

async function loadLeaderboardData() {
  const listEl = document.getElementById("lbList");
  const rankSummaryEl = document.getElementById("lblMyRankSummary");
  const warnEl = document.getElementById("lbWarningBanner");

  listEl.innerHTML = `<div class="progress-caption" style="padding:18px;">⏳ Şampiyonluk tablosu yükleniyor...</div>`;
  warnEl.classList.add("hidden");

  let users = [];
  const statsByUser = {};

  try {
    const [uRes, lRes] = await Promise.all([
      fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/users?select=id,nickname,correct_count,wrong_count,total_score&order=correct_count.desc`, {
        headers: supabaseHeaders(false)
      }),
      fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/answer_logs?select=user_id,game_mode,hint_count`, {
        headers: supabaseHeaders(false)
      })
    ]);

    if (!uRes.ok) throw new Error(`HTTP ${uRes.status}`);
    users = await uRes.json();

    if (lRes.ok) {
      const logs = await lRes.json();
      logs.forEach(log => {
        if (!log.user_id) return;
        const sec = (log.hint_count && log.hint_count >= 100) ? Math.floor(log.hint_count / 100) : 6;
        let lvl = 1;
        if (log.game_mode && log.game_mode.includes("_L")) {
          const parsed = parseInt(log.game_mode.split("_L").pop(), 10);
          if (!isNaN(parsed)) lvl = Math.max(1, Math.min(5, parsed));
        }
        if (!statsByUser[log.user_id]) {
          statsByUser[log.user_id] = { elapsed: 0, maxLevel: 1 };
        }
        statsByUser[log.user_id].elapsed += sec;
        statsByUser[log.user_id].maxLevel = Math.max(statsByUser[log.user_id].maxLevel, lvl);
      });
    }
  } catch (err) {
    console.warn("Liderlik tablosu çevrimdışı:", err);
    warnEl.textContent = "⚠️ İnternet bağlantısı yok: Şu an yalnızca cihazdaki puanınız gösteriliyor.";
    warnEl.classList.remove("hidden");
    if (currentUser) {
      users = [{
        id: currentUser.id,
        nickname: currentUser.nickname,
        correct_count: currentUser.correctCount || 0,
        wrong_count: currentUser.wrongCount || 0,
        total_score: currentUser.totalScore || 0
      }];
    }
  }

  if (currentUser && !users.some(u => u.id === currentUser.id)) {
    users.push({
      id: currentUser.id,
      nickname: currentUser.nickname,
      correct_count: currentUser.correctCount || 0,
      wrong_count: currentUser.wrongCount || 0,
      total_score: currentUser.totalScore || 0
    });
  }

  if (currentUser && !statsByUser[currentUser.id] && currentUser.elapsedSeconds) {
    statsByUser[currentUser.id] = {
      elapsed: currentUser.elapsedSeconds,
      maxLevel: currentUser.reachedLevel || 1
    };
  }

  // Şampiyon Sıralaması: En çok doğru soru çözen (DESC), eşitlikte en kısa sürede çözen (ASC)
  const enriched = users.map(u => {
    const st = statsByUser[u.id] || { elapsed: (u.correct_count || 0) * 8, maxLevel: 1 };
    const effectiveElapsed = (u.correct_count || 0) > 0 ? (st.elapsed || (u.correct_count * 8)) : 999999999;
    return {
      ...u,
      elapsedSeconds: st.elapsed || 0,
      effectiveElapsed,
      maxLevel: st.maxLevel || 1
    };
  });

  enriched.sort((a, b) => {
    const dc = (b.correct_count || 0) - (a.correct_count || 0);
    if (dc !== 0) return dc;
    const dt = a.effectiveElapsed - b.effectiveElapsed;
    if (dt !== 0) return dt;
    return (b.total_score || 0) - (a.total_score || 0);
  });

  listEl.innerHTML = "";
  let myRank = 0;

  enriched.forEach((u, idx) => {
    const rank = idx + 1;
    const isMe = currentUser && u.id === currentUser.id;
    if (isMe) myRank = rank;

    const medal = rank === 1 ? "🥇 1" : rank === 2 ? "🥈 2" : rank === 3 ? "🥉 3" : `#${rank}`;
    const row = document.createElement("div");
    row.className = `lb-row${isMe ? " lb-me" : ""}`;

    const nickDisplay = (u.nickname || "Öğrenci") + (isMe ? " (Sen)" : "");
    const lvlTag = u.maxLevel >= 5 ? "🌟 Süper Level" : `Lv.${u.maxLevel}`;
    const timeStr = u.elapsedSeconds > 0 ? `⏱️ ${formatDuration(u.elapsedSeconds)}` : "⏱️ --:--";

    row.innerHTML = `
      <div class="lb-left">
        <div class="lb-rank">${medal}</div>
        <div>
          <div class="lb-nick">${escapeHtml(nickDisplay)} <span class="level-pill level-pill-purple" style="font-size:11px;padding:1px 7px;">${lvlTag}</span></div>
          <div class="lb-stats">✅ ${u.correct_count || 0} Doğru  •  <strong style="color:#0284C7">${timeStr}</strong>  •  ❌ ${u.wrong_count || 0}</div>
        </div>
      </div>
      <div class="lb-score-badge">⭐ ${u.total_score || 0}</div>
    `;
    listEl.appendChild(row);
  });

  rankSummaryEl.textContent = myRank > 0
    ? `Sıralamanız: ${myRank} / ${enriched.length}`
    : `Toplam Oyuncu: ${enriched.length}`;
}

function escapeHtml(str) {
  return String(str)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}
