// Панель контроля: сводка, центры, заявки и отзывы для Admin и SuperAdmin.
(() => {
  const content = document.getElementById("control-content");
  const PAGE_SIZE = 20;
  const state = { user: null, tab: "overview", page: 1, filters: {} };

  const tabs = [
    { id: "overview", title: "Обзор", icon: "monitoring" },
    { id: "centers", title: "Центры", icon: "school" },
    { id: "leads", title: "Заявки", icon: "assignment" },
    { id: "reviews", title: "Отзывы", icon: "reviews" }
  ];

  const roleNames = {
    Parent: "Родители", Student: "Ученики", Teacher: "Учителя",
    Partner: "Учебные центры", Admin: "Администраторы", SuperAdmin: "Суперадмины"
  };
  const statusNames = {
    New: "Новая", Confirmed: "Подтверждена", Visited: "Пришли на урок",
    NoAnswer: "Нет ответа", Rejected: "Отклонена", Dispute: "Спор"
  };

  function escapeHtml(value) {
    return String(value ?? "").replace(/[&<>"']/g, char => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[char]);
  }

  function icon(name) {
    return `<span class="material-symbols-rounded" aria-hidden="true">${name}</span>`;
  }

  function formatDate(value) {
    if (!value) return "";
    return new Date(value).toLocaleString("ru-RU", { day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" });
  }

  function years(n) {
    const mod10 = n % 10, mod100 = n % 100;
    return `${n} ${mod10 === 1 && mod100 !== 11 ? "год" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "года" : "лет"}`;
  }

  function formatDay(value) {
    const [year, month, day] = String(value).split("-").map(Number);
    return new Date(year, month - 1, day).toLocaleDateString("ru-RU", { day: "numeric", month: "short" });
  }

  class ApiError extends Error {
    constructor(status, message) {
      super(message);
      this.status = status;
    }
  }

  async function api(url, options = {}) {
    const request = { ...options, credentials: "same-origin" };
    if (request.body) request.headers = { ...request.headers, "Content-Type": "application/json" };
    const response = await fetch(url, request);
    const total = Number(response.headers.get("X-Total-Count"));
    if (response.status === 204) return { data: null, total };
    const text = await response.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { data = null; }
    if (!response.ok) {
      const message = data?.message || data?.title ||
        (response.status === 401 ? "Сессия закончилась. Войдите снова." :
          response.status === 403 ? "Панель контроля доступна только администраторам." : `Ошибка запроса (${response.status})`);
      throw new ApiError(response.status, message);
    }
    return { data, total: Number.isFinite(total) && total > 0 ? total : (Array.isArray(data) ? data.length : 0) };
  }

  function notify(message, isError = false) {
    const notice = document.getElementById("control-notice");
    if (!notice) return;
    notice.textContent = message;
    notice.hidden = !message;
    notice.classList.toggle("error", isError);
  }

  // ---------- Каркас ----------

  function renderShell() {
    content.innerHTML = `
      <div class="dashboard-heading control-heading">
        <div><span class="section-kicker">ILM · ПАНЕЛЬ КОНТРОЛЯ</span>
        <h1>Панель контроля</h1><p>Что происходит на платформе: пользователи, центры, заявки и отзывы.</p></div>
        <a class="dashboard-action" href="/dashboard.html">${icon("manage_accounts")} Пользователи</a>
      </div>
      <nav class="control-tabs" role="tablist" aria-label="Разделы панели">
        ${tabs.map(tab => `<a role="tab" href="#${tab.id}" data-tab="${tab.id}">${icon(tab.icon)}<span>${tab.title}</span></a>`).join("")}
      </nav>
      <div id="control-notice" class="dashboard-notice" role="status" hidden></div>
      <section id="control-view" class="control-view" aria-live="polite"></section>`;
  }

  function selectTabFromHash() {
    const id = location.hash.slice(1);
    state.tab = tabs.some(tab => tab.id === id) ? id : "overview";
    state.page = 1;
    state.filters = state.pendingFilters || {};
    state.pendingFilters = null;
    document.querySelectorAll("[data-tab]").forEach(link => {
      const active = link.dataset.tab === state.tab;
      link.classList.toggle("active", active);
      link.setAttribute("aria-selected", String(active));
    });
    notify("");
    loadView();
  }

  async function loadView() {
    const view = document.getElementById("control-view");
    view.innerHTML = `<p class="loading-state">Загружаем…</p>`;
    try {
      if (state.tab === "overview") await renderOverview(view);
      else if (state.tab === "centers") await renderCenters(view);
      else if (state.tab === "leads") await renderLeads(view);
      else await renderReviews(view);
    } catch (error) {
      view.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  // ---------- Обзор ----------

  function statTile(label, value, hint, tone = "") {
    return `<article class="stat-tile ${tone}"><span>${escapeHtml(label)}</span><strong>${escapeHtml(value)}</strong>${hint ? `<small>${escapeHtml(hint)}</small>` : ""}</article>`;
  }

  // Столбики заявок по дням: одна серия, один цвет, подпись значения при наведении и в таблице ниже.
  function leadsChart(perDay) {
    const max = Math.max(1, ...perDay.map(day => day.count));
    const total = perDay.reduce((sum, day) => sum + day.count, 0);
    return `<figure class="bar-chart" aria-label="Заявки по дням за ${perDay.length} дней">
      <div class="bar-chart-plot">
        ${perDay.map(day => `<div class="bar-chart-col" tabindex="0" data-tip="${escapeHtml(formatDay(day.date))}: ${day.count}">
          <span class="bar-chart-bar" style="height:${Math.max(day.count ? 4 : 0, Math.round(day.count / max * 100))}%"></span>
        </div>`).join("")}
      </div>
      <div class="bar-chart-axis"><span>${escapeHtml(formatDay(perDay[0].date))}</span><span>${escapeHtml(formatDay(perDay[perDay.length - 1].date))}</span></div>
      <figcaption>Всего за период: ${total}. Максимум за день: ${max === 1 && total === 0 ? 0 : max}.</figcaption>
      <details class="chart-table"><summary>Показать таблицей</summary>
        <table><thead><tr><th>День</th><th>Заявок</th></tr></thead>
        <tbody>${perDay.map(day => `<tr><td>${escapeHtml(formatDay(day.date))}</td><td>${day.count}</td></tr>`).join("")}</tbody></table>
      </details>
    </figure>`;
  }

  // Распределение по категориям: горизонтальные полосы с подписью и числом, цвет не несёт смысла сам по себе.
  function breakdown(entries, names) {
    const max = Math.max(1, ...entries.map(([, count]) => count));
    return `<ul class="breakdown">${entries.map(([key, count]) => `
      <li><span class="breakdown-label">${escapeHtml(names[key] || key)}</span>
        <span class="breakdown-track"><span class="breakdown-fill" style="width:${Math.round(count / max * 100)}%"></span></span>
        <strong>${count}</strong></li>`).join("")}</ul>`;
  }

  async function renderOverview(view) {
    const { data } = await api("/api/admin/control/overview");
    const pending = data.pending;
    const attention = [
      pending.centerApplications && { text: `Заявки на подключение центров: ${pending.centerApplications}`, href: "/dashboard.html" },
      pending.adminApplications && state.user.role === "SuperAdmin" && { text: `Заявки на роль администратора: ${pending.adminApplications}`, href: "/dashboard.html" },
      pending.disputedLeads && { text: `Спорные заявки: ${pending.disputedLeads}`, href: "#leads", status: "Dispute" },
      data.reviews.low && { text: `Низкие оценки (1–2 звезды): ${data.reviews.low}`, href: "#reviews", maxRating: 2 },
      data.centers.withoutPhone && { text: `Центры без телефона: ${data.centers.withoutPhone}`, href: "#centers" }
    ].filter(Boolean);

    view.innerHTML = `
      <div class="stat-grid">
        ${statTile("Пользователи", data.users.total, `+${data.users.lastWeek} за 7 дней · заблокировано ${data.users.blocked}`)}
        ${statTile("Центры", data.centers.total, `с отметкой «Проверено»: ${data.centers.verified} · с владельцем: ${data.centers.withOwner}`)}
        ${statTile("Заявки", data.leads.total, `+${data.leads.lastWeek} за 7 дней · новых: ${pending.newLeads}`)}
        ${statTile("Отзывы", data.reviews.total, data.reviews.total ? `средняя оценка ${data.reviews.average.toFixed(1)} · +${data.reviews.lastWeek} за 7 дней` : "пока нет отзывов")}
      </div>
      <div class="control-grid">
        <section class="dashboard-panel"><h2>Заявки по дням</h2>${leadsChart(data.leads.perDay)}</section>
        <section class="dashboard-panel"><h2>Требует внимания</h2>
          ${attention.length ? `<ul class="attention-list">${attention.map(item => `<li><a href="${item.href}" ${item.status ? `data-preset-status="${item.status}"` : ""} ${item.maxRating ? `data-preset-rating="${item.maxRating}"` : ""}>${icon("priority_high")}<span>${escapeHtml(item.text)}</span>${icon("chevron_right")}</a></li>`).join("")}</ul>`
            : `<div class="dashboard-empty">${icon("task_alt")} Всё спокойно, срочных дел нет.</div>`}
        </section>
        <section class="dashboard-panel"><h2>Заявки по статусам</h2>${breakdown(Object.entries(data.leads.byStatus), statusNames)}</section>
        <section class="dashboard-panel"><h2>Пользователи по ролям</h2>${breakdown(Object.entries(data.users.byRole), roleNames)}</section>
        <section class="dashboard-panel control-wide"><h2>Самые востребованные центры</h2>
          ${data.topCenters.length ? `<div class="control-table-wrap"><table class="control-table">
            <thead><tr><th>Центр</th><th>Заявок всего</th><th>За 7 дней</th><th>Рейтинг</th></tr></thead>
            <tbody>${data.topCenters.map(center => `<tr><td><a href="/center.html?id=${encodeURIComponent(center.id)}">${escapeHtml(center.name)}</a></td><td>${center.leads}</td><td>${center.leadsWeek}</td><td>${center.reviews ? `${Number(center.rating).toFixed(1)} (${center.reviews})` : "—"}</td></tr>`).join("")}</tbody>
          </table></div>` : `<div class="dashboard-empty">Центров пока нет.</div>`}
        </section>
      </div>
      <p class="control-updated">Обновлено: ${escapeHtml(formatDate(data.generatedAt))} · <button class="text-button" type="button" data-refresh>${icon("refresh")} Обновить</button></p>`;
  }

  // ---------- Списки с фильтрами и страницами ----------

  function pager(total) {
    const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
    if (pages <= 1) return `<div class="pager"><span>Всего: ${total}</span></div>`;
    return `<div class="pager">
      <button class="dashboard-action" type="button" data-page="${state.page - 1}" ${state.page <= 1 ? "disabled" : ""}>← Назад</button>
      <span>Страница ${state.page} из ${pages} · всего ${total}</span>
      <button class="dashboard-action" type="button" data-page="${state.page + 1}" ${state.page >= pages ? "disabled" : ""}>Вперёд →</button>
    </div>`;
  }

  function query(params) {
    const search = new URLSearchParams({ page: state.page, pageSize: PAGE_SIZE });
    Object.entries(params).forEach(([key, value]) => { if (value !== undefined && value !== null && value !== "") search.set(key, value); });
    return search.toString();
  }

  async function renderCenters(view) {
    const { search = "", verified = "" } = state.filters;
    const { data, total } = await api(`/api/admin/control/centers?${query({ search, verified })}`);
    view.innerHTML = `
      <form class="control-filters" data-filter-form>
        <label>Поиск<input name="search" value="${escapeHtml(search)}" maxlength="60" placeholder="Название, район, направление"></label>
        <label>Отметка<select name="verified">
          <option value="" ${verified === "" ? "selected" : ""}>Все центры</option>
          <option value="true" ${verified === "true" ? "selected" : ""}>Проверенные</option>
          <option value="false" ${verified === "false" ? "selected" : ""}>Без отметки</option>
        </select></label>
        <button class="submit-button" type="submit">${icon("search")} Найти</button>
      </form>
      <section class="dashboard-panel">
        ${data.length ? `<div class="control-table-wrap"><table class="control-table">
          <thead><tr><th>Центр</th><th>Владелец</th><th>Заявки</th><th>Рейтинг</th><th>Профиль</th><th>Проверено</th></tr></thead>
          <tbody>${data.map(center => `<tr>
            <td><a href="/center.html?id=${encodeURIComponent(center.id)}"><strong>${escapeHtml(center.name)}</strong></a><small>${escapeHtml(center.category)} · ${escapeHtml(center.district)}</small></td>
            <td>${center.ownerName ? `${escapeHtml(center.ownerName)}<small>${escapeHtml(center.ownerPhone)}</small>` : `<span class="muted-text">нет владельца</span>`}</td>
            <td>${center.leads}<small>новых ${center.newLeads} · за 7 дней ${center.leadsWeek}</small></td>
            <td>${center.reviews ? `${Number(center.rating).toFixed(1)}<small>${center.reviews} отз.</small>` : "—"}</td>
            <td><span class="chip ${center.phone ? "ok" : "warn"}">${center.phone ? "телефон есть" : "нет телефона"}</span><span class="chip ${center.hasPhoto ? "ok" : "warn"}">${center.hasPhoto ? "фото есть" : "нет фото"}</span></td>
            <td><label class="switch"><input type="checkbox" data-verify="${escapeHtml(center.id)}" ${center.verified ? "checked" : ""} aria-label="Отметка «Проверено» для ${escapeHtml(center.name)}"><span></span></label></td>
          </tr>`).join("")}</tbody></table></div>` : `<div class="dashboard-empty">Ничего не найдено.</div>`}
        ${pager(total)}
      </section>`;
  }

  async function renderLeads(view) {
    const { search = "", status = "" } = state.filters;
    const { data, total } = await api(`/api/admin/control/leads?${query({ search, status })}`);
    view.innerHTML = `
      <form class="control-filters" data-filter-form>
        <label>Поиск<input name="search" value="${escapeHtml(search)}" maxlength="60" placeholder="Промокод, имя, телефон, центр"></label>
        <label>Статус<select name="status">
          <option value="">Все статусы</option>
          ${Object.entries(statusNames).map(([key, name]) => `<option value="${key}" ${status === key ? "selected" : ""}>${name}</option>`).join("")}
        </select></label>
        <button class="submit-button" type="submit">${icon("search")} Найти</button>
      </form>
      <section class="dashboard-panel">
        ${data.length ? `<div class="control-table-wrap"><table class="control-table">
          <thead><tr><th>Дата</th><th>Центр</th><th>Родитель</th><th>Ребёнок</th><th>Промокод</th><th>Статус</th></tr></thead>
          <tbody>${data.map(lead => `<tr>
            <td>${escapeHtml(formatDate(lead.createdAt))}</td>
            <td><a href="/center.html?id=${encodeURIComponent(lead.centerId)}">${escapeHtml(lead.centerName || lead.centerId)}</a><small>${escapeHtml(lead.course)}</small></td>
            <td>${escapeHtml(lead.parentName)}<small>${escapeHtml(lead.phone)}</small></td>
            <td>${lead.childAge ? years(lead.childAge) : "—"}</td>
            <td><code>${escapeHtml(lead.promoCode)}</code></td>
            <td><span class="status-pill status-${escapeHtml(lead.status)}">${escapeHtml(statusNames[lead.status] || lead.status)}</span>${lead.statusChangedAt ? `<small>${escapeHtml(formatDate(lead.statusChangedAt))}</small>` : ""}</td>
          </tr>`).join("")}</tbody></table></div>` : `<div class="dashboard-empty">Заявок не найдено.</div>`}
        ${pager(total)}
      </section>`;
  }

  function stars(rating) {
    return `<span class="review-stars" aria-label="Оценка ${rating} из 5">${"★".repeat(rating)}<span>${"★".repeat(5 - rating)}</span></span>`;
  }

  async function renderReviews(view) {
    const { maxRating = "" } = state.filters;
    const { data, total } = await api(`/api/admin/control/reviews?${query({ maxRating })}`);
    view.innerHTML = `
      <form class="control-filters" data-filter-form>
        <label>Оценка<select name="maxRating">
          <option value="" ${maxRating === "" ? "selected" : ""}>Все отзывы</option>
          <option value="2" ${String(maxRating) === "2" ? "selected" : ""}>Только 1–2 звезды</option>
          <option value="3" ${String(maxRating) === "3" ? "selected" : ""}>3 звезды и ниже</option>
        </select></label>
        <button class="submit-button" type="submit">${icon("filter_list")} Показать</button>
      </form>
      <section class="dashboard-panel">
        ${data.length ? `<div class="control-review-list">${data.map(review => `<article class="review-card">
          <div class="review-card-head"><strong>${escapeHtml(review.authorName || "Пользователь")}</strong>${stars(review.rating)}
            <small>${escapeHtml(formatDate(review.updatedAt || review.createdAt))} · <a href="/center.html?id=${encodeURIComponent(review.centerId)}">${escapeHtml(review.centerName || review.centerId)}</a></small>
            <button class="dashboard-action danger" type="button" data-delete-review="${escapeHtml(review.id)}">Удалить</button>
          </div>
          ${review.text ? `<p>${escapeHtml(review.text)}</p>` : ""}
        </article>`).join("")}</div>` : `<div class="dashboard-empty">Отзывов не найдено.</div>`}
        ${pager(total)}
      </section>`;
  }

  // ---------- События ----------

  content.addEventListener("submit", event => {
    const form = event.target.closest("[data-filter-form]");
    if (!form) return;
    event.preventDefault();
    state.filters = Object.fromEntries(new FormData(form).entries());
    state.page = 1;
    loadView();
  });

  content.addEventListener("click", async event => {
    const preset = event.target.closest("[data-preset-status], [data-preset-rating]");
    if (preset) {
      // Переход из «Требует внимания» сразу с нужным фильтром
      event.preventDefault();
      state.pendingFilters = preset.dataset.presetStatus ? { status: preset.dataset.presetStatus } : { maxRating: preset.dataset.presetRating };
      const target = preset.getAttribute("href");
      if (location.hash === target) selectTabFromHash();
      else location.hash = target;
      return;
    }
    const pageButton = event.target.closest("[data-page]");
    if (pageButton && !pageButton.disabled) {
      state.page = Number(pageButton.dataset.page);
      loadView();
      return;
    }
    if (event.target.closest("[data-refresh]")) {
      loadView();
      return;
    }
    const deleteButton = event.target.closest("[data-delete-review]");
    if (deleteButton) {
      if (!window.confirm("Удалить этот отзыв? Рейтинг центра пересчитается.")) return;
      try {
        await api(`/api/admin/reviews/${encodeURIComponent(deleteButton.dataset.deleteReview)}`, { method: "DELETE" });
        notify("Отзыв удалён.");
        loadView();
      } catch (error) {
        notify(error.message, true);
      }
    }
  });

  content.addEventListener("change", async event => {
    const toggle = event.target.closest("[data-verify]");
    if (!toggle) return;
    toggle.disabled = true;
    try {
      await api(`/api/admin/control/centers/${encodeURIComponent(toggle.dataset.verify)}/verified`, {
        method: "PATCH",
        body: JSON.stringify({ verified: toggle.checked })
      });
      notify(toggle.checked ? "Отметка «Проверено» поставлена." : "Отметка «Проверено» снята.");
    } catch (error) {
      toggle.checked = !toggle.checked;
      notify(error.message, true);
    } finally {
      toggle.disabled = false;
    }
  });

  window.addEventListener("hashchange", selectTabFromHash);

  document.getElementById("dashboard-logout").addEventListener("click", async () => {
    try {
      await api("/api/auth/logout", { method: "POST" });
    } finally {
      window.location.assign("/");
    }
  });

  async function start() {
    try {
      const { data } = await api("/api/auth/me");
      state.user = data;
      if (data.role !== "Admin" && data.role !== "SuperAdmin") {
        content.innerHTML = `<section class="dashboard-panel dashboard-login"><h1>Нет доступа</h1>
          <p>Панель контроля доступна только администраторам.</p><a class="filter-button" href="/dashboard.html">В личный кабинет</a></section>`;
        return;
      }
      renderShell();
      selectTabFromHash();
    } catch (error) {
      if (error.status === 401) {
        content.innerHTML = `<section class="dashboard-panel dashboard-login"><h1>Войдите в аккаунт администратора</h1>
          <p>Панель контроля доступна после входа.</p>
          <a class="filter-button" href="/?login=1&return=${encodeURIComponent(location.pathname + location.hash)}">Войти в ILM</a></section>`;
      } else {
        content.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
      }
    }
  }

  start();
})();
