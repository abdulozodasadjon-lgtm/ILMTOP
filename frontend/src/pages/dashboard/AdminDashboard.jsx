import { useState } from "react";
import { Link } from "react-router-dom";
import Icon from "../../components/Icon.jsx";
import { useT } from "../../i18n/preferences.jsx";
import { personalDetailsText } from "../../lib/format.js";
import { useAsync } from "../../lib/useAsync.js";
import {
  allRoles, AsyncBlock, DashboardHeading, Empty, GenderAndBirthDate, Notice, roleNames,
  useDashboard, useDashboardData, useForm, useSubmit
} from "./common.jsx";
import { ResultsEditor } from "./panels.jsx";

const PAGE_SIZE = 50;

function CreateUserForm({ parents, onCreated }) {
  const t = useT();
  const { user, request, notify } = useDashboard();
  const roles = user.role === "SuperAdmin" ? allRoles : ["Parent", "Student"];
  const initial = { fullName: "", phone: "", password: "", gender: "", birthDate: "", role: roles[0], parentId: "" };
  const { values, field, reset } = useForm(initial);
  const [submit, busy] = useSubmit(async () => {
    await request("/api/admin/users", {
      method: "POST",
      body: {
        fullName: values.fullName,
        phone: values.phone,
        password: values.password,
        role: values.role,
        parentId: values.role === "Student" ? values.parentId || null : null,
        gender: values.gender || null,
        birthDate: values.birthDate || null
      }
    });
    reset();
    onCreated();
    notify("Аккаунт создан.");
  });
  return (
    <section className="dashboard-panel">
      <h2>{t("Создать пользователя")}</h2>
      <form className="dashboard-form" onSubmit={submit}>
        <label>{t("Имя")}<input {...field("fullName")} required maxLength={120} /></label>
        <label>{t("Номер телефона")}<input {...field("phone")} required inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
        <label>{t("Пароль")}<input {...field("password")} required type="password" minLength={8} maxLength={128} autoComplete="new-password" /></label>
        <GenderAndBirthDate field={field} />
        <label>{t("Роль")}<select {...field("role")}>{roles.map(role => <option key={role} value={role}>{t(roleNames[role])}</option>)}</select></label>
        <label hidden={values.role !== "Student"}>{t("Родитель ученика")}
          <select {...field("parentId")}>
            <option value="">{t("Не назначен")}</option>
            {parents.map(parent => <option key={parent.id} value={parent.id}>{parent.fullName}</option>)}
          </select>
        </label>
        <button className="submit-button" type="submit" disabled={busy}>{t("Создать аккаунт")}</button>
      </form>
    </section>
  );
}

function UserRow({ account, parents, onChanged, onResults }) {
  const t = useT();
  const { user, request, notify } = useDashboard();
  const isSuperAdmin = user.role === "SuperAdmin";
  const details = personalDetailsText(account);

  async function change(action, message) {
    try {
      await action();
      notify(message);
    } catch (error) {
      notify(error.message, true);
    }
    onChanged();
  }

  const setRole = role => change(
    () => request(`/api/superadmin/users/${encodeURIComponent(account.id)}/role`, { method: "PATCH", body: { role, parentId: role === "Student" ? account.parentId || null : null } }),
    "Роль пользователя обновлена."
  );
  const setParent = parentId => change(
    () => request(`/api/admin/students/${encodeURIComponent(account.id)}/parent`, { method: "PATCH", body: { parentId: parentId || null } }),
    "Связь с родителем обновлена."
  );
  const toggleActive = () => change(
    () => request(`/api/${isSuperAdmin ? "superadmin" : "admin"}/users/${encodeURIComponent(account.id)}/active`, { method: "PATCH", body: { isActive: !account.isActive } }),
    account.isActive ? "Аккаунт заблокирован." : "Аккаунт активирован."
  );

  return (
    <article className="dashboard-user-row user-row">
      <span className="user-name">
        <strong>{account.fullName}</strong><small>{account.phone}</small>
        {details && <small className="user-details">{t(details)}</small>}
      </span>
      <span className="user-controls">
        {isSuperAdmin
          ? <select value={account.role} onChange={event => setRole(event.target.value)} aria-label={t("Роль пользователя")}>
            {allRoles.map(role => <option key={role} value={role}>{t(roleNames[role])}</option>)}
          </select>
          : <small>{t(roleNames[account.role] || account.role)}</small>}
        {account.role === "Student" && (
          <select value={account.parentId || ""} onChange={event => setParent(event.target.value)} aria-label={t("Родитель ученика")}>
            <option value="">{t("Не назначен")}</option>
            {parents.map(parent => <option key={parent.id} value={parent.id}>{parent.fullName}</option>)}
          </select>
        )}
      </span>
      <span className={`user-status ${account.isActive ? "active" : "blocked"}`}>{t(account.isActive ? "Активен" : "Заблокирован")}</span>
      <div className="dashboard-actions">
        {account.role === "Student" && <button className="dashboard-action primary" type="button" onClick={() => onResults(account)}>{t("Оценки")}</button>}
        <button className={`dashboard-action${account.isActive ? " danger" : ""}`} type="button" onClick={toggleActive}>{t(account.isActive ? "Заблокировать" : "Активировать")}</button>
      </div>
    </article>
  );
}

function Pager({ page, total, pageSize, onPage }) {
  const t = useT();
  const pages = Math.max(1, Math.ceil(total / pageSize));
  if (pages <= 1) return <div className="pager"><span>{t(`Всего: ${total}`)}</span></div>;
  return (
    <div className="pager">
      <button className="dashboard-action" type="button" disabled={page <= 1} onClick={() => onPage(page - 1)}>← {t("Назад")}</button>
      <span>{t(`Страница ${page} из ${pages} · всего ${total}`)}</span>
      <button className="dashboard-action" type="button" disabled={page >= pages} onClick={() => onPage(page + 1)}>{t("Вперёд")} →</button>
    </div>
  );
}

export { Pager };

function ApplicationsReview({ title, url, reviewUrl, renderInfo, approvedMessage, onReviewed }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const applications = useDashboardData(url);
  async function review(id, approve) {
    try {
      await request(reviewUrl(id), { method: "PATCH", body: { approve, reviewNote: null } });
      applications.reload();
      onReviewed?.();
      notify(approve ? approvedMessage : "Заявка отклонена.");
    } catch (error) {
      notify(error.message, true);
    }
  }
  return (
    <section className="dashboard-panel dashboard-section">
      <h2>{t(title)}</h2>
      <div className="dashboard-users">
        <AsyncBlock state={applications} loadingText="Загружаем заявки…">
          {list => list.length ? list.map(application => (
            <article key={application.id} className="dashboard-user-row">
              {renderInfo(application)}
              <div className="dashboard-actions">
                <button className="dashboard-action primary" type="button" onClick={() => review(application.id, true)}>{t("Одобрить")}</button>
                <button className="dashboard-action danger" type="button" onClick={() => review(application.id, false)}>{t("Отклонить")}</button>
              </div>
            </article>
          )) : <Empty>Новых заявок нет.</Empty>}
        </AsyncBlock>
      </div>
    </section>
  );
}

export default function AdminDashboard() {
  const t = useT();
  const { user, request } = useDashboard();
  const isSuperAdmin = user.role === "SuperAdmin";
  const [page, setPage] = useState(1);
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [student, setStudent] = useState(null);
  const base = isSuperAdmin ? "/api/superadmin/users" : "/api/admin/users";
  const users = useAsync(
    () => request(`${base}?page=${page}&pageSize=${PAGE_SIZE}${search ? `&search=${encodeURIComponent(search)}` : ""}`),
    [base, page, search]
  );
  const list = users.data?.data || [];
  const parents = list.filter(account => account.role === "Parent");

  return <>
    <DashboardHeading
      title={isSuperAdmin ? "Управление системой" : "Ученики и родители"}
      description={isSuperAdmin ? "Управляйте аккаунтами и результатами всех ролей." : "Создавайте аккаунты, связывайте детей с родителями и ведите оценки."}
    />
    <Link className="control-link" to="/control">
      <Icon name="monitoring" />
      <span><strong>{t("Панель контроля")}</strong><small>{t("Статистика, центры, заявки и отзывы")}</small></span>
      <Icon name="chevron_right" />
    </Link>
    <Notice />
    <div className="dashboard-grid">
      <CreateUserForm parents={parents} onCreated={users.reload} />
      <section className="dashboard-panel">
        <h2>{t("Пользователи")}</h2>
        <form className="dashboard-form" onSubmit={event => { event.preventDefault(); setPage(1); setSearch(searchInput.trim()); users.reload(); }}>
          <label>{t("Поиск по имени или телефону")}<input value={searchInput} onChange={event => setSearchInput(event.target.value)} maxLength={60} placeholder={t("Начните вводить…")} /></label>
        </form>
        <div id="users-list" className="dashboard-users">
          <AsyncBlock state={users} loadingText="Загружаем пользователей…">
            {() => list.length
              ? list.map(account => <UserRow key={account.id} account={account} parents={parents} onChanged={users.reload} onResults={setStudent} />)
              : <Empty>Пользователей пока нет.</Empty>}
          </AsyncBlock>
        </div>
        {users.data && <Pager page={page} total={users.data.total} pageSize={PAGE_SIZE} onPage={setPage} />}
      </section>
    </div>
    <ApplicationsReview
      title="Заявки на подключение центров"
      url="/api/admin/center-applications"
      reviewUrl={id => `/api/admin/center-applications/${encodeURIComponent(id)}`}
      approvedMessage="Центр подключён."
      renderInfo={application => <>
        <span><strong>{application.centerName || t("Без названия")}</strong><small>{application.fullName} · {application.phone}</small></span>
        <span><small>{t(application.category || "Существующий центр")}</small><small>{t(application.district || "")}</small></span>
        <small>{application.address || ""}</small>
      </>}
    />
    {isSuperAdmin && (
      <ApplicationsReview
        title="Заявки на роль Admin"
        url="/api/superadmin/admin-applications"
        reviewUrl={id => `/api/superadmin/admin-applications/${encodeURIComponent(id)}`}
        approvedMessage="Роль Admin назначена."
        onReviewed={users.reload}
        renderInfo={application => <>
          <span><strong>{application.fullName}</strong><small>{application.phone} · {t(roleNames[application.role] || application.role)}</small></span>
          <small>{application.note || t("Причина не указана")}</small>
        </>}
      />
    )}
    {student && (
      <ResultsEditor
        key={student.id}
        adminStyle
        studentName={student.fullName}
        urls={{
          list: `/api/admin/students/${encodeURIComponent(student.id)}/results`,
          create: `/api/admin/students/${encodeURIComponent(student.id)}/results`,
          item: id => `/api/admin/results/${encodeURIComponent(id)}`
        }}
      />
    )}
  </>;
}
