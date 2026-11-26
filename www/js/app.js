/**
 * EnglishWords - Vercel Web Uygulaması
 * Mobil (.NET MAUI) sürümündeki tüm oyun kuralları, 30sn/90sn soru sayaçları,
 * 8/4 aralıklı tekrar kuyruğu ve canlı Supabase senkronizasyonu ile birebir uyumludur.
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
  stateMc: "ew_game_state_multiple_choice_v1",
  stateHm: "ew_game_state_hangman_v1"
};

let allCards = [];
let currentUser = null;

// Çoktan Seçmeli Oturum Değişkenleri
let mcState = null;
let mcCurrentCard = null;
let mcLocked = false;
let mcTimerId = null;
let mcRemainingSec = APP_CONFIG.mcTimeLimitSec;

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
  // Profil
  document.getElementById("btnSaveProfile").addEventListener("click", onSaveProfile);
  document.getElementById("btnCancelProfile").addEventListener("click", () => showMainMenuView());

  // Ana Menü
  document.getElementById("btnStartMc").addEventListener("click", () => startMultipleChoice(false));
  document.getElementById("btnStartHm").addEventListener("click", () => startHangman(false));
  document.getElementById("btnOpenLeaderboard").addEventListener("click", () => showLeaderboardView());
  document.getElementById("btnOpenProfile").addEventListener("click", () => showProfileView(true));
  document.getElementById("btnResetAllSessions").addEventListener("click", onResetAllSessionsFromMenu);

  // Çoktan Seçmeli
  document.getElementById("btnMcBack").addEventListener("click", () => {
    stopMcTimer();
    showMainMenuView();
  });
  document.getElementById("btnMcNewGame").addEventListener("click", onConfirmNewMcGame);
  document.getElementById("btnMcRestartDone").addEventListener("click", () => startMultipleChoice(true));
  document.getElementById("btnMcSpeak").addEventListener("click", () => {
    if (mcCurrentCard) speakEnglishText(mcCurrentCard.English);
  });

  // Harf Tahmin (Hangman)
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

  // Puan Tablosu
  document.getElementById("btnLbBack").addEventListener("click", () => showMainMenuView());
  document.getElementById("btnLbRefresh").addEventListener("click", () => loadLeaderboardData());

  // Fiziksel klavye desteği (Web üzerinde A-Z tuşlarına basıldığında Hangman'de çalışsın)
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

async function supabaseRecordAnswerAndScore(cardId, gameMode, isCorrect, hintCount, pointsEarned) {
  if (!currentUser) return { synced: false };

  currentUser.totalAnswered = (currentUser.totalAnswered || 0) + 1;
  if (isCorrect) {
    currentUser.correctCount = (currentUser.correctCount || 0) + 1;
  } else {
    currentUser.wrongCount = (currentUser.wrongCount || 0) + 1;
  }
  currentUser.totalScore = (currentUser.totalScore || 0) + pointsEarned;
  saveLocalUser(currentUser);

  // Kullanıcı çevrimdışı kayıt olmuşsa önce senkronize et
  try {
    if (currentUser.id.startsWith("local-")) {
      const tempCopy = { ...currentUser, id: null };
      await supabaseRegisterOrUpdateUser(tempCopy);
      if (tempCopy.id) {
        currentUser.id = tempCopy.id;
        saveLocalUser(currentUser);
      }
    }

    // 1. answer_logs tablosuna ekle
    const logRes = await fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/answer_logs`, {
      method: "POST",
      headers: supabaseHeaders(false),
      body: JSON.stringify({
        user_id: currentUser.id,
        card_id: cardId,
        game_mode: gameMode,
        is_correct: isCorrect,
        hint_count: hintCount,
        points_earned: pointsEarned
      })
    });

    // 2. users tablosundaki toplam puan ve sayaçları güncelle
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
    setOfflineBanner("İnternet bağlantısı yok: Puanınız cihazda kaydedildi, oyun kesintisiz devam ediyor.");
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
    totalScore: currentUser ? currentUser.totalScore || 0 : 0
  };

  try {
    await supabaseRegisterOrUpdateUser(profileData);
    setOfflineBanner(null);
  } catch (err) {
    console.warn("Supabase kayıt hatası, yerel profil oluşturuldu:", err);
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

// ==================== ANA MENÜ & KUYRUK MOTORU ====================

function showMainMenuView() {
  stopMcTimer();
  stopHmTimer();
  showView("view-menu");

  if (currentUser) {
    document.getElementById("lblWelcome").textContent = `Merhaba, ${currentUser.nickname}! 👋`;
    document.getElementById("lblMenuTotalScore").textContent = `⭐ ${currentUser.totalScore || 0}`;
    document.getElementById("lblMenuStats").textContent =
      `Toplam Çözülen: ${currentUser.totalAnswered || 0}  |  ✅ Doğru: ${currentUser.correctCount || 0}  |  ❌ Yanlış: ${currentUser.wrongCount || 0}`;
  }

  const mc = loadOrCreateSession("multiple_choice", false);
  const hm = loadOrCreateSession("hangman", false);

  document.getElementById("lblMcProgress").textContent =
    mc.queue.length === 0
      ? "Tamamlandı! (40/40) 🎉"
      : `Kaldığın Yer: ${mc.solvedCardIds.length}/40 Tamamlandı (Kuyrukta ${mc.queue.length} soru)`;

  document.getElementById("lblHmProgress").textContent =
    hm.queue.length === 0
      ? "Tamamlandı! (40/40) 🎉"
      : `Kaldığın Yer: ${hm.solvedCardIds.length}/40 Tamamlandı (Kuyrukta ${hm.queue.length} soru)`;
}

function shuffleArray(arr) {
  const copy = [...arr];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

function loadOrCreateSession(gameMode, forceNew) {
  const key = gameMode === "multiple_choice" ? STORAGE_KEYS.stateMc : STORAGE_KEYS.stateHm;
  if (!forceNew) {
    try {
      const raw = localStorage.getItem(key);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (parsed && Array.isArray(parsed.queue)) {
          return parsed;
        }
      }
    } catch { }
  }

  const allIds = allCards.map(c => c.Id);
  const freshState = {
    gameMode,
    queue: shuffleArray(allIds),
    solvedCardIds: [],
    repeatedOnceCardIds: [],
    sessionScore: 0,
    currentStreak: 0
  };
  saveSession(freshState);
  return freshState;
}

function saveSession(state) {
  const key = state.gameMode === "multiple_choice" ? STORAGE_KEYS.stateMc : STORAGE_KEYS.stateHm;
  localStorage.setItem(key, JSON.stringify(state));
}

/**
 * Tekrar Kuyruk Algoritması:
 * - Doğru cevap: Kart, mevcut sıradan 8 soru sonrasına (oturum başına en fazla 1 tekrar) eklenir.
 * - Yanlış cevap: 0 puan. Kart, mevcut sıradan 4 soru sonrasına (kalan < 4 ise en sona) tekrar eklenir.
 */
function advanceQueueOnAnswer(state, cardId, isCorrect, pointsEarned) {
  if (state.queue.length > 0 && state.queue[0] === cardId) {
    state.queue.shift();
  } else {
    const idx = state.queue.indexOf(cardId);
    if (idx !== -1) state.queue.splice(idx, 1);
  }

  if (isCorrect) {
    state.currentStreak = (state.currentStreak || 0) + 1;
    state.sessionScore = (state.sessionScore || 0) + pointsEarned;

    if (!state.solvedCardIds.includes(cardId)) {
      state.solvedCardIds.push(cardId);
    }

    if (!state.repeatedOnceCardIds.includes(cardId)) {
      state.repeatedOnceCardIds.push(cardId);
      const insertIdx = Math.min(8, state.queue.length);
      state.queue.splice(insertIdx, 0, cardId);
    }
  } else {
    state.currentStreak = 0;
    const insertIdx = state.queue.length < 4 ? state.queue.length : 4;
    state.queue.splice(insertIdx, 0, cardId);
  }

  saveSession(state);
}

function onResetAllSessionsFromMenu() {
  if (!confirm("Yerel oyun ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Supabase'deki toplam puanınız silinmez). Devam etmek istiyor musunuz?")) {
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
  if (!confirm("Çoktan seçmeli oyun ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Toplam puanınız korunur). Devam edilsin mi?")) {
    return;
  }
  startMultipleChoice(true);
}

function syncMcHeader() {
  document.getElementById("mcStreakBadge").textContent = `🔥 ${mcState ? mcState.currentStreak : 0} Seri`;
  document.getElementById("mcScoreBadge").textContent = `⭐ ${currentUser ? currentUser.totalScore || 0 : 0}`;
  if (mcState) {
    document.getElementById("mcProgressText").textContent =
      `Çözülen: ${mcState.solvedCardIds.length}/40 • Kuyruk: ${mcState.queue.length}`;
  }
}

function loadNextMcCard() {
  stopMcTimer();
  mcLocked = false;

  const feedbackBox = document.getElementById("mcFeedbackBox");
  feedbackBox.classList.add("hidden");

  syncMcHeader();

  if (!mcState || mcState.queue.length === 0) {
    document.getElementById("mcCompletedBox").classList.remove("hidden");
    document.getElementById("mcQuestionArea").classList.add("hidden");
    return;
  }

  document.getElementById("mcCompletedBox").classList.add("hidden");
  document.getElementById("mcQuestionArea").classList.remove("hidden");

  const nextId = mcState.queue[0];
  mcCurrentCard = allCards.find(c => c.Id === nextId) || allCards[0];

  document.getElementById("mcCardImage").src = `/cards/${mcCurrentCard.ImageFile}`;
  document.getElementById("mcEnglishText").textContent = mcCurrentCard.English;

  // 1 doğru + 3 yanlış şık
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

  showFeedback("mcFeedbackBox", `⏰ Süre Doldu (30 sn)! Doğrusu: ${mcCurrentCard.Turkish}`, false);
  triggerShake("mcCardBox");

  advanceQueueOnAnswer(mcState, mcCurrentCard.Id, false, 0);
  syncMcHeader();
  await supabaseRecordAnswerAndScore(mcCurrentCard.Id, "multiple_choice", false, 0, 0);
  syncMcHeader();

  setTimeout(() => loadNextMcCard(), 1700);
}

async function onSelectMcOption(clickedBtn, option) {
  if (mcLocked || !mcCurrentCard || !mcState) return;
  mcLocked = true;
  stopMcTimer();

  const allBtns = document.querySelectorAll("#mcOptionsContainer .option-btn");
  allBtns.forEach(b => (b.disabled = true));

  if (option.isCorrect) {
    clickedBtn.classList.add("opt-correct");
    showFeedback("mcFeedbackBox", "Harika! Doğru Cevap (+10 Puan) 🎉", true);
    if (navigator.vibrate) {
      try { navigator.vibrate(70); } catch { }
    }
  } else {
    clickedBtn.classList.add("opt-wrong");
    allBtns.forEach(b => {
      if (b.dataset.correct === "1") b.classList.add("opt-correct");
    });
    showFeedback("mcFeedbackBox", `Yanlış! Doğrusu: ${mcCurrentCard.Turkish}`, false);
    triggerShake("mcCardBox");
  }

  const pts = option.isCorrect ? 10 : 0;
  advanceQueueOnAnswer(mcState, mcCurrentCard.Id, option.isCorrect, pts);
  syncMcHeader();
  await supabaseRecordAnswerAndScore(mcCurrentCard.Id, "multiple_choice", option.isCorrect, 0, pts);
  syncMcHeader();

  setTimeout(() => loadNextMcCard(), option.isCorrect ? 950 : 1550);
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
  if (!confirm("Harf tahmin oyunu ilerlemeniz sıfırlanacak ve 40 kart yeniden karıştırılacak (Toplam puanınız korunur). Devam edilsin mi?")) {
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
    document.getElementById("hmProgressText").textContent =
      `Çözülen: ${hmState.solvedCardIds.length}/40 • Kuyruk: ${hmState.queue.length}`;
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

  if (!hmState || hmState.queue.length === 0) {
    document.getElementById("hmCompletedBox").classList.remove("hidden");
    document.getElementById("hmQuestionArea").classList.add("hidden");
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

/**
 * Sınırsız Yardım / Cevabı Gör Butonu:
 * Ekranı ve A-Z klavyesini KİLİTLEMEYEN bilgi bandında 4 saniye görünür ve otomatik kaybolur.
 * Her basışta hintCount 1 artar, kazanılacak puan Math.max(1, 10 - hintCount) olur.
 */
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

      const earnedPoints = Math.max(1, 10 - hmHintCount);
      showFeedback("hmFeedbackBox", `Harika! Doğru Tamamladın (+${earnedPoints} Puan) 🎉`, true);
      if (navigator.vibrate) {
        try { navigator.vibrate(80); } catch { }
      }

      advanceQueueOnAnswer(hmState, hmCurrentCard.Id, true, earnedPoints);
      syncHmHeader();
      await supabaseRecordAnswerAndScore(hmCurrentCard.Id, "hangman", true, hmHintCount, earnedPoints);
      syncHmHeader();

      setTimeout(() => loadNextHmCard(), 1150);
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

      renderHmMaskedWord(true);
      showFeedback("hmFeedbackBox", `Kalpler Bitti! Doğru Cevap: ${hmCurrentCard.English}`, false);

      advanceQueueOnAnswer(hmState, hmCurrentCard.Id, false, 0);
      syncHmHeader();
      await supabaseRecordAnswerAndScore(hmCurrentCard.Id, "hangman", false, hmHintCount, 0);
      syncHmHeader();

      setTimeout(() => loadNextHmCard(), 2000);
    }
  }
}

async function onHmTimeout() {
  if (hmLocked || !hmCurrentCard || !hmState) return;
  hmLocked = true;
  clearHmHintBanner();

  renderHmMaskedWord(true);
  showFeedback("hmFeedbackBox", `⏰ Süre Doldu (90 sn)! Doğru Cevap: ${hmCurrentCard.English}`, false);
  triggerShake("hmCardBox");

  advanceQueueOnAnswer(hmState, hmCurrentCard.Id, false, 0);
  syncHmHeader();
  await supabaseRecordAnswerAndScore(hmCurrentCard.Id, "hangman", false, hmHintCount, 0);
  syncHmHeader();

  setTimeout(() => loadNextHmCard(), 2000);
}

function showFeedback(boxId, message, isSuccess) {
  const box = document.getElementById(boxId);
  box.textContent = message;
  box.style.borderColor = isSuccess ? "#15803D" : "#DC2626";
  box.style.color = isSuccess ? "#15803D" : "#DC2626";
  box.classList.remove("hidden");
}

// ==================== FAZ 4: LİDERLİK TABLOSU ====================

async function showLeaderboardView() {
  showView("view-leaderboard");
  await loadLeaderboardData();
}

async function loadLeaderboardData() {
  const listEl = document.getElementById("lbList");
  const rankSummaryEl = document.getElementById("lblMyRankSummary");
  const warnEl = document.getElementById("lbWarningBanner");

  listEl.innerHTML = `<div class="progress-caption" style="padding:18px;">⏳ Puan tablosu yükleniyor...</div>`;
  warnEl.classList.add("hidden");

  let users = [];
  try {
    const res = await fetch(`${APP_CONFIG.supabaseUrl}/rest/v1/users?select=id,nickname,correct_count,wrong_count,total_score&order=total_score.desc`, {
      headers: supabaseHeaders(false)
    });
    if (!res.ok) throw new Error(`HTTP ${res.status}`);
    users = await res.json();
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

  // Mevcut kullanıcı listede henüz yoksa ekle
  if (currentUser && !users.some(u => u.id === currentUser.id)) {
    users.push({
      id: currentUser.id,
      nickname: currentUser.nickname,
      correct_count: currentUser.correctCount || 0,
      wrong_count: currentUser.wrongCount || 0,
      total_score: currentUser.totalScore || 0
    });
    users.sort((a, b) => (b.total_score || 0) - (a.total_score || 0));
  }

  listEl.innerHTML = "";
  let myRank = 0;

  users.forEach((u, idx) => {
    const rank = idx + 1;
    const isMe = currentUser && u.id === currentUser.id;
    if (isMe) myRank = rank;

    const medal = rank === 1 ? "🥇 1" : rank === 2 ? "🥈 2" : rank === 3 ? "🥉 3" : `#${rank}`;
    const row = document.createElement("div");
    row.className = `lb-row${isMe ? " lb-me" : ""}`;

    const nickDisplay = (u.nickname || "Öğrenci") + (isMe ? " (Sen)" : "");
    row.innerHTML = `
      <div class="lb-left">
        <div class="lb-rank">${medal}</div>
        <div>
          <div class="lb-nick">${escapeHtml(nickDisplay)}</div>
          <div class="lb-stats">✅ ${u.correct_count || 0} Doğru  •  ❌ ${u.wrong_count || 0} Yanlış</div>
        </div>
      </div>
      <div class="lb-score-badge">⭐ ${u.total_score || 0}</div>
    `;
    listEl.appendChild(row);
  });

  rankSummaryEl.textContent = myRank > 0
    ? `Sıralamanız: ${myRank} / ${users.length}`
    : `Toplam Oyuncu: ${users.length}`;
}

function escapeHtml(str) {
  return String(str)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}
