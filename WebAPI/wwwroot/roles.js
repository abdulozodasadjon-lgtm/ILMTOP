(() => {
  const content = document.getElementById("dashboard-content");
  const state = {
    user: null,
    users: [],
    selectedStudentId: null,
    results: [],
    centerId: null,
    centerResultsStudentId: null,
    centerResultsName: "",
    lastTotal: null,
    userPage: 1,
    userTotal: 0,
    center: null
  };
  const PAGE_SIZE = 50;
  const leadStatusNames = {
    New: "Новая", Confirmed: "Подтверждена", Visited: "Посетил", NoAnswer: "Не ответили", Rejected: "Отклонена", Dispute: "Спор"
  };
  const centerLeadStatuses = ["Confirmed", "Visited", "NoAnswer", "Rejected"];
  const roleNames = {
    Parent: "Родитель",
    Student: "Ученик",
    Teacher: "Учитель",
    Partner: "Учебный центр",
    Admin: "Администратор",
    SuperAdmin: "Супер-администратор"
  };
  const allRoles = ["Parent", "Student", "Teacher", "Partner", "Admin", "SuperAdmin"];

  function escapeHtml(value) {
    return String(value == null ? "" : value).replace(/[&<>"']/g, character => ({
      "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;"
    })[character]);
  }

  class ApiError extends Error {
    constructor(status, message) {
      super(message);
      this.status = status;
    }
  }

  const genderNames = { Male: "Мужской", Female: "Женский" };

  function todayIso() {
    const now = new Date();
    return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
  }

  function personalDetailsFrom(data) {
    return { gender: data.get("gender") || null, birthDate: data.get("birthDate") || null };
  }

  function ageFrom(birthDate) {
    if (!birthDate) return null;
    const [year, month, day] = String(birthDate).split("-").map(Number);
    const now = new Date();
    let age = now.getFullYear() - year;
    if (now.getMonth() + 1 < month || (now.getMonth() + 1 === month && now.getDate() < day)) age--;
    return age;
  }

  function pluralYears(n) {
    const mod10 = n % 10, mod100 = n % 100;
    return `${n} ${mod10 === 1 && mod100 !== 11 ? "год" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "года" : "лет"}`;
  }

  // «Женский · 12 лет» для списков; пусто, если ничего не указано
  function personalDetailsText(account) {
    const parts = [];
    if (genderNames[account.gender]) parts.push(genderNames[account.gender]);
    const age = ageFrom(account.birthDate);
    if (age !== null) parts.push(pluralYears(age));
    return parts.join(" · ");
  }

  async function api(url, options = {}) {
    const request = { ...options, credentials: "same-origin" };
    // Для FormData браузер сам ставит Content-Type с boundary.
    if (request.body && !(request.body instanceof FormData)) {
      request.headers = { ...request.headers, "Content-Type": "application/json" };
    }
    const response = await fetch(url, request);
    state.lastTotal = Number(response.headers.get("X-Total-Count")) || null;
    if (response.status === 204) return null;

    const text = await response.text();
    let data = null;
    if (text) {
      try {
        data = JSON.parse(text);
      } catch {
        data = null;
      }
    }
    if (!response.ok) {
      const message = data?.message || data?.title || text;
      if (!message && (response.status === 401 || response.status === 403))
        throw new ApiError(response.status, await describeAccessProblem(response.status));
      throw new ApiError(response.status, message || `Ошибка запроса (${response.status})`);
    }
    return data;
  }

  // Cookie входа общий для всех вкладок: если в другой вкладке вошли под другим аккаунтом,
  // эта страница шлёт запросы уже от него. Объясняем это вместо голого «403».
  async function describeAccessProblem(status) {
    try {
      const response = await fetch("/api/auth/me", { credentials: "same-origin" });
      if (!response.ok) return "Сессия закончилась. Войдите снова.";
      const current = await response.json();
      if (state.user && (current.id !== state.user.id || current.role !== state.user.role))
        return `Вы вошли под другим аккаунтом (${current.fullName}, ${roleNames[current.role] || current.role}), например в другой вкладке. Обновите страницу или войдите снова под нужным аккаунтом.`;
    } catch {
      // сеть недоступна: ниже общий текст
    }
    return status === 401 ? "Сессия закончилась. Войдите снова." : "Недостаточно прав для этого действия.";
  }

  function notify(message, isError = false) {
    const notice = document.getElementById("dashboard-notice");
    if (!notice) return;
    notice.hidden = !message;
    notice.textContent = message || "";
    notice.className = `dashboard-notice${isError ? " error" : ""}`;
  }

  function dashboardHeading(title, description) {
    return `<div class="dashboard-heading">
      <div><span class="section-kicker">ILM · ${escapeHtml(roleNames[state.user.role] || state.user.role)}</span>
      <h1>${escapeHtml(title)}</h1><p>${escapeHtml(description)}</p></div>
    </div>`;
  }

  function adminRoleApplicationPanel() {
    return `<section class="dashboard-panel dashboard-section">
      <h2>Заявка на роль администратора</h2>
      <p>Заявку рассмотрит SuperAdmin. Отправка запроса не выдаёт права автоматически.</p>
      <form id="admin-role-application-form" class="dashboard-form">
        <label>Почему вы хотите стать администратором?<textarea name="note" maxlength="1000"></textarea></label>
        <button class="submit-button" type="submit">Подать заявку на Admin</button>
      </form>
      <div id="admin-role-application-status" class="dashboard-section"></div>
    </section>`;
  }

  function centerApplicationPanel() {
    return `<section class="dashboard-panel dashboard-section" id="center-application">
      <h2>Подключить учебный центр</h2>
      <p>Администратор проверит заявку на новый центр или право владения существующим.</p>
      <form id="center-application-form" class="dashboard-form">
        <label>Существующий центр (необязательно)
          <select name="centerId" id="center-claim-select"><option value="">Подать заявку на новый центр</option></select>
        </label>
        <div id="new-center-fields" class="dashboard-form">
          <label>Название центра<input name="name" required maxlength="180"></label>
          <label>Направление<select name="category" id="center-category-select" required><option value="">Загружаем категории…</option></select></label>
          <label>Район<input name="district" required maxlength="100"></label>
          <label>Адрес<input name="address" required maxlength="240"></label>
          <label>Ориентир<input name="landmark" maxlength="180"></label>
          <label>Возраст учеников<input name="age" maxlength="80" placeholder="Например, 6–13 лет"></label>
          <label>Телефон центра<input name="phone" inputmode="tel" placeholder="+992XXXXXXXXX"></label>
          <label>Широта<input name="lat" type="number" step="any" value="38.5598" required></label>
          <label>Долгота<input name="lng" type="number" step="any" value="68.7870" required></label>
        </div>
        <button class="submit-button" type="submit">Отправить заявку</button>
      </form>
      <div id="center-applications-list" class="dashboard-users dashboard-section"><p class="loading-state">Загружаем заявки…</p></div>
    </section>`;
  }

  async function loadAdminRoleApplicationStatus() {
    const form = document.getElementById("admin-role-application-form");
    const statusBox = document.getElementById("admin-role-application-status");
    if (!form || !statusBox) return;
    try {
      const application = await api("/api/account/admin-application");
      if (!application) {
        form.hidden = false;
        statusBox.textContent = "";
        return;
      }
      form.hidden = application.status === "Pending";
      const status = application.status === "Pending" ? "Ожидает рассмотрения"
        : application.status === "Approved" ? "Одобрена" : "Отклонена";
      statusBox.innerHTML = `<p>${escapeHtml(status)}${application.reviewNote ? ` · ${escapeHtml(application.reviewNote)}` : ""}</p>`;
    } catch (error) {
      statusBox.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  function resultDate(value) {
    const date = new Date(`${value}T00:00:00`);
    return Number.isNaN(date.valueOf()) ? escapeHtml(value) : date.toLocaleDateString();
  }

  function resultCard(result, editable) {
    return `<article class="dashboard-result">
      <strong>${escapeHtml(result.subject)}</strong>
      <span class="result-score">${escapeHtml(result.score)} / ${escapeHtml(result.maxScore)}</span>
      <small>${resultDate(result.resultDate)}${result.period ? ` · ${escapeHtml(result.period)}` : ""}</small>
      <p>${escapeHtml(result.comment || "Комментария нет")}</p>
      ${editable ? `<div class="dashboard-result-actions">
        <button class="dashboard-action" type="button" data-edit-result="${escapeHtml(result.id)}">Изменить</button>
        <button class="dashboard-action danger" type="button" data-delete-result="${escapeHtml(result.id)}">Удалить</button>
      </div>` : ""}
    </article>`;
  }

  function renderResultsList(results, editable = false) {
    return results.length
      ? `<div class="dashboard-result-list">${results.map(result => resultCard(result, editable)).join("")}</div>`
      : `<div class="dashboard-empty">Результатов пока нет.</div>`;
  }

  function renderParent() {
    content.innerHTML = `${dashboardHeading("Мои дети", "Добавьте аккаунт ребёнка или откройте его результаты.")}
      <div id="dashboard-notice" class="dashboard-notice" role="status" hidden></div>
      <div class="dashboard-grid">
        <section class="dashboard-panel">
          <h2>Добавить ученика</h2>
          <form id="child-create-form" class="dashboard-form">
            <label>Имя ученика<input name="fullName" required maxlength="120" autocomplete="name"></label>
            <label>Номер телефона ученика<input name="phone" required inputmode="tel" placeholder="+992XXXXXXXXX"></label>
            <label>Пароль для входа<input name="password" required type="password" minlength="8" maxlength="128" autocomplete="new-password"></label>
            <div class="form-row-2">
              <label>Пол<select name="gender"><option value="">Не указан</option><option value="Male">Мужской</option><option value="Female">Женский</option></select></label>
              <label>Дата рождения<input name="birthDate" type="date" max="${todayIso()}"></label>
            </div>
            <button class="submit-button" type="submit">Создать аккаунт ученика</button>
          </form>
        </section>
        <section class="dashboard-panel">
          <h2>Мои дети</h2>
          <div id="children-list" class="dashboard-child-list"><p class="loading-state">Загружаем учеников…</p></div>
        </section>
      </div>
      <section id="parent-results" class="dashboard-panel dashboard-section" hidden></section>
      <section class="dashboard-panel dashboard-section">
        <h2>Запросы от учебных центров</h2>
        <div id="parent-center-enrollments"><p class="loading-state">Загружаем запросы…</p></div>
      </section>
      <section class="dashboard-panel dashboard-section">
        <h2>Запросы на привязку аккаунта ученика</h2>
        <div id="student-link-requests"><p class="loading-state">Загружаем запросы…</p></div>
      </section>
      ${centerApplicationPanel()}`;
    content.insertAdjacentHTML("beforeend", adminRoleApplicationPanel());
    loadChildren();
    loadParentCenterData();
    loadAdminRoleApplicationStatus();
  }

  async function loadChildren() {
    const list = document.getElementById("children-list");
    try {
      const children = await api("/api/parent/children");
      list.innerHTML = children.length ? children.map(child => `
        <article class="dashboard-child">
          <span><strong>${escapeHtml(child.fullName)}</strong><small>${escapeHtml([child.phone, personalDetailsText(child)].filter(Boolean).join(" · "))}</small></span>
          <button class="dashboard-action primary" type="button" data-child-results="${escapeHtml(child.id)}">Результаты</button>
        </article>`).join("") : `<div class="dashboard-empty">Вы ещё не добавили детей.</div>`;
    } catch (error) {
      list.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadParentCenterData() {
      try {
        const [centers, applications, requests, linkRequests] = await Promise.all([
          api("/api/center/available"),
          api("/api/center-applications/mine"),
          api("/api/parent/center-enrollment-requests"),
          api("/api/parent/student-link-requests")
        ]);
        const claimSelect = document.getElementById("center-claim-select");
        claimSelect.innerHTML = `<option value="">Подать заявку на новый центр</option>${centers.map(center =>
          `<option value="${escapeHtml(center.id)}">${escapeHtml(center.name)} · ${escapeHtml(center.district)}</option>`
        ).join("")}`;
        const categories = await api("/api/categories");
        document.getElementById("center-category-select").innerHTML =
          `<option value="">Выберите направление</option>${categories.map(category =>
            `<option value="${escapeHtml(category.name)}">${escapeHtml(category.name)}</option>`
          ).join("")}`;
        const newCenterFields = document.getElementById("new-center-fields");
        const updateNewCenterVisibility = () => {
          const isNew = !claimSelect.value;
          newCenterFields.hidden = !isNew;
          newCenterFields.querySelectorAll("input, select").forEach(field => { field.required = isNew && !["landmark", "age", "phone"].includes(field.name); });
        };
        claimSelect.onchange = updateNewCenterVisibility;
        updateNewCenterVisibility();
        document.getElementById("center-applications-list").innerHTML = applications.length
          ? applications.map(application => `<article class="dashboard-user-row">
              <span><strong>${escapeHtml(application.centerName || "Учебный центр")}</strong><small>${escapeHtml(application.createdAt.slice(0, 10))}</small></span>
              <span>${escapeHtml(application.status === "Pending" ? "На проверке" : application.status === "Approved" ? "Одобрена" : "Отклонена")}</span>
              <small>${escapeHtml(application.reviewNote || "")}</small>
            </article>`).join("")
          : `<div class="dashboard-empty">Заявок пока нет.</div>`;
        document.getElementById("parent-center-enrollments").innerHTML = requests.length
          ? requests.map(request => `<article class="dashboard-user-row">
              <span><strong>${escapeHtml(request.studentName)}</strong><small>${escapeHtml(request.centerName || "Учебный центр")}</small></span>
              ${request.status === "Approved"
                ? `<div class="dashboard-actions"><small>Доступ разрешён</small>
                    <button class="dashboard-action danger" type="button" data-enrollment-student="${escapeHtml(request.studentId)}" data-enrollment-center="${escapeHtml(request.centerId)}" data-enrollment-approve="false" data-enrollment-revoke="true">Отключить центр</button>
                  </div>`
                : `<div class="dashboard-actions">
                    <button class="dashboard-action primary" type="button" data-enrollment-student="${escapeHtml(request.studentId)}" data-enrollment-center="${escapeHtml(request.centerId)}" data-enrollment-approve="true">Разрешить</button>
                    <button class="dashboard-action danger" type="button" data-enrollment-student="${escapeHtml(request.studentId)}" data-enrollment-center="${escapeHtml(request.centerId)}" data-enrollment-approve="false">Отклонить</button>
                  </div>`}
            </article>`).join("")
          : `<div class="dashboard-empty">Новых запросов нет.</div>`;
      document.getElementById("student-link-requests").innerHTML = linkRequests.length
          ? linkRequests.map(request => `<article class="dashboard-user-row">
              <span><strong>${escapeHtml(request.fullName)}</strong><small>${escapeHtml(request.phone)}</small></span>
              <div class="dashboard-actions">
                <button class="dashboard-action primary" type="button" data-student-link-id="${escapeHtml(request.studentId)}" data-student-link-approve="true">Подтвердить</button>
                <button class="dashboard-action danger" type="button" data-student-link-id="${escapeHtml(request.studentId)}" data-student-link-approve="false">Отклонить</button>
              </div>
            </article>`).join("")
          : `<div class="dashboard-empty">Запросов на привязку нет.</div>`;
      } catch (error) {
        document.getElementById("center-applications-list").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
        document.getElementById("parent-center-enrollments").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
        document.getElementById("student-link-requests").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
      }
  }

  async function loadParentResults(studentId) {
    const child = (await api("/api/parent/children")).find(item => item.id === studentId);
    const panel = document.getElementById("parent-results");
    panel.hidden = false;
    panel.innerHTML = `<h2>Результаты: ${escapeHtml(child?.fullName || "Ученик")}</h2><p class="loading-state">Загружаем результаты…</p>`;
    try {
      const results = await api(`/api/parent/children/${encodeURIComponent(studentId)}/results`);
      panel.innerHTML = `<h2>Результаты: ${escapeHtml(child?.fullName || "Ученик")}</h2>${renderResultsList(results)}`;
      panel.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      panel.innerHTML = `<h2>Результаты ученика</h2><p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function renderStudent() {
    content.innerHTML = `${dashboardHeading("Мои результаты", "Оценки и результаты, добавленные администрацией.")}
      <div id="dashboard-notice" class="dashboard-notice" role="status" hidden></div>
      <section class="dashboard-panel"><div id="student-results"><p class="loading-state">Загружаем результаты…</p></div></section>
      <section class="dashboard-panel dashboard-section">
        <h2>Привязать родителя</h2>
        <p>Подтверждение родителя нужно для записи на курсы и связи с учебным центром.</p>
        <div id="student-parent-link-status"><p class="loading-state">Проверяем связь…</p></div>
        <form id="student-parent-link-form" class="dashboard-form">
          <label>Телефон родителя<input name="parentPhone" required inputmode="tel" placeholder="+992XXXXXXXXX"></label>
          <button class="submit-button" type="submit">Отправить запрос родителю</button>
        </form>
      </section>
      ${adminRoleApplicationPanel()}`;
    loadStudentParentStatus();
    loadAdminRoleApplicationStatus();
    try {
      const results = await api("/api/student/results");
      document.getElementById("student-results").innerHTML = renderResultsList(results);
    } catch (error) {
      document.getElementById("student-results").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadStudentParentStatus() {
    try {
      const status = await api("/api/student/parent-link-status");
      const form = document.getElementById("student-parent-link-form");
      const statusBox = document.getElementById("student-parent-link-status");
      if (status.linked) {
        form.hidden = true;
        statusBox.innerHTML = `<p>Аккаунт связан с родителем: <strong>${escapeHtml(status.parentName || "")}</strong>.</p>`;
      } else {
        form.hidden = false;
        statusBox.textContent = status.requestStatus === "Pending"
          ? "Запрос отправлен. Ожидается подтверждение родителя."
          : status.requestStatus === "Rejected"
            ? "Предыдущий запрос отклонён. Можно отправить новый."
            : "Аккаунт пока не связан с родителем.";
      }
    } catch (error) {
      document.getElementById("student-parent-link-status").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  function renderCreateUserForm() {
    const isSuperAdmin = state.user.role === "SuperAdmin";
    const roles = isSuperAdmin ? allRoles : ["Parent", "Student"];
    return `<section class="dashboard-panel">
      <h2>Создать пользователя</h2>
      <form id="managed-user-form" class="dashboard-form">
        <label>Имя<input name="fullName" required maxlength="120"></label>
        <label>Номер телефона<input name="phone" required inputmode="tel" placeholder="+992XXXXXXXXX"></label>
        <label>Пароль<input name="password" required type="password" minlength="8" maxlength="128" autocomplete="new-password"></label>
        <div class="form-row-2">
              <label>Пол<select name="gender"><option value="">Не указан</option><option value="Male">Мужской</option><option value="Female">Женский</option></select></label>
              <label>Дата рождения<input name="birthDate" type="date" max="${todayIso()}"></label>
            </div>
        <label>Роль<select name="role">${roles.map(role => `<option value="${role}">${roleNames[role]}</option>`).join("")}</select></label>
        <label id="parent-select-wrap" ${roles[0] === "Student" ? "" : "hidden"}>Родитель ученика
          <select name="parentId"><option value="">Не назначен</option></select>
        </label>
        <button class="submit-button" type="submit">Создать аккаунт</button>
      </form>
    </section>`;
  }

  function renderAdmin(user) {
    content.innerHTML = `${dashboardHeading(
      user.role === "SuperAdmin" ? "Управление системой" : "Ученики и родители",
      user.role === "SuperAdmin" ? "Управляйте аккаунтами и результатами всех ролей." : "Создавайте аккаунты, связывайте детей с родителями и ведите оценки."
    )}
      <a class="control-link" href="/control.html"><span class="material-symbols-rounded" aria-hidden="true">monitoring</span><span><strong>Панель контроля</strong><small>Статистика, центры, заявки и отзывы</small></span><span class="material-symbols-rounded" aria-hidden="true">chevron_right</span></a>
      <div id="dashboard-notice" class="dashboard-notice" role="status" hidden></div>
      <div class="dashboard-grid">
        ${renderCreateUserForm()}
        <section class="dashboard-panel">
          <h2>Пользователи</h2>
          <form id="user-search-form" class="dashboard-form"><label>Поиск по имени или телефону<input name="search" maxlength="60" placeholder="Начните вводить…"></label></form>
          <div id="users-list" class="dashboard-users"><p class="loading-state">Загружаем пользователей…</p></div>
          <div id="users-pager" class="pager"></div>
        </section>
      </div>
      <section class="dashboard-panel dashboard-section">
        <h2>Заявки на подключение центров</h2>
        <div id="center-applications-review" class="dashboard-users"><p class="loading-state">Загружаем заявки…</p></div>
      </section>
      ${user.role === "SuperAdmin" ? `<section class="dashboard-panel dashboard-section">
        <h2>Заявки на роль Admin</h2>
        <div id="admin-role-applications-review" class="dashboard-users"><p class="loading-state">Загружаем заявки…</p></div>
      </section>` : ""}
      <section id="admin-results" class="dashboard-panel dashboard-section" hidden></section>`;
    loadManagedUsers();
    loadCenterApplications();
    if (user.role === "SuperAdmin") loadAdminRoleApplications();
  }

  function renderUserRows() {
    const isSuperAdmin = state.user.role === "SuperAdmin";
    const parents = state.users.filter(account => account.role === "Parent");
    if (!state.users.length) return `<div class="dashboard-empty">Пользователей пока нет.</div>`;
    return state.users.map(account => {
      const roleControl = isSuperAdmin
        ? `<select data-user-role="${escapeHtml(account.id)}" aria-label="Роль пользователя">
            ${allRoles.map(role => `<option value="${role}" ${role === account.role ? "selected" : ""}>${roleNames[role]}</option>`).join("")}
          </select>`
        : `<small>${escapeHtml(roleNames[account.role] || account.role)}</small>`;
      const parentControl = account.role === "Student"
        ? `<select data-parent-student="${escapeHtml(account.id)}" aria-label="Родитель ученика">
            <option value="">Не назначен</option>
            ${parents.map(parent => `<option value="${escapeHtml(parent.id)}" ${parent.id === account.parentId ? "selected" : ""}>${escapeHtml(parent.fullName)}</option>`).join("")}
          </select>`
        : "";
      return `<article class="dashboard-user-row user-row">
        <span class="user-name"><strong>${escapeHtml(account.fullName)}</strong><small>${escapeHtml(account.phone)}</small>${personalDetailsText(account) ? `<small class="user-details">${escapeHtml(personalDetailsText(account))}</small>` : ""}</span>
        <span class="user-controls">${roleControl}${parentControl}</span>
        <span class="user-status ${account.isActive ? "active" : "blocked"}">${account.isActive ? "Активен" : "Заблокирован"}</span>
        <div class="dashboard-actions">
          ${account.role === "Student" ? `<button class="dashboard-action primary" type="button" data-admin-results="${escapeHtml(account.id)}" data-student-name="${escapeHtml(account.fullName)}">Оценки</button>` : ""}
          <button class="dashboard-action ${account.isActive ? "danger" : ""}" type="button" data-toggle-active="${escapeHtml(account.id)}" data-active="${account.isActive}">${account.isActive ? "Заблокировать" : "Активировать"}</button>
        </div>
      </article>`;
    }).join("");
  }

  async function loadManagedUsers(page = state.userPage) {
    const base = state.user.role === "SuperAdmin" ? "/api/superadmin/users" : "/api/admin/users";
    const search = document.querySelector('#user-search-form [name="search"]')?.value.trim() || "";
    try {
      state.userPage = page;
      state.users = await api(`${base}?page=${page}&pageSize=${PAGE_SIZE}${search ? `&search=${encodeURIComponent(search)}` : ""}`);
      state.userTotal = state.lastTotal ?? state.users.length;
      document.getElementById("users-list").innerHTML = renderUserRows();
      const pages = Math.max(1, Math.ceil(state.userTotal / PAGE_SIZE));
      document.getElementById("users-pager").innerHTML = pages > 1
        ? `<button class="dashboard-action" type="button" data-users-page="${page - 1}" ${page <= 1 ? "disabled" : ""}>← Назад</button>
           <span>Страница ${page} из ${pages} · всего ${state.userTotal}</span>
           <button class="dashboard-action" type="button" data-users-page="${page + 1}" ${page >= pages ? "disabled" : ""}>Вперёд →</button>`
        : `<span>Всего: ${state.userTotal}</span>`;
      const parentSelect = document.querySelector('#managed-user-form [name="parentId"]');
      parentSelect.innerHTML = `<option value="">Не назначен</option>${state.users
        .filter(account => account.role === "Parent")
        .map(parent => `<option value="${escapeHtml(parent.id)}">${escapeHtml(parent.fullName)}</option>`).join("")}`;
    } catch (error) {
      document.getElementById("users-list").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadCenterApplications() {
    const list = document.getElementById("center-applications-review");
    try {
      const applications = await api("/api/admin/center-applications");
      list.innerHTML = applications.length
        ? applications.map(application => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(application.centerName || "Без названия")}</strong><small>${escapeHtml(application.fullName)} · ${escapeHtml(application.phone)}</small></span>
            <span><small>${escapeHtml(application.category || "Существующий центр")}</small><small>${escapeHtml(application.district || "")}</small></span>
            <small>${escapeHtml(application.address || "")}</small>
            <div class="dashboard-actions">
              <button class="dashboard-action primary" type="button" data-review-application="${escapeHtml(application.id)}" data-approve="true">Одобрить</button>
              <button class="dashboard-action danger" type="button" data-review-application="${escapeHtml(application.id)}" data-approve="false">Отклонить</button>
            </div>
          </article>`).join("")
        : `<div class="dashboard-empty">Новых заявок нет.</div>`;
    } catch (error) {
      list.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadAdminRoleApplications() {
    const list = document.getElementById("admin-role-applications-review");
    try {
      const applications = await api("/api/superadmin/admin-applications");
      list.innerHTML = applications.length
        ? applications.map(application => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(application.fullName)}</strong><small>${escapeHtml(application.phone)} · ${escapeHtml(roleNames[application.role] || application.role)}</small></span>
            <small>${escapeHtml(application.note || "Причина не указана")}</small>
            <div class="dashboard-actions">
              <button class="dashboard-action primary" type="button" data-review-admin-application="${escapeHtml(application.id)}" data-approve="true">Одобрить</button>
              <button class="dashboard-action danger" type="button" data-review-admin-application="${escapeHtml(application.id)}" data-approve="false">Отклонить</button>
            </div>
          </article>`).join("")
        : `<div class="dashboard-empty">Новых заявок нет.</div>`;
    } catch (error) {
      list.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadAdminResults(studentId, studentName) {
    state.selectedStudentId = studentId;
    const panel = document.getElementById("admin-results");
    panel.hidden = false;
    panel.innerHTML = `<h2>Оценки: ${escapeHtml(studentName)}</h2><p class="loading-state">Загружаем результаты…</p>`;
    try {
      state.results = await api(`/api/admin/students/${encodeURIComponent(studentId)}/results`);
      panel.innerHTML = `<h2>Оценки: ${escapeHtml(studentName)}</h2>
        <div id="admin-result-list">${renderResultsList(state.results, true)}</div>
        <form id="result-form" class="dashboard-form dashboard-section" data-student-id="${escapeHtml(studentId)}">
          <h2 id="result-form-title">Добавить результат</h2>
          <div class="catalog-filters">
            <label>Предмет<input name="subject" required maxlength="120"></label>
            <label>Балл<input name="score" type="number" min="0" step="0.01" required></label>
            <label>Максимум баллов<input name="maxScore" type="number" min="0.01" step="0.01" value="100" required></label>
            <label>Дата<input name="resultDate" type="date" value="${new Date().toISOString().slice(0, 10)}" required></label>
            <label>Период<input name="period" maxlength="80" placeholder="Например, 1-я четверть"></label>
          </div>
          <label>Комментарий<textarea name="comment" maxlength="1000"></textarea></label>
          <div class="dashboard-actions"><button class="submit-button dashboard-action primary" type="submit">Сохранить результат</button></div>
        </form>`;
      panel.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      panel.innerHTML = `<h2>Оценки ученика</h2><p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function renderPartner() {
    content.innerHTML = `${dashboardHeading("Кабинет центра", "Управляйте учителями и учениками своего учебного центра.")}
      <div id="dashboard-notice" class="dashboard-notice" role="status" hidden></div>
      <section class="dashboard-panel">
        <label class="dashboard-form">Мой центр<select id="partner-center-select"><option>Загружаем…</option></select></label>
      </section>
      <div id="center-management" class="dashboard-section"><p class="loading-state">Загружаем центр…</p></div>`;
    content.insertAdjacentHTML("beforeend", adminRoleApplicationPanel());
    loadAdminRoleApplicationStatus();
    try {
      const centers = await api("/api/center/overview");
      const select = document.getElementById("partner-center-select");
      if (!centers.length) {
        select.innerHTML = `<option value="">Нет подключённого центра</option>`;
        document.getElementById("center-management").innerHTML = centerApplicationPanel();
        await loadPartnerCenterApplications();
        return;
      }
      select.innerHTML = centers.map(center =>
        `<option value="${escapeHtml(center.id)}">${escapeHtml(center.name)}${center.verified ? "" : " · без значка «Проверено»"}</option>`
      ).join("");
      state.centers = centers;
      state.centerId = centers[0].id;
      await loadCenterManagement(state.centerId);
    } catch (error) {
      document.getElementById("center-management").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadPartnerCenterApplications() {
    try {
      const [centers, categories, applications] = await Promise.all([
        api("/api/center/available"),
        api("/api/categories"),
        api("/api/center-applications/mine")
      ]);
      const claimSelect = document.getElementById("center-claim-select");
      claimSelect.innerHTML = `<option value="">Подать заявку на новый центр</option>${centers.map(center =>
        `<option value="${escapeHtml(center.id)}">${escapeHtml(center.name)} · ${escapeHtml(center.district)}</option>`
      ).join("")}`;
      document.getElementById("center-category-select").innerHTML =
        `<option value="">Выберите направление</option>${categories.map(category =>
          `<option value="${escapeHtml(category.name)}">${escapeHtml(category.name)}</option>`
        ).join("")}`;
      const newCenterFields = document.getElementById("new-center-fields");
      const updateVisibility = () => {
        const isNew = !claimSelect.value;
        newCenterFields.hidden = !isNew;
        newCenterFields.querySelectorAll("input, select").forEach(field => {
          field.required = isNew && !["landmark", "age", "phone"].includes(field.name);
        });
      };
      claimSelect.onchange = updateVisibility;
      updateVisibility();
      document.getElementById("center-applications-list").innerHTML = applications.length
        ? applications.map(application => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(application.centerName || "Учебный центр")}</strong><small>${escapeHtml(application.createdAt.slice(0, 10))}</small></span>
            <span>${escapeHtml(application.status === "Pending" ? "На проверке" : application.status === "Approved" ? "Одобрена" : "Отклонена")}</span>
            <small>${escapeHtml(application.reviewNote || "")}</small>
          </article>`).join("")
        : `<div class="dashboard-empty">Заявок пока нет.</div>`;
    } catch (error) {
      document.getElementById("center-applications-list").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  function centerProfilePanel(center) {
    return `<section class="dashboard-panel dashboard-section">
      <h2>Профиль центра</h2>
      <p>Телефон и описание видят родители на странице центра. Рейтинг считается только из настоящих отзывов${center.reviews ? ` (сейчас ${escapeHtml(Number(center.rating).toFixed(1))}, отзывов: ${escapeHtml(center.reviews)})` : ""}.</p>
      <div class="dashboard-photo">
        ${center.image ? `<img src="${escapeHtml(center.image)}" alt="Фото центра">` : `<span class="dashboard-empty">Фото ещё нет</span>`}
        <form id="center-photo-form" class="dashboard-form">
          <label>Фото центра (JPEG, PNG или WebP, до 3 МБ)<input name="photo" type="file" accept="image/jpeg,image/png,image/webp" required></label>
          <button class="submit-button" type="submit">Загрузить фото</button>
        </form>
        ${center.image ? `<button class="dashboard-action danger" type="button" data-delete-photo>Удалить фото</button>` : ""}
      </div>
      <form id="center-profile-form" class="dashboard-form dashboard-section">
        <label>Телефон центра<input name="phone" inputmode="tel" placeholder="+992XXXXXXXXX" value="${escapeHtml(center.phone || "")}"></label>
        <label>Цена от (сомони в месяц)<input name="minPrice" type="number" min="0" max="100000" step="1" value="${escapeHtml(center.minPrice ?? "")}"></label>
        <label>Описание<textarea name="description" maxlength="2000">${escapeHtml(center.description || "")}</textarea></label>
        <label>Telegram chat id для заявок <small>(необязательно: бот пришлёт сообщение о каждой новой заявке)</small>
          <input name="telegramChatId" inputmode="numeric" value="${escapeHtml(center.telegramChatId || "")}"></label>
        <button class="submit-button" type="submit">Сохранить профиль</button>
      </form>
    </section>
    <section class="dashboard-panel dashboard-section">
      <h2>Заявки родителей</h2>
      <div id="center-leads" class="dashboard-users"><p class="loading-state">Загружаем заявки…</p></div>
    </section>`;
  }

  async function loadCenterLeads(centerId) {
    const box = document.getElementById("center-leads");
    if (!box) return;
    try {
      const leads = (await api("/api/partner/leads")).filter(lead => lead.centerId === centerId);
      box.innerHTML = leads.length
        ? leads.map(lead => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(lead.parentName)}</strong><small>${escapeHtml(lead.phone)} · ребёнок ${escapeHtml(lead.childAge)} лет</small></span>
            <span><small>${escapeHtml(lead.course || "")}</small><small>${escapeHtml(lead.promoCode)} · ${escapeHtml(new Date(lead.createdAt).toLocaleDateString())}</small></span>
            <small>${escapeHtml(lead.comment || "")}</small>
            <select class="lead-status-select" data-lead-status="${escapeHtml(lead.id)}" aria-label="Статус заявки">
              ${lead.status === "New" || lead.status === "Dispute" ? `<option value="" selected>${escapeHtml(leadStatusNames[lead.status])}</option>` : ""}
              ${centerLeadStatuses.map(status => `<option value="${status}" ${status === lead.status ? "selected" : ""}>${escapeHtml(leadStatusNames[status])}</option>`).join("")}
            </select>
          </article>`).join("")
        : `<div class="dashboard-empty">Заявок пока нет. Родитель получит SMS, когда вы измените статус заявки.</div>`;
    } catch (error) {
      box.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadCenterManagement(centerId) {
    state.centerId = centerId;
    try {
      state.centers = await api("/api/center/overview");
    } catch {
      // профиль не критичен для остальных панелей
    }
    const current = (state.centers || []).find(center => center.id === centerId) || {};
    const root = document.getElementById("center-management");
    root.innerHTML = `${centerProfilePanel(current)}<div class="dashboard-grid">
      <section class="dashboard-panel">
        <h2>Добавить учителя</h2>
        <p>Создайте аккаунт и сразу предоставьте доступ к ученикам центра.</p>
        <form id="center-teacher-form" class="dashboard-form">
          <label>Имя учителя<input name="fullName" required maxlength="120"></label>
          <label>Телефон учителя<input name="phone" required inputmode="tel" placeholder="+992XXXXXXXXX"></label>
          <label>Пароль для входа<input name="password" required type="password" minlength="8" maxlength="128" autocomplete="new-password"></label>
          <button class="submit-button" type="submit">Создать аккаунт учителя</button>
        </form>
        <div id="center-teachers" class="dashboard-users dashboard-section"><p class="loading-state">Загружаем учителей…</p></div>
      </section>
      <section class="dashboard-panel">
        <h2>Ученики центра</h2>
        <form id="center-student-request-form" class="dashboard-form">
          <label>Телефон ученика для запроса родителю<input name="phone" required inputmode="tel" placeholder="+992XXXXXXXXX"></label>
          <button class="submit-button" type="submit">Запросить разрешение родителя</button>
        </form>
        <div id="center-students" class="dashboard-child-list dashboard-section"><p class="loading-state">Загружаем учеников…</p></div>
      </section>
    </div>
    <section id="center-results" class="dashboard-panel dashboard-section" hidden></section>`;
    loadCenterLeads(centerId);
    try {
      const [teachers, students] = await Promise.all([
        api(`/api/center/${encodeURIComponent(centerId)}/teachers`),
        api(`/api/center/${encodeURIComponent(centerId)}/students`)
      ]);
      document.getElementById("center-teachers").innerHTML = teachers.length
        ? teachers.map(teacher => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(teacher.fullName)}</strong><small>${escapeHtml(teacher.phone)}</small></span>
            <span>${escapeHtml(teacher.status === "Pending" ? "Запрос ожидает подтверждения" : teacher.status === "Approved" ? "Доступ активен" : "Запрос отклонён")}</span>
            ${teacher.status === "Pending" ? `<div class="dashboard-actions">
              <button class="dashboard-action primary" type="button" data-review-teacher="${escapeHtml(teacher.id)}" data-approve="true">Разрешить</button>
              <button class="dashboard-action danger" type="button" data-review-teacher="${escapeHtml(teacher.id)}" data-approve="false">Отклонить</button>
            </div>` : ""}
          </article>`).join("")
        : `<div class="dashboard-empty">Учителей пока нет. Учитель также может отправить запрос самостоятельно.</div>`;
      renderCenterStudentRows(students, "center-students");
    } catch (error) {
      document.getElementById("center-teachers").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
      document.getElementById("center-students").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  function renderCenterStudentRows(students, containerId) {
    document.getElementById(containerId).innerHTML = students.length
      ? students.map(student => `<article class="dashboard-child">
          <span><strong>${escapeHtml(student.fullName)}</strong><small>${escapeHtml(student.phone)}</small></span>
          <button class="dashboard-action primary" type="button" data-center-student-results="${escapeHtml(student.id)}" data-student-name="${escapeHtml(student.fullName)}">Оценки</button>
        </article>`).join("")
      : `<div class="dashboard-empty">После разрешения родителя ученики появятся здесь.</div>`;
  }

  async function renderTeacher() {
    content.innerHTML = `${dashboardHeading("Кабинет учителя", "Запросите доступ к центру или откройте список назначенных учеников.")}
      <div id="dashboard-notice" class="dashboard-notice" role="status" hidden></div>
      <section class="dashboard-panel">
        <h2>Запросить доступ к центру</h2>
        <form id="teacher-center-request-form" class="dashboard-form">
          <label>Учебный центр<select name="centerId" id="teacher-center-select" required><option value="">Загружаем центры…</option></select></label>
          <button class="submit-button" type="submit">Отправить запрос</button>
        </form>
        <div id="teacher-memberships" class="dashboard-users dashboard-section"><p class="loading-state">Загружаем запросы…</p></div>
      </section>
      <section class="dashboard-panel dashboard-section">
        <h2>Ученики центра</h2>
        <div id="teacher-students" class="dashboard-child-list"><div class="dashboard-empty">Сначала выберите одобренный центр.</div></div>
      </section>
      <section id="center-results" class="dashboard-panel dashboard-section" hidden></section>`;
    content.insertAdjacentHTML("beforeend", adminRoleApplicationPanel());
    loadAdminRoleApplicationStatus();
    try {
      const [centers, memberships] = await Promise.all([
        api("/api/centers"),
        api("/api/teacher/centers")
      ]);
      document.getElementById("teacher-center-select").innerHTML =
        `<option value="">Выберите центр</option>${centers.map(center =>
          `<option value="${escapeHtml(center.id)}">${escapeHtml(center.name)} · ${escapeHtml(center.district)}</option>`
        ).join("")}`;
      document.getElementById("teacher-memberships").innerHTML = memberships.length
        ? memberships.map(center => `<article class="dashboard-user-row">
            <span><strong>${escapeHtml(center.name)}</strong><small>${escapeHtml(center.category)} · ${escapeHtml(center.district)}</small></span>
            <span>${escapeHtml(center.status === "Pending" ? "Ожидает подтверждения" : center.status === "Approved" ? "Доступ разрешён" : "Запрос отклонён")}</span>
            ${center.status === "Approved" ? `<button class="dashboard-action primary" type="button" data-open-teacher-center="${escapeHtml(center.id)}">Показать учеников</button>` : ""}
          </article>`).join("")
        : `<div class="dashboard-empty">Запросов пока нет.</div>`;
    } catch (error) {
      document.getElementById("teacher-memberships").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadTeacherStudents(centerId) {
    state.centerId = centerId;
    try {
      const students = await api(`/api/center/${encodeURIComponent(centerId)}/students`);
      renderCenterStudentRows(students, "teacher-students");
    } catch (error) {
      document.getElementById("teacher-students").innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  async function loadCenterStudentResults(studentId, studentName) {
    state.centerResultsStudentId = studentId;
    state.centerResultsName = studentName;
    const panel = document.getElementById("center-results");
    panel.hidden = false;
    panel.innerHTML = `<h2>Оценки: ${escapeHtml(studentName)}</h2><p class="loading-state">Загружаем результаты…</p>`;
    try {
      state.results = await api(`/api/center/${encodeURIComponent(state.centerId)}/students/${encodeURIComponent(studentId)}/results`);
      panel.innerHTML = `<h2>Оценки: ${escapeHtml(studentName)}</h2>
        <div class="dashboard-result-list">${state.results.length ? state.results.map(result => `<article class="dashboard-result">
          <strong>${escapeHtml(result.subject)}</strong><span class="result-score">${escapeHtml(result.score)} / ${escapeHtml(result.maxScore)}</span>
          <small>${resultDate(result.resultDate)}${result.period ? ` · ${escapeHtml(result.period)}` : ""}</small>
          <p>${escapeHtml(result.comment || "Комментария нет")}</p>
          <div class="dashboard-result-actions">
            <button class="dashboard-action" type="button" data-center-edit-result="${escapeHtml(result.id)}">Изменить</button>
            <button class="dashboard-action danger" type="button" data-center-delete-result="${escapeHtml(result.id)}">Удалить</button>
          </div>
        </article>`).join("") : `<div class="dashboard-empty">Результатов пока нет.</div>`}</div>
        <form id="center-result-form" class="dashboard-form dashboard-section" data-student-id="${escapeHtml(studentId)}">
          <h2 id="center-result-form-title">Добавить результат</h2>
          <div class="catalog-filters">
            <label>Предмет<input name="subject" required maxlength="120"></label>
            <label>Балл<input name="score" type="number" min="0" step="0.01" required></label>
            <label>Максимум баллов<input name="maxScore" type="number" min="0.01" step="0.01" value="100" required></label>
            <label>Дата<input name="resultDate" type="date" value="${new Date().toISOString().slice(0, 10)}" required></label>
            <label>Период<input name="period" maxlength="80"></label>
          </div>
          <label>Комментарий<textarea name="comment" maxlength="1000"></textarea></label>
          <button class="submit-button" type="submit">Сохранить результат</button>
        </form>`;
      panel.scrollIntoView({ behavior: "smooth", block: "start" });
    } catch (error) {
      panel.innerHTML = `<h2>Оценки ученика</h2><p class="error-state">${escapeHtml(error.message)}</p>`;
    }
  }

  function scrollToHash() {
    if (!location.hash) return;
    const target = document.getElementById(location.hash.slice(1));
    if (target) target.scrollIntoView({ behavior: "smooth", block: "start" });
    else if (location.hash === "#center-application" && state.user) {
      const notice = document.getElementById("dashboard-notice");
      if (notice) notice.textContent = "Заявку на центр подают с аккаунта родителя или владельца центра. Зарегистрируйтесь под таким аккаунтом.";
    }
  }

  async function start() {
    try {
      state.user = await api("/api/auth/me");
      if (state.user.role === "Parent") renderParent();
      else if (state.user.role === "Student") await renderStudent();
      else if (state.user.role === "Admin" || state.user.role === "SuperAdmin") renderAdmin(state.user);
      else if (state.user.role === "Partner") await renderPartner();
      else if (state.user.role === "Teacher") await renderTeacher();
      else {
        content.innerHTML = `${dashboardHeading("Личный кабинет", "Для этой роли отдельная панель пока недоступна.")}
          <div id="dashboard-notice" class="dashboard-notice" role="status"></div>
          <p>Партнёрские заявки доступны через кабинет учебного центра.</p>`;
      }
    } catch (error) {
      if (error.status === 401) {
        content.innerHTML = `<section class="dashboard-panel dashboard-login">
          <h1>Войдите в личный кабинет</h1>
          <p>Результаты и управление аккаунтами доступны после входа.</p>
          <a class="filter-button" href="/?login=1&return=${encodeURIComponent(location.pathname + location.hash)}">Войти в ILM</a>
        </section>`;
      } else {
        content.innerHTML = `<p class="error-state">${escapeHtml(error.message)}</p>`;
      }
    }
  }

  content.addEventListener("submit", async event => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) return;
    event.preventDefault();
    const data = new FormData(form);

    try {
      if (form.id === "child-create-form") {
        await api("/api/parent/children", {
          method: "POST",
          body: JSON.stringify({
            fullName: data.get("fullName"),
            phone: data.get("phone"),
            password: data.get("password"),
            ...personalDetailsFrom(data)
          })
        });
        form.reset();
        await loadChildren();
        notify("Аккаунт ученика создан.");
      } else if (form.id === "managed-user-form") {
        const role = String(data.get("role"));
        await api("/api/admin/users", {
          method: "POST",
          body: JSON.stringify({
            fullName: data.get("fullName"),
            phone: data.get("phone"),
            password: data.get("password"),
            role,
            parentId: role === "Student" ? data.get("parentId") || null : null,
            ...personalDetailsFrom(data)
          })
        });
        form.reset();
        document.getElementById("parent-select-wrap").hidden = true;
        await loadManagedUsers();
        notify("Аккаунт создан.");
      } else if (form.id === "center-profile-form") {
        const price = String(data.get("minPrice") || "");
        await api(`/api/center/${encodeURIComponent(state.centerId)}/profile`, {
          method: "PUT",
          body: JSON.stringify({
            phone: data.get("phone"),
            description: data.get("description"),
            minPrice: price === "" ? null : Number(price),
            telegramChatId: data.get("telegramChatId")
          })
        });
        notify("Профиль центра сохранён.");
        await loadCenterManagement(state.centerId);
      } else if (form.id === "center-photo-form") {
        const file = data.get("photo");
        if (!(file instanceof File) || !file.size) throw new Error("Выберите файл с фотографией");
        if (file.size > 3 * 1024 * 1024) throw new Error("Фото должно быть не больше 3 МБ");
        const body = new FormData();
        body.append("photo", file);
        await api(`/api/center/${encodeURIComponent(state.centerId)}/photo`, { method: "POST", body });
        notify("Фото загружено.");
        await loadCenterManagement(state.centerId);
      } else if (form.id === "user-search-form") {
        await loadManagedUsers(1);
      } else if (form.id === "center-application-form") {
        const centerId = String(data.get("centerId") || "");
        await api("/api/center-applications", {
          method: "POST",
          body: JSON.stringify({
            centerId: centerId || null,
            name: centerId ? null : data.get("name"),
            category: centerId ? null : data.get("category"),
            district: centerId ? null : data.get("district"),
            address: centerId ? null : data.get("address"),
            landmark: centerId ? null : data.get("landmark"),
            age: centerId ? null : data.get("age"),
            phone: centerId ? null : data.get("phone"),
            lat: centerId ? null : Number(data.get("lat")),
            lng: centerId ? null : Number(data.get("lng"))
          })
        });
        form.reset();
        if (state.user.role === "Partner")
          await renderPartner();
        else
          await loadParentCenterData();
        notify("Заявка отправлена на проверку.");
      } else if (form.id === "admin-role-application-form") {
        await api("/api/account/admin-application", {
          method: "POST",
          body: JSON.stringify({ note: data.get("note") })
        });
        form.reset();
        await loadAdminRoleApplicationStatus();
        notify("Заявка отправлена SuperAdmin.");
      } else if (form.id === "student-parent-link-form") {
        await api("/api/student/parent-link-requests", {
          method: "POST",
          body: JSON.stringify({ parentPhone: data.get("parentPhone") })
        });
        form.reset();
        await loadStudentParentStatus();
        notify("Если аккаунт родителя найден, запрос отправлен ему.");
      } else if (form.id === "center-teacher-form") {
        await api(`/api/center/${encodeURIComponent(state.centerId)}/teachers`, {
          method: "POST",
          body: JSON.stringify({
            fullName: data.get("fullName"),
            phone: data.get("phone"),
            password: data.get("password")
          })
        });
        form.reset();
        await loadCenterManagement(state.centerId);
        notify("Аккаунт учителя создан и подключён к центру.");
      } else if (form.id === "center-student-request-form") {
        await api(`/api/center/${encodeURIComponent(state.centerId)}/student-requests`, {
          method: "POST",
          body: JSON.stringify({ phone: data.get("phone") })
        });
        form.reset();
        notify("Если ученик связан с родителем, запрос отправлен ему на подтверждение.");
      } else if (form.id === "teacher-center-request-form") {
        await api("/api/teacher/center-requests", {
          method: "POST",
          body: JSON.stringify({ centerId: data.get("centerId") })
        });
        await renderTeacher();
        notify("Запрос отправлен центру.");
      } else if (form.id === "result-form") {
        const resultId = form.dataset.resultId;
        const body = JSON.stringify({
          subject: data.get("subject"),
          score: Number(data.get("score")),
          maxScore: Number(data.get("maxScore")),
          resultDate: data.get("resultDate"),
          period: data.get("period"),
          comment: data.get("comment")
        });
        if (resultId)
          await api(`/api/admin/results/${encodeURIComponent(resultId)}`, { method: "PUT", body });
        else
          await api(`/api/admin/students/${encodeURIComponent(form.dataset.studentId)}/results`, { method: "POST", body });
        await loadAdminResults(state.selectedStudentId, document.getElementById("admin-results").querySelector("h2").textContent.replace(/^Оценки:\s*/, ""));
        notify("Результат сохранён.");
      } else if (form.id === "center-result-form") {
        const resultId = form.dataset.resultId;
        const body = JSON.stringify({
          subject: data.get("subject"),
          score: Number(data.get("score")),
          maxScore: Number(data.get("maxScore")),
          resultDate: data.get("resultDate"),
          period: data.get("period"),
          comment: data.get("comment")
        });
        if (resultId)
          await api(`/api/center/${encodeURIComponent(state.centerId)}/results/${encodeURIComponent(resultId)}`, { method: "PUT", body });
        else
          await api(`/api/center/${encodeURIComponent(state.centerId)}/students/${encodeURIComponent(state.centerResultsStudentId)}/results`, { method: "POST", body });
        await loadCenterStudentResults(state.centerResultsStudentId, state.centerResultsName);
        notify("Результат сохранён.");
      }
    } catch (error) {
      notify(error.message, true);
    }
  });

  content.addEventListener("change", async event => {
    const select = event.target;
    if (!(select instanceof HTMLSelectElement)) return;
    try {
      if (select.dataset.leadStatus && select.value) {
        await api(`/api/partner/leads/${encodeURIComponent(select.dataset.leadStatus)}/status`, {
          method: "PATCH",
          body: JSON.stringify({ status: select.value })
        });
        notify("Статус обновлён, родитель получит уведомление.");
        await loadCenterLeads(state.centerId);
      } else if (select.id === "partner-center-select" && select.value) {
        await loadCenterManagement(select.value);
      } else if (select.matches("[name=role]")) {
        document.getElementById("parent-select-wrap").hidden = select.value !== "Student";
      } else if (select.matches("[data-user-role]")) {
        const userId = select.dataset.userRole;
        const account = state.users.find(item => item.id === userId);
        await api(`/api/superadmin/users/${encodeURIComponent(userId)}/role`, {
          method: "PATCH",
          body: JSON.stringify({ role: select.value, parentId: select.value === "Student" ? account?.parentId || null : null })
        });
        await loadManagedUsers();
        notify("Роль пользователя обновлена.");
      } else if (select.matches("[data-parent-student]")) {
        await api(`/api/admin/students/${encodeURIComponent(select.dataset.parentStudent)}/parent`, {
          method: "PATCH",
          body: JSON.stringify({ parentId: select.value || null })
        });
        await loadManagedUsers();
        notify("Связь с родителем обновлена.");
      }
    } catch (error) {
      notify(error.message, true);
      await loadManagedUsers();
    }
  });

  content.addEventListener("click", async event => {
    const button = event.target.closest("button");
    if (!button) return;
    try {
      if (button.dataset.childResults) {
        await loadParentResults(button.dataset.childResults);
      } else if (button.dataset.adminResults) {
        await loadAdminResults(button.dataset.adminResults, button.dataset.studentName);
      } else if (button.dataset.enrollmentStudent) {
        await api(`/api/parent/center-enrollment-requests/${encodeURIComponent(button.dataset.enrollmentCenter)}/${encodeURIComponent(button.dataset.enrollmentStudent)}`, {
          method: "PATCH",
          body: JSON.stringify({ approve: button.dataset.enrollmentApprove === "true" })
        });
        await loadParentCenterData();
        notify(button.dataset.enrollmentRevoke === "true"
          ? "Доступ центра закрыт."
          : button.dataset.enrollmentApprove === "true" ? "Разрешение центру выдано." : "Запрос отклонён.");
      } else if (button.dataset.studentLinkId) {
        await api(`/api/parent/student-link-requests/${encodeURIComponent(button.dataset.studentLinkId)}`, {
          method: "PATCH",
          body: JSON.stringify({ approve: button.dataset.studentLinkApprove === "true" })
        });
        await loadParentCenterData();
        await loadChildren();
        notify(button.dataset.studentLinkApprove === "true" ? "Ученик связан с аккаунтом." : "Запрос на привязку отклонён.");
      } else if (button.dataset.reviewApplication) {
        await api(`/api/admin/center-applications/${encodeURIComponent(button.dataset.reviewApplication)}`, {
          method: "PATCH",
          body: JSON.stringify({ approve: button.dataset.approve === "true", reviewNote: null })
        });
        await loadCenterApplications();
        notify(button.dataset.approve === "true" ? "Центр подключён." : "Заявка отклонена.");
      } else if (button.dataset.reviewAdminApplication) {
        await api(`/api/superadmin/admin-applications/${encodeURIComponent(button.dataset.reviewAdminApplication)}`, {
          method: "PATCH",
          body: JSON.stringify({ approve: button.dataset.approve === "true", reviewNote: null })
        });
        await loadAdminRoleApplications();
        await loadManagedUsers();
        notify(button.dataset.approve === "true" ? "Роль Admin назначена." : "Заявка отклонена.");
      } else if (button.dataset.reviewTeacher) {
        await api(`/api/center/${encodeURIComponent(state.centerId)}/teacher-requests/${encodeURIComponent(button.dataset.reviewTeacher)}`, {
          method: "PATCH",
          body: JSON.stringify({ approve: button.dataset.approve === "true" })
        });
        await loadCenterManagement(state.centerId);
        notify(button.dataset.approve === "true" ? "Учителю разрешён доступ." : "Запрос учителя отклонён.");
      } else if (button.dataset.usersPage) {
        await loadManagedUsers(Number(button.dataset.usersPage));
      } else if (button.dataset.deletePhoto !== undefined) {
        await api(`/api/center/${encodeURIComponent(state.centerId)}/photo`, { method: "DELETE" });
        notify("Фото удалено.");
        await loadCenterManagement(state.centerId);
      } else if (button.dataset.openTeacherCenter) {
        await loadTeacherStudents(button.dataset.openTeacherCenter);
      } else if (button.dataset.centerStudentResults) {
        await loadCenterStudentResults(button.dataset.centerStudentResults, button.dataset.studentName);
      } else if (button.dataset.toggleActive) {
        const userId = button.dataset.toggleActive;
        const isActive = button.dataset.active !== "true";
        const route = state.user.role === "SuperAdmin" ? "superadmin" : "admin";
        await api(`/api/${route}/users/${encodeURIComponent(userId)}/active`, {
          method: "PATCH",
          body: JSON.stringify({ isActive })
        });
        await loadManagedUsers();
        notify(isActive ? "Аккаунт активирован." : "Аккаунт заблокирован.");
      } else if (button.dataset.editResult) {
        const result = state.results.find(item => item.id === button.dataset.editResult);
        const form = document.getElementById("result-form");
        if (!result || !form) return;
        form.dataset.resultId = result.id;
        form.elements.subject.value = result.subject;
        form.elements.score.value = result.score;
        form.elements.maxScore.value = result.maxScore;
        form.elements.resultDate.value = result.resultDate;
        form.elements.period.value = result.period || "";
        form.elements.comment.value = result.comment || "";
        document.getElementById("result-form-title").textContent = "Изменить результат";
        form.querySelector("[type=submit]").textContent = "Сохранить изменения";
        form.scrollIntoView({ behavior: "smooth", block: "center" });
      } else if (button.dataset.deleteResult) {
        if (!window.confirm("Удалить этот результат?")) return;
        await api(`/api/admin/results/${encodeURIComponent(button.dataset.deleteResult)}`, { method: "DELETE" });
        const studentName = document.getElementById("admin-results").querySelector("h2").textContent.replace(/^Оценки:\s*/, "");
        await loadAdminResults(state.selectedStudentId, studentName);
        notify("Результат удалён.");
      } else if (button.dataset.centerEditResult) {
        const result = state.results.find(item => item.id === button.dataset.centerEditResult);
        const form = document.getElementById("center-result-form");
        if (!result || !form) return;
        form.dataset.resultId = result.id;
        form.elements.subject.value = result.subject;
        form.elements.score.value = result.score;
        form.elements.maxScore.value = result.maxScore;
        form.elements.resultDate.value = result.resultDate;
        form.elements.period.value = result.period || "";
        form.elements.comment.value = result.comment || "";
        document.getElementById("center-result-form-title").textContent = "Изменить результат";
        form.querySelector("[type=submit]").textContent = "Сохранить изменения";
        form.scrollIntoView({ behavior: "smooth", block: "center" });
      } else if (button.dataset.centerDeleteResult) {
        if (!window.confirm("Удалить этот результат?")) return;
        await api(`/api/center/${encodeURIComponent(state.centerId)}/results/${encodeURIComponent(button.dataset.centerDeleteResult)}`, { method: "DELETE" });
        await loadCenterStudentResults(state.centerResultsStudentId, state.centerResultsName);
        notify("Результат удалён.");
      }
    } catch (error) {
      notify(error.message, true);
    }
  });

  document.getElementById("dashboard-logout").addEventListener("click", async () => {
    try {
      await api("/api/auth/logout", { method: "POST" });
      window.location.assign("/");
    } catch (error) {
      notify(error.message, true);
    }
  });

  start().then(() => setTimeout(scrollToHash, 500));
})();
