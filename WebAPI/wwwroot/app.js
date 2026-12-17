const state = {
  centers: [],
  categories: [],
  favorites: new Set(JSON.parse(localStorage.getItem("ilm-favorites") || "[]")),
  user: null,
  age: "",
  pendingLeadCenterId: null
};

document.addEventListener("error", event => {
  const image = event.target;
  if (!(image instanceof HTMLImageElement)) return;
  const container = image.closest(".card-image");
  if (!container) return;
  image.alt = "";
  container.classList.add("image-unavailable");
}, true);

function pluralCenters(n) {
  const count = Number(n) || 0, mod10 = count % 10, mod100 = count % 100;
  const word = mod10 === 1 && mod100 !== 11 ? "центр" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "центра" : "центров";
  return `${count} ${word}`;
}

function escapeHtml(value) {
  return String(value == null ? "" : value).replace(/[&<>"']/g, character => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;"
  })[character]);
}

async function fetchJson(url) {
  const response = await fetch(url);
  if (!response.ok) throw new Error("Ошибка загрузки");
  return response.json();
}

function iconForCategory(name) {
  const value = name.toLowerCase();
  if (value.includes("англий")) return "language";
  if (value.includes("матем")) return "calculate";
  if (value.includes("футбол")) return "sports_soccer";
  if (value.includes("плав")) return "pool";
  if (value.includes("программ")) return "code";
  if (value.includes("нцт")) return "school";
  if (value.includes("рис")) return "palette";
  if (value.includes("шах")) return "chess";
  return "category";
}

function renderCategories() {
  const grid = document.getElementById("categories-grid");
  grid.innerHTML = state.categories.map(category => `
    <button class="category-card" data-category="${escapeHtml(category.name)}">
      <span class="category-icon"><span class="material-symbols-rounded">${escapeHtml(category.icon)}</span></span>
      <span><strong>${escapeHtml(category.name)}</strong><small>${pluralCenters(category.count || 0)}</small></span>
    </button>
  `).join("");
  document.getElementById("category-list").innerHTML =
    state.categories.map(category => `<option value="${escapeHtml(window.ilmPreferences.translate(category.name))}">`).join("");
}

function renderCollections() {
  const collections = [
    ["БЕСПЛАТНО", "Бесплатный пробный урок", "volunteer_activism"],
    ["ВЫГОДНО", "Скидка до 20%", "sell"],
    ["НЦТ", "Подготовка к государственным экзаменам", "school"],
    ["СПОРТ", "Секции для девочек и мальчиков", "sports_soccer"]
  ];
  document.getElementById("collections-grid").innerHTML = collections.map(item => `
    <button class="collection-card" data-category="${item[1].includes("НЦТ") ? "Подготовка к НЦТ" : ""}">
      <small>${item[0]}</small><strong>${item[1]}</strong>
      <span class="material-symbols-rounded">${item[2]}</span>
    </button>
  `).join("");
}

function pluralReviews(count) {
  const mod10 = count % 10;
  const mod100 = count % 100;
  if (mod10 === 1 && mod100 !== 11) return "отзыв";
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return "отзыва";
  return "отзывов";
}

function ratingText(center) {
  const count = Number(center.reviews) || 0;
  return count
    ? `<strong>${escapeHtml(Number(center.rating).toFixed(1))}</strong><span>(${count} ${pluralReviews(count)})</span>`
    : `<span>Пока нет отзывов</span>`;
}

function renderCenters(centers = state.centers) {
  const grid = document.getElementById("centers-grid");
  if (!centers.length) {
    grid.innerHTML = `<p style="grid-column:1/-1;color:#77837c">По этим фильтрам пока ничего не найдено.</p>`;
    return;
  }
  grid.innerHTML = centers.map(center => `
    <article class="center-card">
      <div class="card-image ${center.image ? "" : "image-unavailable"}">
        ${center.image ? `<img src="${escapeHtml(center.image)}" alt="${escapeHtml(center.name)}" loading="lazy">` : ""}
        <span class="image-fallback" role="img" aria-label="Фото центра недоступно"><span class="material-symbols-rounded">school</span></span>
        <button class="favorite-button ${state.favorites.has(center.id) ? "active" : ""}" data-favorite="${escapeHtml(center.id)}" aria-label="В избранное">
          <span class="material-symbols-rounded">favorite</span>
        </button>
        <div class="badges">
          ${center.freeTrial ? `<span class="badge">Пробный урок 0 с.</span>` : ""}
          ${center.discount ? `<span class="badge white">−${escapeHtml(center.discount)}%</span>` : ""}
        </div>
      </div>
      <div class="card-body">
        <div class="card-title-row">
          <h3>${escapeHtml(center.name)}</h3>
          ${center.verified ? `<span class="verified" title="Проверенный центр"><span class="material-symbols-rounded">verified</span></span>` : ""}
        </div>
        <div class="rating"><span class="material-symbols-rounded">star</span>${ratingText(center)}</div>
        <p class="address"><span class="material-symbols-rounded">location_on</span>${escapeHtml([center.district, center.landmark].filter(Boolean).join(", "))}</p>
        <div class="course-line"><span>${escapeHtml(center.category)} · ${escapeHtml(center.age)}</span><strong>от ${escapeHtml(center.minPrice)} с.</strong></div>
        <div class="card-actions">
          <button class="primary-card-button" data-lead="${escapeHtml(center.id)}">Записаться</button>
          <button class="secondary-card-button" data-center="${escapeHtml(center.id)}">Подробнее</button>
        </div>
      </div>
    </article>
  `).join("");
  updateFavoriteCount();
}

function updateFavoriteCount() {
  document.getElementById("favorite-count").textContent = state.favorites.size;
  localStorage.setItem("ilm-favorites", JSON.stringify([...state.favorites]));
}

async function loadData() {
  try {
    [state.categories, state.centers] = await Promise.all([
      fetchJson("/api/categories"),
      fetchJson("/api/centers")
    ]);
  } catch (error) {
    console.error(error);
    renderCategories();
    renderCollections();
    document.getElementById("centers-grid").innerHTML =
      `<p class="error-state" style="grid-column:1/-1">Не удалось загрузить центры. Проверьте подключение и обновите страницу.</p>`;
    return;
  }
  renderCategories();
  renderCollections();
  renderCenters();
}

function openLeadModal(centerId, contact) {
  const center = state.centers.find(item => item.id === centerId);
  document.getElementById("lead-center-id").value = centerId || "";
  document.getElementById("lead-center-name").textContent = center ? center.name : "Заявка на пробный урок";
  document.getElementById("lead-name").value = contact?.fullName || "";
  document.getElementById("lead-phone").value = contact?.phone || "";
  document.getElementById("lead-form-view").hidden = false;
  document.getElementById("lead-success-view").hidden = true;
  document.getElementById("lead-modal").classList.add("open");
  document.getElementById("lead-modal").setAttribute("aria-hidden", "false");
  setTimeout(() => document.getElementById("lead-name").focus(), 100);
}

async function openLeadForCurrentUser(centerId) {
  if (!state.user) {
    try {
      const response = await fetch("/api/auth/me");
      if (response.ok)
        state.user = await response.json();
    } catch (error) {
      alert("Не удалось проверить вход. Попробуйте ещё раз.");
      return;
    }
  }
  if (!state.user) {
    state.pendingLeadCenterId = centerId;
    openAuthModal();
    const message = document.getElementById("auth-message");
    message.textContent = "Чтобы записаться на занятие, войдите или зарегистрируйтесь.";
    message.hidden = false;
    return;
  }

  if (state.user.role === "Student") {
    const response = await fetch("/api/student/parent-link-status");
    const status = response.ok ? await response.json() : null;
    if (!status?.linked) {
      alert("Сначала отправьте запрос родителю и дождитесь подтверждения.");
      window.location.assign("/dashboard.html");
      return;
    }
    openLeadModal(centerId, { fullName: status.parentName, phone: status.parentPhone });
    return;
  }

  if (state.user.role !== "Parent") {
    alert("Записаться могут родители и ученики, связанные с родителем.");
    return;
  }
  openLeadModal(centerId, state.user);
}

function closeLeadModal() {
  document.getElementById("lead-modal").classList.remove("open");
  document.getElementById("lead-modal").setAttribute("aria-hidden", "true");
}

document.addEventListener("click", async event => {
  const actionButton = event.target.closest("[data-action]");
  if (actionButton) {
    const action = actionButton.dataset.action;
    if (action === "catalog") document.getElementById("top-centers").scrollIntoView({ behavior: "smooth" });
    if (action === "home") window.scrollTo({ top: 0, behavior: "smooth" });
    if (action === "favorites") {
      const favorites = state.centers.filter(center => state.favorites.has(center.id));
      document.getElementById("top-centers").scrollIntoView({ behavior: "smooth" });
      renderCenters(favorites);
    }
  }

  const favoriteButton = event.target.closest("[data-favorite]");
  if (favoriteButton) {
    event.stopPropagation();
    const id = favoriteButton.dataset.favorite;
    state.favorites.has(id) ? state.favorites.delete(id) : state.favorites.add(id);
    updateFavoriteCount();
    favoriteButton.classList.toggle("active");
  }

  const leadButton = event.target.closest("[data-lead]");
  if (leadButton) await openLeadForCurrentUser(leadButton.dataset.lead);

  const centerButton = event.target.closest("[data-center]");
  if (centerButton) {
    window.location.href = `/center.html?id=${encodeURIComponent(centerButton.dataset.center)}`;
  }

  const categoryButton = event.target.closest("[data-category]");
  if (categoryButton && categoryButton.dataset.category) {
    document.getElementById("category-input").value = window.ilmPreferences.translate(categoryButton.dataset.category);
  }

  if (event.target.closest("[data-close-modal]")) closeLeadModal();
});

document.getElementById("lead-modal").addEventListener("click", event => {
  if (event.target === event.currentTarget) closeLeadModal();
});

function setAuthMode(mode) {
  const isRegister = mode === "register";
  document.getElementById("auth-name-field").hidden = !isRegister;
  document.getElementById("auth-role-field").hidden = !isRegister;
  document.getElementById("auth-details-field").hidden = !isRegister;
  document.getElementById("auth-birth-date").max = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);
  document.getElementById("auth-name").required = isRegister;
  document.getElementById("auth-title").textContent = isRegister ? "Создать аккаунт" : "Войти в аккаунт";
  document.getElementById("auth-submit").textContent = isRegister ? "Зарегистрироваться" : "Войти";
  document.getElementById("auth-password").autocomplete = isRegister ? "new-password" : "current-password";
  document.getElementById("auth-message").hidden = true;
  document.querySelectorAll("[data-auth-mode]").forEach(button => {
    button.classList.toggle("active", button.dataset.authMode === mode);
  });
  document.getElementById("auth-form").dataset.mode = mode;
}

function openAuthModal() {
  setAuthMode("login");
  document.getElementById("auth-modal").classList.add("open");
  document.getElementById("auth-modal").setAttribute("aria-hidden", "false");
}

function closeAuthModal() {
  document.getElementById("auth-modal").classList.remove("open");
  document.getElementById("auth-modal").setAttribute("aria-hidden", "true");
}

function updateAuthControls() {
  const loginButton = document.getElementById("login-button");
  loginButton.textContent = state.user ? "Выйти" : "Войти";
  loginButton.title = state.user ? `Выйти (${state.user.fullName})` : "Войти";
}

async function loadCurrentUser() {
  try {
    const response = await fetch("/api/auth/me");
    if (response.ok) {
      state.user = await response.json();
      updateAuthControls();
    }
  } catch (error) {
    console.error("Не удалось проверить сессию пользователя", error);
  }
}

document.getElementById("login-button").addEventListener("click", async () => {
  if (!state.user) {
    openAuthModal();
    return;
  }

  await fetch("/api/auth/logout", { method: "POST" });
  state.user = null;
  updateAuthControls();
});

document.querySelectorAll("[data-auth-mode]").forEach(button => {
  button.addEventListener("click", () => setAuthMode(button.dataset.authMode));
});

document.getElementById("auth-modal").addEventListener("click", event => {
  if (event.target === event.currentTarget || event.target.closest("[data-close-auth]"))
    closeAuthModal();
});

document.getElementById("auth-form").addEventListener("submit", async event => {
  event.preventDefault();
  const form = event.currentTarget;
  const mode = form.dataset.mode;
  const button = document.getElementById("auth-submit");
  const message = document.getElementById("auth-message");
  const isRegister = mode === "register";
  button.disabled = true;
  message.hidden = true;

  try {
    const response = await fetch(isRegister ? "/api/auth/register" : "/api/auth/login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        fullName: document.getElementById("auth-name").value,
        phone: document.getElementById("auth-phone").value,
        password: document.getElementById("auth-password").value,
        ...(isRegister ? {
          role: document.getElementById("auth-role").value,
          gender: document.getElementById("auth-gender").value || null,
          birthDate: document.getElementById("auth-birth-date").value || null
        } : {})
      })
    });
    const result = await response.json();
    if (!response.ok)
      throw new Error(result.message || "Не удалось выполнить вход");

    state.user = result;
    updateAuthControls();
    form.reset();
    closeAuthModal();
    if (state.pendingLeadCenterId) {
      const centerId = state.pendingLeadCenterId;
      state.pendingLeadCenterId = null;
      await openLeadForCurrentUser(centerId);
    } else {
      const returnTo = new URLSearchParams(window.location.search).get("return");
      window.location.assign(returnTo && returnTo.startsWith("/") && !returnTo.startsWith("//")
        ? returnTo
        : "/dashboard.html");
    }
  } catch (error) {
    message.textContent = error.message || "Ошибка соединения с сервером";
    message.hidden = false;
  } finally {
    button.disabled = false;
  }
});

document.getElementById("hero-search").addEventListener("submit", async event => {
  event.preventDefault();
  const params = new URLSearchParams();
  const category = window.ilmPreferences.toRussian(document.getElementById("category-input").value.trim());
  const district = document.getElementById("district-input").value.trim();
  if (category) params.set("category", category);
  if (district) params.set("district", district);
  if (state.age) params.set("age", state.age);
  const centers = await fetchJson(`/api/centers?${params}`);
  renderCenters(centers);
  document.getElementById("top-centers").scrollIntoView({ behavior: "smooth" });
});

document.getElementById("age-button").addEventListener("click", () => {
  const ages = ["Любой возраст", "3–5 лет", "6–9 лет", "10–13 лет", "14–17 лет"];
  const current = state.age ? ages.findIndex(age => age.startsWith(`${state.age}–`)) : 0;
  const next = ages[(current + 1) % ages.length];
  window.ilmPreferences.setText(document.getElementById("age-label"), next);
  state.age = next === "Любой возраст" ? "" : next.split("–")[0];
});

function formatPhoneInput(input) {
  let digits = input.value.replace(/\D/g, "").slice(-12);
  if (digits.length > 0 && !digits.startsWith("992"))
    digits = digits.length <= 9 ? `992${digits}` : digits.slice(-12);
  let formatted = "+992";
  if (digits.length > 3) formatted += ` (${digits.slice(3, 5)})`;
  if (digits.length > 5) formatted += ` ${digits.slice(5, 8)}`;
  if (digits.length > 8) formatted += `-${digits.slice(8, 10)}`;
  if (digits.length > 10) formatted += `-${digits.slice(10, 12)}`;
  input.value = formatted;
}

document.querySelectorAll("#lead-phone, #auth-phone").forEach(input => {
  input.addEventListener("input", () => formatPhoneInput(input));
});

document.getElementById("lead-form").addEventListener("submit", async event => {
  event.preventDefault();
  const submitButton = event.currentTarget.querySelector("button[type=submit]");
  submitButton.disabled = true;
  submitButton.textContent = "Отправляем...";
  const centerId = document.getElementById("lead-center-id").value;
  const center = state.centers.find(item => item.id === centerId);
  try {
    const result = await fetch("/api/leads", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        centerId,
        course: document.getElementById("lead-course").value,
        parentName: document.getElementById("lead-name").value,
        childAge: Number(document.getElementById("lead-age").value),
        phone: document.getElementById("lead-phone").value,
        comment: document.getElementById("lead-comment").value
      })
    }).then(async response => {
      const body = await response.json().catch(() => null);
      if (!response.ok) throw new Error(body?.message || "Не удалось отправить заявку. Проверьте данные.");
      return body;
    });
    document.getElementById("lead-form-view").hidden = true;
    document.getElementById("lead-success-view").hidden = false;
    document.getElementById("promo-code").textContent = result.promoCode;
    // Кнопка WhatsApp ведёт на реальный номер центра; если центр его не указал — кнопки нет.
    const whatsapp = document.getElementById("whatsapp-link");
    const centerPhone = String(center?.phone || "").replace(/\D/g, "");
    whatsapp.hidden = !centerPhone;
    if (centerPhone) {
      const text = encodeURIComponent(`Здравствуйте! Я записался(ась) через ILM на пробный урок. Мой промокод: ${result.promoCode}`);
      whatsapp.href = `https://wa.me/${centerPhone}?text=${text}`;
    }
  } catch (error) {
    alert(error.message);
  } finally {
    submitButton.disabled = false;
    submitButton.innerHTML = `Получить промокод <span class="material-symbols-rounded">arrow_forward</span>`;
  }
});

document.getElementById("copy-code").addEventListener("click", async event => {
  const button = event.currentTarget;
  const code = document.getElementById("promo-code").textContent;
  try {
    await navigator.clipboard.writeText(code);
    button.innerHTML = `<span class="material-symbols-rounded">check</span> Скопировано`;
  } catch (error) {
    button.textContent = "Скопируйте код вручную";
  }
});

loadData();
loadCurrentUser();
if (new URLSearchParams(window.location.search).get("login") === "1") openAuthModal();
