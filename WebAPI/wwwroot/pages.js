const pageName = document.body.dataset.page;
const pageContent = document.getElementById("page-content");
const favoriteKey = "ilm-favorites";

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

function readFavorites() {
  try {
    const saved = JSON.parse(localStorage.getItem(favoriteKey) || "[]");
    return new Set(Array.isArray(saved) ? saved.map(String) : []);
  } catch (error) {
    console.error("Не удалось прочитать избранное", error);
    return new Set();
  }
}

let favorites = readFavorites();
let categories = [];
let centers = [];

document.addEventListener("error", event => {
  const image = event.target;
  if (!(image instanceof HTMLImageElement)) return;
  const container = image.closest(".card-image, .detail-cover");
  if (!container) return;
  image.alt = "";
  container.classList.add("image-unavailable");
}, true);

async function fetchJson(url, options) {
  const response = await fetch(url, options);
  if (!response.ok) {
    const detail = await response.text();
    let message = detail;
    try {
      message = JSON.parse(detail)?.message || detail;
    } catch {
      // ответ не JSON — показываем как есть
    }
    const error = new Error(message || `Ошибка запроса (${response.status})`);
    error.status = response.status;
    throw error;
  }
  return response.status === 204 ? null : response.json();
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

function whatsappLink(phone, text) {
  const digits = String(phone || "").replace(/\D/g, "");
  return digits ? `https://wa.me/${digits}${text ? `?text=${encodeURIComponent(text)}` : ""}` : "";
}

function icon(name) {
  return `<span class="material-symbols-rounded" aria-hidden="true">${escapeHtml(name)}</span>`;
}

function renderShell() {
  const currentPage = pageName === "center" ? "catalog" : pageName;
  document.getElementById("site-header").innerHTML = `
    <div class="header">
      <div class="header-inner container">
        <a class="brand" href="/" aria-label="ILM — главная">
          <span class="brand-mark">${icon("auto_stories")}</span><span>ILM</span>
        </a>
        <nav class="desktop-nav" aria-label="Главная навигация">
          <a class="nav-link ${currentPage === "catalog" ? "current" : ""}" href="/catalog.html">Каталог</a>
          <a class="nav-link ${currentPage === "categories" ? "current" : ""}" href="/categories.html">Категории</a>
          <a class="nav-link ${currentPage === "map" ? "current" : ""}" href="/map.html">Карта</a>
          <a class="nav-link ${currentPage === "offers" ? "current" : ""}" href="/offers.html">Акции</a>
          <a class="nav-link" href="/#business">Для центров</a>
        </nav>
        <div class="header-actions">
          <span class="city-button">${icon("location_on")}<span>Душанбе</span></span>
          <a class="icon-button" href="/favorites.html" aria-label="Избранное">
            ${icon("favorite")}<span class="counter" id="favorite-count">${favorites.size}</span>
          </a>
          <a class="login-button page-login" href="/profile.html">Профиль</a>
        </div>
      </div>
    </div>`;
  document.getElementById("site-footer").innerHTML = `
    <div class="footer page-footer">
      <div class="footer-inner container">
        <a class="brand" href="/"><span class="brand-mark">${icon("auto_stories")}</span><span>ILM</span></a>
        <p>© 2026 ILM. Учёба начинается здесь.</p>
        <div class="footer-links">
          <a href="/#how">О проекте</a><a href="/#business">Контакты</a><a href="/#business">Для центров</a>
        </div>
      </div>
    </div>`;
  document.getElementById("site-bottom-nav").innerHTML = `
    <a class="${currentPage === "home" ? "active" : ""}" href="/">${icon("home")}<span>Главная</span></a>
    <a class="${currentPage === "catalog" ? "active" : ""}" href="/catalog.html">${icon("grid_view")}<span>Каталог</span></a>
    <a class="${currentPage === "map" ? "active" : ""}" href="/map.html">${icon("map")}<span>Карта</span></a>
    <a class="${currentPage === "favorites" ? "active" : ""}" href="/favorites.html">${icon("favorite")}<span>Избранное</span></a>
    <a class="${currentPage === "profile" ? "active" : ""}" href="/profile.html">${icon("person")}<span>Профиль</span></a>`;
}

function renderHeading(kicker, title, description) {
  return `<div class="page-heading">
    <span class="section-kicker">${escapeHtml(kicker)}</span>
    <h1>${escapeHtml(title)}</h1>
    <p>${escapeHtml(description)}</p>
  </div>`;
}

function centerCard(center) {
  const id = String(center.id);
  const saved = favorites.has(id);
  const image = center.image || "";
  const address = [center.district, center.landmark].filter(Boolean).join(", ");
  return `<article class="center-card">
    <a class="card-image ${image ? "" : "image-unavailable"}" href="/center.html?id=${encodeURIComponent(id)}" aria-label="Подробнее о ${escapeHtml(center.name)}">
      ${image ? `<img src="${escapeHtml(image)}" alt="${escapeHtml(center.name)}" loading="lazy">` : ""}
      <span class="image-fallback" role="img" aria-label="Фото центра недоступно">${icon("school")}</span>
      <span class="badges">
        ${center.freeTrial ? `<span class="badge">Пробный урок 0 с.</span>` : ""}
        ${center.discount ? `<span class="badge white">−${escapeHtml(center.discount)}%</span>` : ""}
      </span>
    </a>
    <button class="favorite-button ${saved ? "active" : ""}" data-favorite="${escapeHtml(id)}" aria-label="${saved ? "Убрать из" : "Добавить в"} избранное">
      ${icon("favorite")}
    </button>
    <div class="card-body">
      <div class="card-title-row">
        <h3>${escapeHtml(center.name)}</h3>
        ${center.verified ? `<span class="verified" title="Проверенный центр">${icon("verified")}</span>` : ""}
      </div>
      <div class="rating">${icon("star")}${ratingText(center)}</div>
      <p class="address">${icon("location_on")}${escapeHtml(address || "Душанбе")}</p>
      <div class="course-line"><span>${escapeHtml(center.category)}${center.age ? ` · ${escapeHtml(center.age)}` : ""}</span><strong>от ${escapeHtml(center.minPrice)} с.</strong></div>
      <div class="card-actions">
        <a class="primary-card-button" href="/center.html?id=${encodeURIComponent(id)}#booking">Записаться</a>
        <a class="secondary-card-button" href="/center.html?id=${encodeURIComponent(id)}">Подробнее</a>
      </div>
    </div>
  </article>`;
}

function renderCentersGrid(items, emptyMessage) {
  return items.length
    ? `<div class="centers-grid">${items.map(centerCard).join("")}</div>`
    : `<div class="empty-state">${icon("search_off")}<p>${escapeHtml(emptyMessage)}</p><a class="empty-link" href="/catalog.html">Перейти в каталог</a></div>`;
}

function updateFavoriteCount() {
  const counter = document.getElementById("favorite-count");
  if (counter) counter.textContent = favorites.size;
}

function toggleFavorite(id) {
  if (favorites.has(id)) favorites.delete(id);
  else favorites.add(id);
  localStorage.setItem(favoriteKey, JSON.stringify([...favorites]));
  updateFavoriteCount();
}

async function loadCategories() {
  categories = await fetchJson("/api/categories");
}

async function loadCenters(query) {
  const url = query ? `/api/centers?${query}` : "/api/centers";
  centers = await fetchJson(url);
}

function renderCategoryPage() {
  pageContent.innerHTML = `${renderHeading("НАЙДИТЕ СВОЁ", "Направления занятий", "Выберите интерес ребёнка и посмотрите подходящие центры Душанбе.")}
    <section class="page-section">
      <div class="page-category-grid">${categories.map(category => `
        <a class="category-card" href="/catalog.html?category=${encodeURIComponent(category.name)}">
          <span class="category-icon">${icon(category.icon || "category")}</span>
          <span><strong>${escapeHtml(category.name)}</strong><small>${pluralCenters(category.count || 0)}</small></span>
          ${icon("arrow_forward")}
        </a>`).join("")}</div>
    </section>
    <section class="page-section compact-section">
      <div class="section-heading"><div><span class="section-kicker">ПОПУЛЯРНОЕ</span><h2>Подборки для вас</h2></div></div>
      <div class="page-offer-links">
        <a href="/offers.html">${icon("volunteer_activism")}<span><strong>Бесплатный пробный урок</strong><small>Попробуйте перед записью</small></span>${icon("arrow_forward")}</a>
        <a href="/offers.html">${icon("sell")}<span><strong>Скидки и предложения</strong><small>Найдите выгодные занятия</small></span>${icon("arrow_forward")}</a>
      </div>
    </section>`;
}

function renderCatalogPage() {
  const params = new URLSearchParams(window.location.search);
  const selectedCategory = params.get("category") || "";
  const selectedDistrict = params.get("district") || "";
  const preferences = window.ilmPreferences.getSettings();
  centers = sortCenters(centers, preferences.sortOrder);
  const districts = [...new Set(centers.map(center => center.district).filter(Boolean))].sort();
  pageContent.innerHTML = `${renderHeading("КАТАЛОГ ILM", "Занятия для каждого ребёнка", "Сравните учебные центры, условия и цены — и выберите подходящее.")}
    <form class="catalog-filters" id="catalog-filters">
      <label>Направление<select name="category"><option value="">Все направления</option>${categories.map(category => `<option value="${escapeHtml(category.name)}" ${category.name === selectedCategory ? "selected" : ""}>${escapeHtml(category.name)}</option>`).join("")}</select></label>
      <label>Район<select name="district"><option value="">Весь Душанбе</option>${districts.map(district => `<option value="${escapeHtml(district)}" ${district === selectedDistrict ? "selected" : ""}>${escapeHtml(district)}</option>`).join("")}</select></label>
      <label>Возраст от<input name="age" type="number" min="1" max="18" inputmode="numeric" placeholder="Например, 7" value="${escapeHtml(params.get("age") || "")}"></label>
      <label>Сортировка<select id="catalog-sort">
        <option value="rating" ${preferences.sortOrder === "rating" ? "selected" : ""}>По рейтингу</option>
        <option value="price" ${preferences.sortOrder === "price" ? "selected" : ""}>Сначала дешевле</option>
        <option value="name" ${preferences.sortOrder === "name" ? "selected" : ""}>По названию</option>
      </select></label>
      <button class="filter-button" type="submit">${icon("search")} Найти</button>
    </form>
    <section class="page-section catalog-results">
      <div class="section-heading"><div><span class="section-kicker">ВЫБИРАЙТЕ СВОЁ</span><h2>Учебные центры</h2></div><span class="result-count" id="result-count">${pluralCenters(centers.length)}</span></div>
      <div id="catalog-grid">${renderCentersGrid(centers, "По вашему запросу ничего не найдено.")}</div>
    </section>`;
  document.getElementById("catalog-filters").addEventListener("submit", async event => {
    event.preventDefault();
    const formData = new FormData(event.currentTarget);
    const query = new URLSearchParams();
    for (const key of ["category", "district", "age"]) {
      const value = String(formData.get(key) || "").trim();
      if (value) query.set(key, value);
    }
    const nextUrl = query.toString() ? `/catalog.html?${query}` : "/catalog.html";
    history.replaceState(null, "", nextUrl);
    const grid = document.getElementById("catalog-grid");
    grid.innerHTML = `<p class="loading-state">Загружаем занятия…</p>`;
    try {
      await loadCenters(query.toString());
      centers = sortCenters(centers, document.getElementById("catalog-sort").value);
      grid.innerHTML = renderCentersGrid(centers, "По вашему запросу ничего не найдено.");
      document.getElementById("result-count").textContent = pluralCenters(centers.length);
    } catch (error) {
      grid.innerHTML = `<p class="error-state">${escapeHtml(error.message)}. Обновите страницу и попробуйте снова.</p>`;
    }
  });
  document.getElementById("catalog-sort").addEventListener("change", event => {
    const sortOrder = event.currentTarget.value;
    if (!window.ilmPreferences.update({ sortOrder })) {
      const grid = document.getElementById("catalog-grid");
      grid.insertAdjacentHTML("beforebegin", `<p class="error-state">Не удалось сохранить сортировку в браузере.</p>`);
    }
    centers = sortCenters(centers, sortOrder);
    document.getElementById("catalog-grid").innerHTML = renderCentersGrid(centers, "По вашему запросу ничего не найдено.");
  });
}

function sortCenters(items, order) {
  return [...items].sort((first, second) => {
    if (order === "price") return Number(first.minPrice || 0) - Number(second.minPrice || 0);
    if (order === "name") return String(first.name || "").localeCompare(String(second.name || ""), "ru");
    return Number(second.rating || 0) - Number(first.rating || 0);
  });
}

function renderOffersPage() {
  const offers = centers.filter(center => center.freeTrial || Number(center.discount) > 0);
  pageContent.innerHTML = `${renderHeading("СПЕЦИАЛЬНЫЕ ПРЕДЛОЖЕНИЯ", "Попробуйте и выберите", "Центры с бесплатными пробными занятиями и актуальными скидками.")}
    <section class="page-section">
      <div class="offer-intro"><span class="offer-icon">${icon("redeem")}</span><div><h2>Начните без риска</h2><p>Запросите занятие на странице центра и получите промокод для записи.</p></div></div>
      ${renderCentersGrid(offers, "Сейчас предложений нет. Посмотрите все занятия в каталоге.")}
    </section>`;
}

function renderFavoritesPage() {
  const savedCenters = centers.filter(center => favorites.has(String(center.id)));
  pageContent.innerHTML = `${renderHeading("ВАШ ВЫБОР", "Избранные центры", "Сохранённые варианты доступны здесь на этом устройстве.")}
    <section class="page-section">${renderCentersGrid(savedCenters, "Пока ничего не сохранено. Нажмите на сердечко в карточке центра, чтобы добавить его сюда.")}</section>`;
}

function reviewStars(rating) {
  return `<span class="review-stars" aria-label="Оценка ${rating} из 5">${"★".repeat(rating)}<span>${"★".repeat(5 - rating)}</span></span>`;
}

async function loadReviews(center) {
  const list = document.getElementById("reviews-list");
  const formSlot = document.getElementById("review-form-slot");
  if (!list || !formSlot) return;
  try {
    const data = await fetchJson(`/api/centers/${encodeURIComponent(center.id)}/reviews`);
    const mine = data.items.find(item => item.mine);
    list.innerHTML = data.items.length
      ? data.items.map(item => `<article class="review-card">
          <div class="review-card-head"><strong>${escapeHtml(item.author)}</strong>${reviewStars(item.rating)}
            <small>${escapeHtml(new Date(item.createdAt).toLocaleDateString())}</small></div>
          ${item.text ? `<p>${escapeHtml(item.text)}</p>` : ""}
        </article>`).join("")
      : `<p class="dashboard-empty">Отзывов пока нет. Их могут оставить родители, которые записывались в этот центр.</p>`;
    formSlot.innerHTML = data.canReview ? `<form class="review-form" id="review-form">
        <label>Ваша оценка
          <select name="rating" required>${[5, 4, 3, 2, 1].map(value =>
            `<option value="${value}" ${mine?.rating === value ? "selected" : ""}>${"★".repeat(value)} ${value}</option>`).join("")}
          </select>
        </label>
        <label>Отзыв <small>(необязательно)</small><textarea name="text" rows="3" maxlength="1000" placeholder="Что понравилось, что можно улучшить">${escapeHtml(mine?.text || "")}</textarea></label>
        <div class="card-actions">
          <button class="submit-button" type="submit">${mine ? "Обновить отзыв" : "Оставить отзыв"}</button>
          ${mine ? `<button class="secondary-card-button" type="button" id="review-delete">Удалить отзыв</button>` : ""}
        </div>
        <p class="form-feedback" id="review-feedback" role="status" aria-live="polite"></p>
      </form>` : "";
    const form = document.getElementById("review-form");
    if (!form) return;
    form.addEventListener("submit", async event => {
      event.preventDefault();
      const feedback = document.getElementById("review-feedback");
      const values = new FormData(form);
      try {
        const saved = await fetchJson(`/api/centers/${encodeURIComponent(center.id)}/reviews/mine`, {
          method: "PUT",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ rating: Number(values.get("rating")), text: values.get("text") })
        });
        center.rating = saved.centerRating;
        center.reviews = saved.centerReviews;
        await loadReviews(center);
      } catch (error) {
        feedback.className = "form-feedback error-feedback";
        feedback.textContent = error.message;
      }
    });
    document.getElementById("review-delete")?.addEventListener("click", async () => {
      await fetchJson(`/api/centers/${encodeURIComponent(center.id)}/reviews/mine`, { method: "DELETE" });
      await loadReviews(center);
    });
  } catch (error) {
    list.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
  }
}

function renderCenterPage() {
  const id = new URLSearchParams(window.location.search).get("id");
  const center = centers.find(item => String(item.id) === id);
  if (!center) {
    pageContent.innerHTML = `${renderHeading("ЦЕНТР НЕ НАЙДЕН", "Не удалось открыть страницу", "Проверьте ссылку или выберите центр из каталога.")}<a class="filter-button inline-button" href="/catalog.html">Открыть каталог</a>`;
    return;
  }
  document.title = window.ilmPreferences.translate(`${center.name} — ILM`);
  const address = [center.district, center.landmark].filter(Boolean).join(", ");
  pageContent.innerHTML = `
    <a class="back-link" href="/catalog.html">${icon("arrow_back")} Вернуться в каталог</a>
    <section class="center-detail">
      <div class="detail-cover ${center.image ? "" : "image-unavailable"}">
        ${center.image ? `<img src="${escapeHtml(center.image)}" alt="${escapeHtml(center.name)}">` : ""}
        <span class="image-fallback" role="img" aria-label="Фото центра недоступно">${icon("school")}</span>
      </div>
      <div class="detail-main">
        <div class="detail-title-row"><div><span class="section-kicker">${escapeHtml(center.category || "ЗАНЯТИЯ В ДУШАНБЕ")}</span><h1>${escapeHtml(center.name)}</h1></div>
          <button class="favorite-button detail-favorite ${favorites.has(String(center.id)) ? "active" : ""}" data-favorite="${escapeHtml(center.id)}" aria-label="Добавить в избранное">${icon("favorite")}</button>
        </div>
        <div class="detail-facts">
          <span>${icon("star")}${ratingText(center)}</span>
          <span>${icon("location_on")}${escapeHtml(address || "Душанбе")}</span>
          ${center.age ? `<span>${icon("child_care")}Возраст: ${escapeHtml(center.age)}</span>` : ""}
          <span>${icon("payments")}от ${escapeHtml(center.minPrice)} с.</span>
        </div>
        <div class="detail-tags">${center.verified ? `<span class="detail-tag">${icon("verified")} Проверенный центр</span>` : ""}
          ${center.freeTrial ? `<span class="detail-tag">${icon("volunteer_activism")} Пробное занятие бесплатно</span>` : ""}
          ${center.discount ? `<span class="detail-tag">${icon("sell")} Скидка ${escapeHtml(center.discount)}%</span>` : ""}
        </div>
        <p class="detail-description">${escapeHtml(center.description || `Занятия по направлению «${center.category || "обучение"}» для детей в Душанбе. Оставьте заявку, чтобы узнать расписание и подробности.`)}</p>
        ${center.phone ? `<div class="detail-contacts">
          <a class="secondary-card-button" href="tel:${escapeHtml(center.phone)}">${icon("call")} ${escapeHtml(center.phone)}</a>
          <a class="messenger-button whatsapp" href="${escapeHtml(whatsappLink(center.phone, `Здравствуйте! Пишу с ILM по поводу занятий в «${center.name}».`))}" target="_blank" rel="noopener">${icon("chat")} WhatsApp</a>
        </div>` : ""}
      </div>
    </section>
    <section class="detail-booking" id="booking">
      <div><span class="section-kicker">ПЕРВОЕ ЗАНЯТИЕ</span><h2>Запишитесь на пробный урок</h2><p>Оставьте контакты — центр свяжется с вами и поможет выбрать удобное время.</p></div>
      <form class="booking-form" id="booking-form">
        <label>Ваше имя<input name="parentName" autocomplete="name" required maxlength="120" placeholder="Как к вам обращаться"></label>
        <div class="booking-row">
          <label>Телефон<input name="phone" type="tel" autocomplete="tel" required maxlength="30" placeholder="+992 90 000 00 00"></label>
          <label>Возраст ребёнка<input name="childAge" type="number" min="1" max="18" required placeholder="Лет"></label>
        </div>
        <label>Комментарий <small>(необязательно)</small><textarea name="comment" rows="3" maxlength="500" placeholder="Удобное время или вопрос"></textarea></label>
        <button class="submit-button" type="submit">Отправить заявку ${icon("arrow_forward")}</button>
        <p class="form-feedback" id="booking-feedback" role="status" aria-live="polite"></p>
      </form>
    </section>
    <section class="detail-reviews" id="reviews">
      <div class="detail-reviews-head"><div><span class="section-kicker">ОТЗЫВЫ</span><h2>Что говорят родители</h2></div></div>
      <div id="review-form-slot"></div>
      <div id="reviews-list"><p class="loading-state">Загружаем отзывы…</p></div>
    </section>`;
  loadReviews(center);
  document.getElementById("booking-form").addEventListener("submit", async event => {
    event.preventDefault();
    const form = event.currentTarget;
    const button = form.querySelector("button[type=submit]");
    const feedback = document.getElementById("booking-feedback");
    const data = new FormData(form);
    button.disabled = true;
    feedback.className = "form-feedback";
    feedback.textContent = "Отправляем заявку…";
    try {
      const authResponse = await fetch("/api/auth/me");
      if (authResponse.status === 401) {
        const returnTo = `${window.location.pathname}${window.location.search}#booking`;
        window.location.assign(`/?login=1&return=${encodeURIComponent(returnTo)}`);
        return;
      }
      if (!authResponse.ok)
        throw new Error("Не удалось проверить аккаунт");
      const account = await authResponse.json();
      if (account.role !== "Parent" && account.role !== "Student") {
        feedback.className = "form-feedback error-feedback";
        feedback.textContent = "Записаться могут родители и ученики, связанные с родителем.";
        return;
      }
      if (account.role === "Student") {
        const linkStatus = await fetchJson("/api/student/parent-link-status");
        if (!linkStatus.linked) {
          feedback.className = "form-feedback error-feedback";
          feedback.innerHTML = `Сначала свяжите аккаунт с родителем. <a href="/dashboard.html">Открыть кабинет</a>`;
          return;
        }
      }
      const result = await fetchJson("/api/leads", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          centerId: center.id,
          course: center.category || "Пробное занятие",
          parentName: data.get("parentName"),
          childAge: Number(data.get("childAge")),
          phone: data.get("phone"),
          comment: data.get("comment")
        })
      });
      fetch("/api/auth/me").then(async response => {
        if (!response.ok) return;
        const account = await response.json();
        if (account.role === "Parent") {
          document.querySelector('#booking-form [name="parentName"]').value = account.fullName;
          document.querySelector('#booking-form [name="phone"]').value = account.phone;
        } else if (account.role === "Student") {
          const status = await fetchJson("/api/student/parent-link-status");
          if (status.linked) {
            document.querySelector('#booking-form [name="parentName"]').value = status.parentName || "";
            document.querySelector('#booking-form [name="phone"]').value = status.parentPhone || "";
          }
        }
      }).catch(error => console.error("Не удалось заполнить контакты заявки", error));
      feedback.className = "form-feedback success-feedback";
      feedback.textContent = `Заявка отправлена! Ваш промокод: ${result.promoCode}`;
      form.reset();
      loadReviews(center);
    } catch (error) {
      feedback.className = "form-feedback error-feedback";
      feedback.textContent = `Не удалось отправить заявку: ${error.message}`;
    } finally {
      button.disabled = false;
    }
  });
  if (window.location.hash === "#booking") {
    document.getElementById("booking").scrollIntoView({ behavior: "smooth" });
  }
}

function renderProfilePage() {
  const preferences = window.ilmPreferences.getSettings();
  pageContent.innerHTML = `${renderHeading("ILM PROFILE", "Настройки профиля", "Оформите ILM под себя: выберите фото, цвет, язык и удобный режим отображения.")}
    <section class="profile-layout">
      <div class="profile-card">
        <div class="profile-avatar-wrap">
          <div class="profile-avatar-preview" id="avatar-preview">${preferences.avatar ? `<img src="${escapeHtml(preferences.avatar)}" alt="Фото профиля">` : icon("person")}</div>
          <label class="avatar-upload-button" for="avatar-file">${icon("add_a_photo")} Загрузить фото</label>
          <input id="avatar-file" type="file" accept="image/*" hidden>
          <button class="remove-avatar-button" id="remove-avatar" type="button">Удалить фото</button>
        </div>
        <div class="account-status" id="account-status">Проверяем аккаунт…</div>
        <form class="account-details-form" id="account-details-form" hidden>
          <span class="section-kicker">ЛИЧНЫЕ ДАННЫЕ</span>
          <label class="profile-field">Имя и фамилия<input name="fullName" required maxlength="120" autocomplete="name"></label>
          <label class="profile-field">Пол
            <select name="gender"><option value="">Не указан</option><option value="Male">Мужской</option><option value="Female">Женский</option></select>
          </label>
          <label class="profile-field">Дата рождения<input name="birthDate" type="date"><small id="account-age"></small></label>
          <button class="submit-button" type="submit">Сохранить данные</button>
          <p class="form-feedback" id="account-details-feedback" role="status" aria-live="polite"></p>
        </form>
      </div>
      <form class="profile-settings" id="profile-form">
        <label class="profile-field">Имя для отображения
          <input id="display-name" maxlength="60" value="${escapeHtml(preferences.displayName)}" placeholder="Например, Ситора">
          <small>Это имя видно только в вашем браузере.</small>
        </label>
        <fieldset class="profile-fieldset">
          <legend>Цвет оформления</legend>
          <div class="theme-options">
            <button type="button" class="theme-choice theme-green ${preferences.theme === "green" ? "selected" : ""}" data-theme="green" aria-label="Зелёный"></button>
            <button type="button" class="theme-choice theme-blue ${preferences.theme === "blue" ? "selected" : ""}" data-theme="blue" aria-label="Синий"></button>
            <button type="button" class="theme-choice theme-rose ${preferences.theme === "rose" ? "selected" : ""}" data-theme="rose" aria-label="Розовый"></button>
            <button type="button" class="theme-choice theme-amber ${preferences.theme === "amber" ? "selected" : ""}" data-theme="amber" aria-label="Янтарный"></button>
            <button type="button" class="theme-choice theme-teal ${preferences.theme === "teal" ? "selected" : ""}" data-theme="teal" aria-label="Бирюзовый"></button>
            <button type="button" class="theme-choice theme-purple ${preferences.theme === "purple" ? "selected" : ""}" data-theme="purple" aria-label="Фиолетовый"></button>
            <button type="button" class="theme-choice theme-coral ${preferences.theme === "coral" ? "selected" : ""}" data-theme="coral" aria-label="Коралловый"></button>
            <button type="button" class="theme-choice theme-navy ${preferences.theme === "navy" ? "selected" : ""}" data-theme="navy" aria-label="Тёмно-синий"></button>
          </div>
        </fieldset>
        <label class="profile-field" for="profile-language">Язык интерфейса
          <select id="profile-language">
            <option value="ru" ${preferences.language === "ru" ? "selected" : ""}>Русский</option>
            <option value="tg" ${preferences.language === "tg" ? "selected" : ""}>Тоҷикӣ</option>
          </select>
        </label>
        <fieldset class="profile-fieldset additional-settings">
          <legend>Дополнительные настройки</legend>
          <label class="profile-field" for="profile-appearance">Внешний вид
            <select id="profile-appearance">
              <option value="system" ${preferences.appearance === "system" ? "selected" : ""}>Как в системе</option>
              <option value="light" ${preferences.appearance === "light" ? "selected" : ""}>Светлая</option>
              <option value="dark" ${preferences.appearance === "dark" ? "selected" : ""}>Тёмная</option>
            </select>
          </label>
          <label class="profile-field" for="profile-text-size">Размер текста
            <select id="profile-text-size">
              <option value="normal" ${preferences.textSize === "normal" ? "selected" : ""}>Обычный</option>
              <option value="large" ${preferences.textSize === "large" ? "selected" : ""}>Увеличенный</option>
            </select>
          </label>
          <label class="profile-field" for="profile-sort-order">Сортировка каталога
            <select id="profile-sort-order">
              <option value="rating" ${preferences.sortOrder === "rating" ? "selected" : ""}>По рейтингу</option>
              <option value="price" ${preferences.sortOrder === "price" ? "selected" : ""}>Сначала дешевле</option>
              <option value="name" ${preferences.sortOrder === "name" ? "selected" : ""}>По названию</option>
            </select>
            <small>Сортировка применяется к списку центров в каталоге.</small>
          </label>
          <label class="setting-toggle" for="profile-compact">
            <span><strong>Компактный каталог</strong><small>Карточки занимают меньше места.</small></span>
            <input id="profile-compact" type="checkbox" ${preferences.compact ? "checked" : ""}>
          </label>
          <label class="setting-toggle" for="profile-reduce-motion">
            <span><strong>Уменьшить анимацию</strong><small>Меньше движения и переходов на страницах.</small></span>
            <input id="profile-reduce-motion" type="checkbox" ${preferences.reduceMotion ? "checked" : ""}>
          </label>
        </fieldset>
        <button class="submit-button profile-save-button" type="submit">Сохранить настройки ${icon("check")}</button>
        <p class="form-feedback" id="profile-feedback" role="status" aria-live="polite"></p>
      </form>
    </section>`;

  let avatar = preferences.avatar;
  const feedback = document.getElementById("profile-feedback");
  const fileInput = document.getElementById("avatar-file");

  function showFeedback(message, isError) {
    feedback.textContent = message;
    feedback.className = `form-feedback ${isError ? "error-feedback" : "success-feedback"}`;
  }

  function savePreference(patch) {
    if (!window.ilmPreferences.update(patch)) {
      showFeedback("Не удалось сохранить настройку. Проверьте свободное место в браузере.", true);
      return false;
    }
    return true;
  }

  function updateAvatarPreview(source) {
    document.getElementById("avatar-preview").innerHTML = source
      ? `<img src="${escapeHtml(source)}" alt="Фото профиля">`
      : icon("person");
  }

  function compressImage(file) {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onerror = () => reject(new Error("Не удалось прочитать файл."));
      reader.onload = () => {
        const image = new Image();
        image.onerror = () => reject(new Error("Выберите корректное изображение."));
        image.onload = () => {
          const scale = Math.min(1, 320 / Math.max(image.width, image.height));
          const canvas = document.createElement("canvas");
          canvas.width = Math.max(1, Math.round(image.width * scale));
          canvas.height = Math.max(1, Math.round(image.height * scale));
          const context = canvas.getContext("2d");
          if (!context) {
            reject(new Error("Браузер не смог обработать изображение."));
            return;
          }
          context.drawImage(image, 0, 0, canvas.width, canvas.height);
          canvas.toBlob(blob => {
            if (!blob) {
              reject(new Error("Не удалось обработать изображение."));
              return;
            }
            const result = new FileReader();
            result.onerror = () => reject(new Error("Не удалось сохранить изображение."));
            result.onload = () => resolve(result.result);
            result.readAsDataURL(blob);
          }, "image/jpeg", 0.8);
        };
        image.src = reader.result;
      };
      reader.readAsDataURL(file);
    });
  }

  fileInput.addEventListener("change", async () => {
    const file = fileInput.files && fileInput.files[0];
    if (!file) return;
    if (!file.type.startsWith("image/")) {
      showFeedback("Выберите файл изображения.", true);
      fileInput.value = "";
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      showFeedback("Размер изображения должен быть меньше 5 МБ.", true);
      fileInput.value = "";
      return;
    }
    try {
      avatar = await compressImage(file);
      updateAvatarPreview(avatar);
      showFeedback("Фото готово. Нажмите «Сохранить настройки».", false);
    } catch (error) {
      showFeedback(error.message, true);
    }
  });

  document.getElementById("remove-avatar").addEventListener("click", () => {
    avatar = "";
    updateAvatarPreview("");
    fileInput.value = "";
  });

  document.querySelectorAll(".theme-choice[data-theme]").forEach(button => {
    button.addEventListener("click", () => {
      document.querySelectorAll(".theme-choice[data-theme]").forEach(choice => choice.classList.toggle("selected", choice === button));
      savePreference({ theme: button.dataset.theme });
    });
  });

  document.getElementById("profile-language").addEventListener("change", event => {
    savePreference({ language: event.currentTarget.value });
  });
  document.getElementById("profile-appearance").addEventListener("change", event => savePreference({ appearance: event.currentTarget.value }));
  document.getElementById("profile-text-size").addEventListener("change", event => savePreference({ textSize: event.currentTarget.value }));
  document.getElementById("profile-sort-order").addEventListener("change", event => savePreference({ sortOrder: event.currentTarget.value }));
  document.getElementById("profile-compact").addEventListener("change", event => savePreference({ compact: event.currentTarget.checked }));
  document.getElementById("profile-reduce-motion").addEventListener("change", event => savePreference({ reduceMotion: event.currentTarget.checked }));

  document.getElementById("profile-form").addEventListener("submit", event => {
    event.preventDefault();
    const saved = window.ilmPreferences.update({
      displayName: document.getElementById("display-name").value.trim(),
      avatar,
      appearance: document.getElementById("profile-appearance").value,
      textSize: document.getElementById("profile-text-size").value,
      sortOrder: document.getElementById("profile-sort-order").value,
      compact: document.getElementById("profile-compact").checked,
      reduceMotion: document.getElementById("profile-reduce-motion").checked
    });
    showFeedback(saved ? "Настройки сохранены" : "Не удалось сохранить настройки. Проверьте свободное место в браузере.", !saved);
  });

  const detailsForm = document.getElementById("account-details-form");
  const detailsFeedback = document.getElementById("account-details-feedback");
  const today = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 10);
  detailsForm.elements.birthDate.max = today;

  function showAge(birthDate) {
    const label = document.getElementById("account-age");
    if (!birthDate) { label.textContent = ""; return; }
    const [year, month, day] = birthDate.split("-").map(Number);
    const now = new Date();
    let age = now.getFullYear() - year;
    if (now.getMonth() + 1 < month || (now.getMonth() + 1 === month && now.getDate() < day)) age--;
    const mod10 = age % 10, mod100 = age % 100;
    label.textContent = age >= 0 ? `Возраст: ${age} ${mod10 === 1 && mod100 !== 11 ? "год" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "года" : "лет"}` : "";
  }

  function fillAccountDetails(account) {
    detailsForm.elements.fullName.value = account.fullName || "";
    detailsForm.elements.gender.value = account.gender === "Male" || account.gender === "Female" ? account.gender : "";
    detailsForm.elements.birthDate.value = account.birthDate || "";
    showAge(account.birthDate);
    detailsForm.hidden = false;
  }

  detailsForm.elements.birthDate.addEventListener("change", event => showAge(event.target.value));
  detailsForm.addEventListener("submit", async event => {
    event.preventDefault();
    const data = new FormData(detailsForm);
    try {
      const response = await fetch("/api/account/profile", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ fullName: data.get("fullName"), gender: data.get("gender") || null, birthDate: data.get("birthDate") || null })
      });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(result.message || `Не удалось сохранить (${response.status})`);
      fillAccountDetails(result);
      detailsFeedback.textContent = "Данные сохранены";
      detailsFeedback.className = "form-feedback success-feedback";
    } catch (error) {
      detailsFeedback.textContent = error.message;
      detailsFeedback.className = "form-feedback error-feedback";
    }
  });

  const status = document.getElementById("account-status");
  fetch("/api/auth/me")
    .then(async response => {
      if (response.status === 401) {
        status.innerHTML = `<p>Аккаунт не найден. Войдите, чтобы отправлять заявки и смотреть их историю.</p><a class="filter-button" href="/?login=1">Войти в аккаунт</a>`;
        return;
      }
      if (!response.ok) throw new Error(`Ошибка проверки аккаунта (${response.status})`);
      const account = await response.json();
      fillAccountDetails(account);
      const displayName = preferences.displayName || account.fullName;
      status.innerHTML = `<span class="section-kicker">АККАУНТ ILM</span><strong>${escapeHtml(displayName || "Пользователь")}</strong><small>${escapeHtml(account.phone || "")}</small><p>Имя, пол и дату рождения можно изменить ниже, в блоке «Личные данные».</p><a class="filter-button" href="/dashboard.html">Открыть личный кабинет</a><button class="text-button profile-logout" type="button" id="profile-logout">Выйти</button>`;
      document.getElementById("profile-logout").addEventListener("click", async () => {
        const logout = await fetch("/api/auth/logout", { method: "POST" });
        if (!logout.ok) {
          showFeedback("Не удалось выйти из аккаунта. Попробуйте снова.", true);
          return;
        }
        status.innerHTML = `<p>Вы вышли из аккаунта.</p><a class="filter-button" href="/?login=1">Войти в аккаунт</a>`;
      });
    })
    .catch(error => {
      console.error("Не удалось проверить аккаунт", error);
      status.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    });
}

function renderMapPage() {
    let userLocation = null;
    let selectedId = centers.length ? String(centers[0].id) : "";
    let search = "";
    let radius = 0;

    pageContent.innerHTML = `${renderHeading("КРУЖКИ РЯДОМ", "Найдите занятия поблизости", "Разрешите геолокацию, чтобы увидеть ближайшие учебные центры и расстояние до них.")}
      <div class="map-toolbar">
        <label class="map-search">${icon("search")}<input id="map-search" type="search" placeholder="Направление, центр или район"></label>
        <label class="map-radius-label">Радиус<select id="map-radius" disabled><option value="0">Без ограничений</option><option value="5">До 5 км</option><option value="10">До 10 км</option><option value="20">До 20 км</option></select></label>
        <button class="filter-button" id="locate-me" type="button">${icon("my_location")} Найти рядом</button>
      </div>
      <p class="map-status" id="map-status" role="status" aria-live="polite">Показываем все центры в Душанбе. Геолокация не включена.</p>
      <div class="map-layout">
        <section class="local-map-panel" aria-label="Карта учебных центров">
          <div class="map-legend"><span><i class="legend-center"></i> Учебный центр</span><span><i class="legend-user"></i> Вы</span></div>
          <div id="map-canvas"></div>
          <p class="map-privacy" id="map-privacy">${icon("shield")} Колесо мыши — приблизить или отдалить; перетаскивание — переместить карту. Подложка — OpenStreetMap; геолокация обрабатывается в браузере и не отправляется в API.</p>
        </section>
        <aside class="map-results-panel">
          <div class="map-results-heading"><div><span class="section-kicker">ВЫБИРАЙТЕ РЯДОМ</span><h2>Учебные центры</h2></div><span id="map-result-count"></span></div>
          <div id="map-results"></div>
        </aside>
      </div>`;

    const mapCanvas = document.getElementById("map-canvas");
    const resultsContainer = document.getElementById("map-results");
    const status = document.getElementById("map-status");
    const radiusSelect = document.getElementById("map-radius");
    const resultCount = document.getElementById("map-result-count");
    const locateButton = document.getElementById("locate-me");
    let leafletMap = null;
    let centerMarkersLayer = null;
    let userMarker = null;

    if (window.L) {
      mapCanvas.innerHTML = `<div id="leaflet-map" role="application" aria-label="Карта учебных центров Душанбе"></div>`;
      leafletMap = window.L.map("leaflet-map", {
        scrollWheelZoom: true,
        dragging: true,
        doubleClickZoom: true,
        zoomControl: true
      }).setView([38.56, 68.79], 12);
      window.L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
      }).addTo(leafletMap);
      centerMarkersLayer = window.L.layerGroup().addTo(leafletMap);
      setTimeout(() => leafletMap.invalidateSize(), 0);
    } else {
      status.textContent = "Не удалось загрузить карту. Используется схематичное отображение.";
      document.getElementById("map-privacy").innerHTML =
        `${icon("shield")} Внешняя карта недоступна. Координаты центров и расстояния отображаются на схеме.`;
    }

    function distanceKm(first, second) {
      const radians = value => value * Math.PI / 180;
      const latitudeDelta = radians(second.lat - first.lat);
      const longitudeDelta = radians(second.lng - first.lng);
      const rawValue = Math.sin(latitudeDelta / 2) ** 2 +
        Math.cos(radians(first.lat)) * Math.cos(radians(second.lat)) *
        Math.sin(longitudeDelta / 2) ** 2;
      const value = Math.min(1, Math.max(0, rawValue));
      return 6371 * 2 * Math.atan2(Math.sqrt(value), Math.sqrt(1 - value));
    }

    function projectPoints(points) {
      const longitudeScale = Math.cos(38.56 * Math.PI / 180);
      const longitudes = points.map(point => point.lng * longitudeScale);
      const latitudes = points.map(point => point.lat);
      const minLongitude = Math.min(...longitudes);
      const maxLongitude = Math.max(...longitudes);
      const minLatitude = Math.min(...latitudes);
      const maxLatitude = Math.max(...latitudes);
      const longitudeRange = Math.max(maxLongitude - minLongitude, 0.012);
      const latitudeRange = Math.max(maxLatitude - minLatitude, 0.008);
      return point => ({
        x: 45 + ((point.lng * longitudeScale - minLongitude) / longitudeRange) * 910,
        y: 38 + ((maxLatitude - point.lat) / latitudeRange) * 524
      });
    }

    function matchingCenters() {
      const phrase = search.toLocaleLowerCase();
      return centers.map(center => ({
        ...center,
        distanceKm: userLocation ? distanceKm(userLocation, { lat: center.lat, lng: center.lng }) : null
      })).filter(center => {
        const matchesSearch = !phrase || [center.name, center.category, center.district, center.landmark]
          .some(value => {
            const text = String(value || "");
            return text.toLocaleLowerCase().includes(phrase) ||
              window.ilmPreferences.translate(text).toLocaleLowerCase().includes(phrase);
          });
        const matchesRadius = !userLocation || !radius || center.distanceKm <= radius;
        return matchesSearch && matchesRadius;
      }).sort((a, b) => userLocation ? a.distanceKm - b.distanceKm : a.name.localeCompare(b.name));
    }

    function renderResults() {
      const visibleCenters = matchingCenters();
      if (leafletMap) {
        centerMarkersLayer.clearLayers();
        centers.forEach(center => {
          const id = String(center.id);
          const marker = window.L.circleMarker([center.lat, center.lng], {
            radius: id === selectedId ? 10 : 8,
            color: "#ffffff",
            weight: 3,
            fillColor: id === selectedId ? "#ee8d70" : "#2c7656",
            fillOpacity: 1
          });
          const tooltip = document.createElement("span");
          tooltip.textContent = center.name;
          marker.bindTooltip(tooltip);
          marker.on("click", () => {
            selectedId = id;
            renderResults();
          });
          centerMarkersLayer.addLayer(marker);
        });
        if (userMarker) userMarker.remove();
        if (userLocation) {
          userMarker = window.L.circleMarker([userLocation.lat, userLocation.lng], {
            radius: 9,
            color: "#ffffff",
            weight: 3,
            fillColor: "#3b82da",
            fillOpacity: 1
          }).bindTooltip("Ваше местоположение").addTo(leafletMap);
        }
      } else {
        const points = centers.map(center => ({ lat: center.lat, lng: center.lng }));
        if (userLocation) points.push(userLocation);
        const project = projectPoints(points);
        const markers = centers.map(center => {
          const point = project({ lat: center.lat, lng: center.lng });
          const id = String(center.id);
          return `<g class="map-marker ${id === selectedId ? "selected" : ""}" data-map-select="${escapeHtml(id)}" role="button" tabindex="0" aria-label="${escapeHtml(center.name)}">
            <title>${escapeHtml(center.name)}</title>
            <circle class="marker-halo" cx="${point.x}" cy="${point.y}" r="22"></circle>
            <circle class="marker-dot" cx="${point.x}" cy="${point.y}" r="12"></circle>
            <text x="${point.x}" y="${point.y - 20}">${escapeHtml(center.name)}</text>
          </g>`;
        }).join("");
        let fallbackUserMarker = "";
        if (userLocation) {
          const point = project(userLocation);
          fallbackUserMarker = `<g class="user-map-marker" aria-label="Ваше местоположение"><circle class="user-halo" cx="${point.x}" cy="${point.y}" r="22"></circle><circle class="user-dot" cx="${point.x}" cy="${point.y}" r="8"></circle></g>`;
        }

        mapCanvas.innerHTML = `<svg class="local-map-svg" viewBox="0 0 1000 600" role="img" aria-label="Схематичная карта учебных центров Душанбе">
          <rect width="1000" height="600" rx="14" fill="#edf1e8"></rect>
          <path class="map-park" d="M690 24h240v132H690zM90 390h230v150H90zM490 215h92v74h-92z"></path>
          <path class="map-river" d="M-20 305C150 235 220 375 370 320S620 230 760 305s190 40 270-10"></path>
          <path class="map-road" d="M40 95C240 160 280 60 500 98s300 92 465 30M35 220c160 55 245-25 390 20s300 105 540 34M35 485c180-95 325 55 470-15s300-102 480-70M240 15c-10 175 85 270 42 580M505 0c-45 140 30 300 5 610M790 0c-24 150 56 330 35 610M15 370c235 18 510-90 970-5"></path>
          <path class="map-road minor-road" d="M70 150h850M110 445h760M380 25v545M650 20v545M880 185v350M120 275v210"></path>
          <text class="map-label" x="48" y="46">ДУШАНБЕ</text>
          <text class="map-river-label" x="430" y="350">Душанбинка</text>
          ${markers}${fallbackUserMarker}
        </svg>`;
      }
      resultCount.textContent = `${visibleCenters.length} ${window.ilmPreferences.translate("центров")}`;
      resultsContainer.innerHTML = visibleCenters.length ? visibleCenters.map(center => `
        <article class="map-result ${String(center.id) === selectedId ? "selected" : ""}">
          <button class="map-result-select" type="button" data-map-select="${escapeHtml(center.id)}">
            <span class="map-result-icon">${icon("school")}</span>
            <span class="map-result-copy"><strong>${escapeHtml(center.name)}</strong><small>${escapeHtml(center.category)} · ${escapeHtml(center.district)}</small>
              ${center.distanceKm !== null ? `<small class="map-distance">${icon("near_me")} ${center.distanceKm.toFixed(1)} км</small>` : ""}
            </span>
          </button>
          <a href="/center.html?id=${encodeURIComponent(center.id)}">${window.ilmPreferences.translate("Подробнее")}</a>
        </article>`).join("") : `<div class="empty-state map-empty">${icon("location_off")}<p>${userLocation ? "Рядом пока нет центров в выбранном радиусе." : "Поиск не нашёл центры. Попробуйте другое название."}</p></div>`;

      document.querySelectorAll("[data-map-select]").forEach(button => {
        button.addEventListener("click", () => {
          selectedId = button.dataset.mapSelect;
          renderResults();
        });
        if (button.tagName.toLowerCase() === "g") {
          button.addEventListener("keydown", event => {
            if (event.key === "Enter" || event.key === " ") {
              event.preventDefault();
              selectedId = button.dataset.mapSelect;
              renderResults();
            }
          });
        }
      });
    }

    document.getElementById("map-search").addEventListener("input", event => {
      search = event.currentTarget.value.trim();
      renderResults();
    });
    radiusSelect.addEventListener("change", event => {
      radius = Number(event.currentTarget.value);
      renderResults();
    });
    locateButton.addEventListener("click", () => {
      if (!navigator.geolocation) {
        status.textContent = "Геолокация недоступна в этом браузере.";
        return;
      }
      locateButton.disabled = true;
      status.textContent = "Определяем ваше местоположение…";
      navigator.geolocation.getCurrentPosition(position => {
        userLocation = { lat: position.coords.latitude, lng: position.coords.longitude };
        radiusSelect.disabled = false;
        status.textContent = leafletMap && !leafletMap.getBounds().contains([userLocation.lat, userLocation.lng])
          ? "Вы вне отображаемой карты Душанбе. Расстояния до центров рассчитаны здесь, в браузере."
          : "Местоположение используется только в этом браузере.";
        locateButton.disabled = false;
        renderResults();
      }, error => {
        const messages = {
          1: "Доступ к геолокации запрещён. Разрешите его в настройках браузера.",
          2: "Не удалось определить местоположение. Проверьте настройки устройства.",
          3: "Поиск местоположения занял слишком много времени. Попробуйте ещё раз."
        };
        status.textContent = messages[error.code] || "Не удалось получить местоположение.";
        locateButton.disabled = false;
      }, { enableHighAccuracy: false, timeout: 12000, maximumAge: 60000 });
    });
    renderResults();
}

document.addEventListener("click", event => {
  const button = event.target.closest("[data-favorite]");
  if (!button) return;
  const id = button.dataset.favorite;
  toggleFavorite(id);
  button.classList.toggle("active", favorites.has(id));
  button.setAttribute("aria-label", favorites.has(id) ? "Убрать из избранного" : "Добавить в избранное");
  if (pageName === "favorites" && !favorites.has(id)) renderFavoritesPage();
});

document.addEventListener("click", async event => {
  const bookingLink = event.target.closest('a[href*="#booking"]');
  if (!bookingLink) return;
  event.preventDefault();
  const destination = new URL(bookingLink.href);
  const returnTo = `${destination.pathname}${destination.search}#booking`;
  try {
    const response = await fetch("/api/auth/me");
    if (response.status === 401) {
      window.location.assign(`/?login=1&return=${encodeURIComponent(returnTo)}`);
      return;
    }
    if (!response.ok)
      throw new Error("Не удалось проверить аккаунт");
    const account = await response.json();
    if (account.role === "Student") {
      const linkStatus = await fetchJson("/api/student/parent-link-status");
      if (!linkStatus.linked) {
        window.location.assign("/dashboard.html");
        return;
      }
    } else if (account.role !== "Parent") {
      throw new Error("Записаться могут родители и ученики, связанные с родителем.");
    }
    window.location.assign(destination.href);
  } catch (error) {
    alert(error.message || "Не удалось проверить аккаунт");
  }
});

async function startPage() {
  renderShell();
  pageContent.innerHTML = `<p class="loading-state">Загружаем данные…</p>`;
  try {
    if (pageName === "categories") {
      await loadCategories();
      renderCategoryPage();
    } else if (pageName === "catalog") {
      const params = new URLSearchParams(window.location.search);
      const query = new URLSearchParams();
      for (const key of ["category", "district", "age"]) {
        const value = params.get(key);
        if (value) query.set(key, value);
      }
      await Promise.all([loadCategories(), loadCenters(query.toString())]);
      renderCatalogPage();
    } else if (pageName === "profile") {
      renderProfilePage();
    } else {
      await loadCenters();
      if (pageName === "offers") renderOffersPage();
      else if (pageName === "favorites") renderFavoritesPage();
      else if (pageName === "center") renderCenterPage();
      else if (pageName === "map") renderMapPage();
    }
  } catch (error) {
    console.error("Не удалось загрузить страницу", error);
    pageContent.innerHTML = `${renderHeading("ОШИБКА ЗАГРУЗКИ", "Не удалось загрузить данные", "Проверьте, что backend запущен, затем обновите страницу.")}<p class="error-state">${escapeHtml(error.message)}</p><button class="filter-button retry-button" type="button" id="retry-button">${icon("refresh")} Попробовать снова</button>`;
    document.getElementById("retry-button").addEventListener("click", () => window.location.reload());
  }
}

startPage();
