// Панель контроля: сводка, центры, заявки и отзывы для Admin и SuperAdmin.
import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useLocation, useNavigate } from "react-router-dom";
import Icon from "../components/Icon.jsx";
import { DashboardLayout } from "../components/Layout.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";
import { apiRequest } from "../lib/api.js";
import { centerUrl, pluralYears } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";
import { LoginPrompt, useCurrentAccount } from "./dashboard/DashboardPage.jsx";
import { ReviewStars } from "./CenterPage.jsx";

const PAGE_SIZE = 20;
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

function formatDate(value) {
  if (!value) return "";
  return new Date(value).toLocaleString("ru-RU", { day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" });
}

function formatDay(value) {
  const [year, month, day] = String(value).split("-").map(Number);
  return new Date(year, month - 1, day).toLocaleDateString("ru-RU", { day: "numeric", month: "short" });
}

// Запрос панели: понятный текст для 401/403 вместо кода ошибки.
async function controlApi(url, options) {
  try {
    return await apiRequest(url, options);
  } catch (error) {
    if (!error.message) {
      error.message = error.status === 401 ? "Сессия закончилась. Войдите снова."
        : error.status === 403 ? "Панель контроля доступна только администраторам." : `Ошибка запроса (${error.status})`;
    }
    throw error;
  }
}

function StatTile({ label, value, hint }) {
  const t = useT();
  return <article className="stat-tile"><span>{t(label)}</span><strong>{value}</strong>{hint && <small>{hint}</small>}</article>;
}

// Столбики заявок по дням: одна серия, один цвет, подпись значения при наведении и в таблице ниже.
function LeadsChart({ perDay }) {
  const t = useT();
  const max = Math.max(1, ...perDay.map(day => day.count));
  const total = perDay.reduce((sum, day) => sum + day.count, 0);
  return (
    <figure className="bar-chart" aria-label={`${t("Заявки по дням за")} ${perDay.length} ${t("дней")}`}>
      <div className="bar-chart-plot">
        {perDay.map(day => (
          <div key={day.date} className="bar-chart-col" tabIndex={0} data-tip={`${formatDay(day.date)}: ${day.count}`}>
            <span className="bar-chart-bar" style={{ height: `${Math.max(day.count ? 4 : 0, Math.round(day.count / max * 100))}%` }} />
          </div>
        ))}
      </div>
      <div className="bar-chart-axis"><span>{formatDay(perDay[0].date)}</span><span>{formatDay(perDay[perDay.length - 1].date)}</span></div>
      <figcaption>{t("Всего за период")}: {total}. {t("Максимум за день")}: {max === 1 && total === 0 ? 0 : max}.</figcaption>
      <details className="chart-table">
        <summary>{t("Показать таблицей")}</summary>
        <table>
          <thead><tr><th>{t("День")}</th><th>{t("Заявок")}</th></tr></thead>
          <tbody>{perDay.map(day => <tr key={day.date}><td>{formatDay(day.date)}</td><td>{day.count}</td></tr>)}</tbody>
        </table>
      </details>
    </figure>
  );
}

// Распределение по категориям: горизонтальные полосы с подписью и числом.
function Breakdown({ entries, names }) {
  const t = useT();
  const max = Math.max(1, ...entries.map(([, count]) => count));
  return (
    <ul className="breakdown">
      {entries.map(([key, count]) => (
        <li key={key}>
          <span className="breakdown-label">{t(names[key] || key)}</span>
          <span className="breakdown-track"><span className="breakdown-fill" style={{ width: `${Math.round(count / max * 100)}%` }} /></span>
          <strong>{count}</strong>
        </li>
      ))}
    </ul>
  );
}

function Overview({ user, onPreset }) {
  const t = useT();
  const state = useAsync(() => controlApi("/api/admin/control/overview"), []);
  if (state.loading && !state.data) return <p className="loading-state">{t("Загружаем…")}</p>;
  if (state.error) return <p className="error-state">{t(state.error.message)}</p>;
  const data = state.data.data;
  const pending = data.pending;
  const attention = [
    pending.centerApplications && { text: `Заявки на подключение центров: ${pending.centerApplications}`, href: "/dashboard" },
    pending.adminApplications && user.role === "SuperAdmin" && { text: `Заявки на роль администратора: ${pending.adminApplications}`, href: "/dashboard" },
    pending.disputedLeads && { text: `Спорные заявки: ${pending.disputedLeads}`, tab: "leads", filters: { status: "Dispute" } },
    data.reviews.low && { text: `Низкие оценки (1–2 звезды): ${data.reviews.low}`, tab: "reviews", filters: { maxRating: "2" } },
    data.centers.withoutPhone && { text: `Центры без телефона: ${data.centers.withoutPhone}`, tab: "centers", filters: {} }
  ].filter(Boolean);

  return <>
    <div className="stat-grid">
      <StatTile label="Пользователи" value={data.users.total} hint={`+${data.users.lastWeek} за 7 дней · заблокировано ${data.users.blocked}`} />
      <StatTile label="Центры" value={data.centers.total} hint={`с отметкой «Проверено»: ${data.centers.verified} · с владельцем: ${data.centers.withOwner}`} />
      <StatTile label="Заявки" value={data.leads.total} hint={`+${data.leads.lastWeek} за 7 дней · новых: ${pending.newLeads}`} />
      <StatTile label="Отзывы" value={data.reviews.total} hint={data.reviews.total ? `средняя оценка ${data.reviews.average.toFixed(1)} · +${data.reviews.lastWeek} за 7 дней` : "пока нет отзывов"} />
    </div>
    <div className="control-grid">
      <section className="dashboard-panel"><h2>{t("Заявки по дням")}</h2><LeadsChart perDay={data.leads.perDay} /></section>
      <section className="dashboard-panel"><h2>{t("Требует внимания")}</h2>
        {attention.length ? (
          <ul className="attention-list">
            {attention.map(item => (
              <li key={item.text}>
                {item.href
                  ? <Link to={item.href}><Icon name="priority_high" /><span>{item.text}</span><Icon name="chevron_right" /></Link>
                  : <a href={`#${item.tab}`} onClick={event => { event.preventDefault(); onPreset(item.tab, item.filters); }}>
                    <Icon name="priority_high" /><span>{item.text}</span><Icon name="chevron_right" />
                  </a>}
              </li>
            ))}
          </ul>
        ) : <div className="dashboard-empty"><Icon name="task_alt" /> {t("Всё спокойно, срочных дел нет.")}</div>}
      </section>
      <section className="dashboard-panel"><h2>{t("Заявки по статусам")}</h2><Breakdown entries={Object.entries(data.leads.byStatus)} names={statusNames} /></section>
      <section className="dashboard-panel"><h2>{t("Пользователи по ролям")}</h2><Breakdown entries={Object.entries(data.users.byRole)} names={roleNames} /></section>
      <section className="dashboard-panel control-wide"><h2>{t("Самые востребованные центры")}</h2>
        {data.topCenters.length ? (
          <div className="control-table-wrap"><table className="control-table">
            <thead><tr><th>{t("Центр")}</th><th>{t("Заявок всего")}</th><th>{t("За 7 дней")}</th><th>{t("Рейтинг")}</th></tr></thead>
            <tbody>{data.topCenters.map(center => (
              <tr key={center.id}>
                <td><Link to={centerUrl(center.id)}>{center.name}</Link></td><td>{center.leads}</td><td>{center.leadsWeek}</td>
                <td>{center.reviews ? `${Number(center.rating).toFixed(1)} (${center.reviews})` : "—"}</td>
              </tr>
            ))}</tbody>
          </table></div>
        ) : <div className="dashboard-empty">{t("Центров пока нет.")}</div>}
      </section>
    </div>
    <p className="control-updated">{t("Обновлено")}: {formatDate(data.generatedAt)} · <button className="text-button" type="button" onClick={state.reload}><Icon name="refresh" /> {t("Обновить")}</button></p>
  </>;
}

function Pager({ page, total, onPage }) {
  const t = useT();
  const pages = Math.max(1, Math.ceil(total / PAGE_SIZE));
  if (pages <= 1) return <div className="pager"><span>{t(`Всего: ${total}`)}</span></div>;
  return (
    <div className="pager">
      <button className="dashboard-action" type="button" disabled={page <= 1} onClick={() => onPage(page - 1)}>← {t("Назад")}</button>
      <span>{t(`Страница ${page} из ${pages} · всего ${total}`)}</span>
      <button className="dashboard-action" type="button" disabled={page >= pages} onClick={() => onPage(page + 1)}>{t("Вперёд")} →</button>
    </div>
  );
}

function query(page, params) {
  const search = new URLSearchParams({ page, pageSize: PAGE_SIZE });
  Object.entries(params).forEach(([key, value]) => { if (value !== undefined && value !== null && value !== "") search.set(key, value); });
  return search.toString();
}

// Список с фильтрами и страницами. renderFilters получает (draft, setDraft), renderList — данные.
function FilteredList({ url, initialFilters, renderFilters, submitIcon = "search", submitText = "Найти", emptyText, renderList, version }) {
  const t = useT();
  const [filters, setFilters] = useState(initialFilters);
  const [draft, setDraft] = useState(initialFilters);
  const [page, setPage] = useState(1);
  const state = useAsync(() => controlApi(`${url}?${query(page, filters)}`), [url, page, JSON.stringify(filters), version]);
  const setField = name => event => setDraft(current => ({ ...current, [name]: event.target.value }));

  return <>
    <form className="control-filters" onSubmit={event => { event.preventDefault(); setPage(1); setFilters(draft); state.reload(); }}>
      {renderFilters(draft, setField)}
      <button className="submit-button" type="submit"><Icon name={submitIcon} /> {t(submitText)}</button>
    </form>
    <section className="dashboard-panel">
      {state.loading && !state.data ? <p className="loading-state">{t("Загружаем…")}</p>
        : state.error ? <p className="error-state">{t(state.error.message)}</p>
          : <>
            {state.data.data.length ? renderList(state.data.data, state.reload) : <div className="dashboard-empty">{t(emptyText)}</div>}
            <Pager page={page} total={state.data.total} onPage={setPage} />
          </>}
    </section>
  </>;
}

function VerifiedSwitch({ center, notify }) {
  const t = useT();
  const [checked, setChecked] = useState(center.verified);
  const [busy, setBusy] = useState(false);
  async function change(event) {
    const value = event.target.checked;
    setChecked(value);
    setBusy(true);
    try {
      await controlApi(`/api/admin/control/centers/${encodeURIComponent(center.id)}/verified`, { method: "PATCH", body: { verified: value } });
      notify(value ? "Отметка «Проверено» поставлена." : "Отметка «Проверено» снята.");
    } catch (error) {
      setChecked(!value);
      notify(error.message, true);
    } finally {
      setBusy(false);
    }
  }
  return (
    <label className="switch">
      <input type="checkbox" checked={checked} disabled={busy} onChange={change} aria-label={`${t("Отметка «Проверено» для")} ${center.name}`} /><span />
    </label>
  );
}

function CentersTab({ initialFilters, notify }) {
  const t = useT();
  return (
    <FilteredList
      url="/api/admin/control/centers"
      initialFilters={{ search: "", verified: "", ...initialFilters }}
      emptyText="Ничего не найдено."
      renderFilters={(draft, setField) => <>
        <label>{t("Поиск")}<input value={draft.search} onChange={setField("search")} maxLength={60} placeholder={t("Название, район, направление")} /></label>
        <label>{t("Отметка")}<select value={draft.verified} onChange={setField("verified")}>
          <option value="">{t("Все центры")}</option>
          <option value="true">{t("Проверенные")}</option>
          <option value="false">{t("Без отметки")}</option>
        </select></label>
      </>}
      renderList={data => (
        <div className="control-table-wrap"><table className="control-table">
          <thead><tr><th>{t("Центр")}</th><th>{t("Владелец")}</th><th>{t("Заявки")}</th><th>{t("Рейтинг")}</th><th>{t("Профиль")}</th><th>{t("Проверено")}</th></tr></thead>
          <tbody>{data.map(center => (
            <tr key={center.id}>
              <td><Link to={centerUrl(center.id)}><strong>{center.name}</strong></Link><small>{t(center.category)} · {t(center.district)}</small></td>
              <td>{center.ownerName ? <>{center.ownerName}<small>{center.ownerPhone}</small></> : <span className="muted-text">{t("нет владельца")}</span>}</td>
              <td>{center.leads}<small>{t("новых")} {center.newLeads} · {t("за 7 дней")} {center.leadsWeek}</small></td>
              <td>{center.reviews ? <>{Number(center.rating).toFixed(1)}<small>{center.reviews} {t("отз.")}</small></> : "—"}</td>
              <td>
                <span className={`chip ${center.phone ? "ok" : "warn"}`}>{t(center.phone ? "телефон есть" : "нет телефона")}</span>
                <span className={`chip ${center.hasPhoto ? "ok" : "warn"}`}>{t(center.hasPhoto ? "фото есть" : "нет фото")}</span>
              </td>
              <td><VerifiedSwitch center={center} notify={notify} /></td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
    />
  );
}

function LeadsTab({ initialFilters }) {
  const t = useT();
  return (
    <FilteredList
      url="/api/admin/control/leads"
      initialFilters={{ search: "", status: "", ...initialFilters }}
      emptyText="Заявок не найдено."
      renderFilters={(draft, setField) => <>
        <label>{t("Поиск")}<input value={draft.search} onChange={setField("search")} maxLength={60} placeholder={t("Промокод, имя, телефон, центр")} /></label>
        <label>{t("Статус")}<select value={draft.status} onChange={setField("status")}>
          <option value="">{t("Все статусы")}</option>
          {Object.entries(statusNames).map(([key, name]) => <option key={key} value={key}>{t(name)}</option>)}
        </select></label>
      </>}
      renderList={data => (
        <div className="control-table-wrap"><table className="control-table">
          <thead><tr><th>{t("Дата")}</th><th>{t("Центр")}</th><th>{t("Родитель")}</th><th>{t("Ребёнок")}</th><th>{t("Промокод")}</th><th>{t("Статус")}</th></tr></thead>
          <tbody>{data.map(lead => (
            <tr key={lead.id}>
              <td>{formatDate(lead.createdAt)}</td>
              <td><Link to={centerUrl(lead.centerId)}>{lead.centerName || lead.centerId}</Link><small>{t(lead.course)}</small></td>
              <td>{lead.parentName}<small>{lead.phone}</small></td>
              <td>{lead.childAge ? t(pluralYears(lead.childAge)) : "—"}</td>
              <td><code>{lead.promoCode}</code></td>
              <td><span className={`status-pill status-${lead.status}`}>{t(statusNames[lead.status] || lead.status)}</span>{lead.statusChangedAt && <small>{formatDate(lead.statusChangedAt)}</small>}</td>
            </tr>
          ))}</tbody>
        </table></div>
      )}
    />
  );
}

function ReviewsTab({ initialFilters, notify }) {
  const t = useT();
  async function remove(review, reload) {
    if (!window.confirm(t("Удалить этот отзыв? Рейтинг центра пересчитается."))) return;
    try {
      await controlApi(`/api/admin/reviews/${encodeURIComponent(review.id)}`, { method: "DELETE" });
      notify("Отзыв удалён.");
      reload();
    } catch (error) {
      notify(error.message, true);
    }
  }
  return (
    <FilteredList
      url="/api/admin/control/reviews"
      initialFilters={{ maxRating: "", ...initialFilters }}
      submitIcon="filter_list"
      submitText="Показать"
      emptyText="Отзывов не найдено."
      renderFilters={(draft, setField) => (
        <label>{t("Оценка")}<select value={draft.maxRating} onChange={setField("maxRating")}>
          <option value="">{t("Все отзывы")}</option>
          <option value="2">{t("Только 1–2 звезды")}</option>
          <option value="3">{t("3 звезды и ниже")}</option>
        </select></label>
      )}
      renderList={(data, reload) => (
        <div className="control-review-list">
          {data.map(review => (
            <article key={review.id} className="review-card">
              <div className="review-card-head">
                <strong>{review.authorName || t("Пользователь")}</strong><ReviewStars rating={review.rating} />
                <small>{formatDate(review.updatedAt || review.createdAt)} · <Link to={centerUrl(review.centerId)}>{review.centerName || review.centerId}</Link></small>
                <button className="dashboard-action danger" type="button" onClick={() => remove(review, reload)}>{t("Удалить")}</button>
              </div>
              {review.text && <p>{review.text}</p>}
            </article>
          ))}
        </div>
      )}
    />
  );
}

function ControlPanel({ user }) {
  const t = useT();
  const location = useLocation();
  const navigate = useNavigate();
  const hashTab = location.hash.slice(1);
  const tab = tabs.some(item => item.id === hashTab) ? hashTab : "overview";
  const [preset, setPreset] = useState({ tab, filters: {}, version: 0 });
  const [notice, setNotice] = useState({ message: "", isError: false });
  const notify = useCallback((message, isError = false) => setNotice({ message, isError }), []);

  // При смене раздела уведомление сбрасывается; фильтры берутся из «Требует внимания», если пришли оттуда.
  useEffect(() => {
    setNotice({ message: "", isError: false });
    setPreset(current => (current.tab === tab ? current : { tab, filters: {}, version: current.version + 1 }));
  }, [tab]);

  const openPreset = useCallback((target, filters) => {
    setPreset(current => ({ tab: target, filters, version: current.version + 1 }));
    navigate({ hash: `#${target}` });
  }, [navigate]);

  const filters = preset.tab === tab ? preset.filters : {};
  const view = useMemo(() => {
    const key = `${tab}-${preset.version}`;
    if (tab === "centers") return <CentersTab key={key} initialFilters={filters} notify={notify} />;
    if (tab === "leads") return <LeadsTab key={key} initialFilters={filters} />;
    if (tab === "reviews") return <ReviewsTab key={key} initialFilters={filters} notify={notify} />;
    return <Overview key={key} user={user} onPreset={openPreset} />;
  }, [tab, preset.version, filters, notify, user, openPreset]);

  return <>
    <div className="dashboard-heading control-heading">
      <div>
        <span className="section-kicker">{t("ILM · ПАНЕЛЬ КОНТРОЛЯ")}</span>
        <h1>{t("Панель контроля")}</h1>
        <p>{t("Что происходит на платформе: пользователи, центры, заявки и отзывы.")}</p>
      </div>
      <Link className="dashboard-action" to="/dashboard"><Icon name="manage_accounts" /> {t("Пользователи")}</Link>
    </div>
    <nav className="control-tabs" role="tablist" aria-label={t("Разделы панели")}>
      {tabs.map(item => (
        <Link key={item.id} role="tab" to={{ hash: `#${item.id}` }} className={item.id === tab ? "active" : ""} aria-selected={item.id === tab}>
          <Icon name={item.icon} /><span>{t(item.title)}</span>
        </Link>
      ))}
    </nav>
    <div className={`dashboard-notice${notice.isError ? " error" : ""}`} role="status" hidden={!notice.message}>{t(notice.message)}</div>
    <section className="control-view" aria-live="polite">{view}</section>
  </>;
}

export default function ControlPage() {
  const t = useT();
  useDocumentTitle("Панель контроля — ILM");
  const { user, error } = useCurrentAccount();

  let content;
  if (error) content = <p className="error-state">{t(error.message)}</p>;
  else if (user === undefined) content = <p className="loading-state">{t("Загружаем панель контроля…")}</p>;
  else if (user === null) content = <LoginPrompt title="Войдите в аккаунт администратора" text="Панель контроля доступна после входа." />;
  else if (user.role !== "Admin" && user.role !== "SuperAdmin") {
    content = (
      <section className="dashboard-panel dashboard-login">
        <h1>{t("Нет доступа")}</h1>
        <p>{t("Панель контроля доступна только администраторам.")}</p>
        <Link className="filter-button" to="/dashboard">{t("В личный кабинет")}</Link>
      </section>
    );
  } else content = <ControlPanel user={user} />;

  return (
    <DashboardLayout className="dashboard-page control-page" contentId="control-content" links={[["/dashboard", "Кабинет"], ["/catalog", "Каталог"], ["/profile", "Профиль"]]}>
      {content}
    </DashboardLayout>
  );
}
