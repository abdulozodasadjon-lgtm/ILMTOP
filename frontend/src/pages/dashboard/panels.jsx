import { useRef, useState } from "react";
import { useT } from "../../i18n/preferences.jsx";
import {
  applicationStatusText, AsyncBlock, Empty, useDashboard, useDashboardData, useForm, useScrollIntoView, useSubmit
} from "./common.jsx";

function resultDate(value) {
  const date = new Date(`${value}T00:00:00`);
  return Number.isNaN(date.valueOf()) ? value : date.toLocaleDateString();
}

export function ResultsList({ results, onEdit, onDelete }) {
  const t = useT();
  if (!results.length) return <Empty>Результатов пока нет.</Empty>;
  return (
    <div className="dashboard-result-list">
      {results.map(result => (
        <article key={result.id} className="dashboard-result">
          <strong>{result.subject}</strong>
          <span className="result-score">{result.score} / {result.maxScore}</span>
          <small>{resultDate(result.resultDate)}{result.period ? ` · ${result.period}` : ""}</small>
          <p>{result.comment || t("Комментария нет")}</p>
          {onEdit && (
            <div className="dashboard-result-actions">
              <button className="dashboard-action" type="button" onClick={() => onEdit(result)}>{t("Изменить")}</button>
              <button className="dashboard-action danger" type="button" onClick={() => onDelete(result)}>{t("Удалить")}</button>
            </div>
          )}
        </article>
      ))}
    </div>
  );
}

const emptyResult = () => ({ subject: "", score: "", maxScore: "100", resultDate: new Date().toISOString().slice(0, 10), period: "", comment: "" });

// Оценки ученика с добавлением, изменением и удалением.
// urls: list, create — для нового результата, item(id) — для изменения и удаления.
export function ResultsEditor({ studentName, urls, adminStyle = false }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const panel = useRef(null);
  const formRef = useRef(null);
  const results = useDashboardData(urls.list);
  const { field, setValues, reset } = useForm(emptyResult());
  const [editingId, setEditingId] = useState(null);
  useScrollIntoView(panel, urls.list);

  const [submit, busy] = useSubmit(async () => {
    const values = formRef.current.elements;
    const body = {
      subject: values.subject.value,
      score: Number(values.score.value),
      maxScore: Number(values.maxScore.value),
      resultDate: values.resultDate.value,
      period: values.period.value,
      comment: values.comment.value
    };
    if (editingId) await request(urls.item(editingId), { method: "PUT", body });
    else await request(urls.create, { method: "POST", body });
    setEditingId(null);
    reset();
    results.reload();
    notify("Результат сохранён.");
  });

  function edit(result) {
    setEditingId(result.id);
    setValues({
      subject: result.subject,
      score: String(result.score),
      maxScore: String(result.maxScore),
      resultDate: result.resultDate,
      period: result.period || "",
      comment: result.comment || ""
    });
    formRef.current?.scrollIntoView({ behavior: "smooth", block: "center" });
  }

  async function remove(result) {
    if (!window.confirm(t("Удалить этот результат?"))) return;
    try {
      await request(urls.item(result.id), { method: "DELETE" });
      results.reload();
      notify("Результат удалён.");
    } catch (error) {
      notify(error.message, true);
    }
  }

  return (
    <section className="dashboard-panel dashboard-section" ref={panel}>
      <h2>{t("Оценки")}: {studentName}</h2>
      <AsyncBlock state={results} loadingText="Загружаем результаты…">
        {data => <ResultsList results={data} onEdit={edit} onDelete={remove} />}
      </AsyncBlock>
      {!results.error && (
        <form ref={formRef} className="dashboard-form dashboard-section" onSubmit={submit}>
          <h2>{t(editingId ? "Изменить результат" : "Добавить результат")}</h2>
          <div className="catalog-filters">
            <label>{t("Предмет")}<input {...field("subject")} required maxLength={120} /></label>
            <label>{t("Балл")}<input {...field("score")} type="number" min="0" step="0.01" required /></label>
            <label>{t("Максимум баллов")}<input {...field("maxScore")} type="number" min="0.01" step="0.01" required /></label>
            <label>{t("Дата")}<input {...field("resultDate")} type="date" required /></label>
            <label>{t("Период")}<input {...field("period")} maxLength={80} placeholder={adminStyle ? t("Например, 1-я четверть") : undefined} /></label>
          </div>
          <label>{t("Комментарий")}<textarea {...field("comment")} maxLength={1000} /></label>
          {adminStyle
            ? <div className="dashboard-actions"><button className="submit-button dashboard-action primary" type="submit" disabled={busy}>{t(editingId ? "Сохранить изменения" : "Сохранить результат")}</button></div>
            : <button className="submit-button" type="submit" disabled={busy}>{t(editingId ? "Сохранить изменения" : "Сохранить результат")}</button>}
        </form>
      )}
    </section>
  );
}

// Только просмотр оценок (родитель смотрит результаты ребёнка).
export function ResultsViewer({ title, url }) {
  const t = useT();
  const panel = useRef(null);
  const results = useDashboardData(url);
  useScrollIntoView(panel, url);
  return (
    <section className="dashboard-panel dashboard-section" ref={panel}>
      <h2>{t(title)}</h2>
      <AsyncBlock state={results} loadingText="Загружаем результаты…">
        {data => <ResultsList results={data} />}
      </AsyncBlock>
    </section>
  );
}

const optionalCenterFields = ["landmark", "age", "phone"];
const newCenterInitial = { centerId: "", name: "", category: "", district: "", address: "", landmark: "", age: "", phone: "", lat: "38.5598", lng: "68.7870" };

// Заявка на подключение учебного центра (новый центр или право владения существующим).
export function CenterApplicationPanel({ onSubmitted }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const { values, field, reset } = useForm(newCenterInitial);
  const data = useDashboardData("/api/center-applications/mine");
  const lists = useDashboardData("/api/center/available");
  const categories = useDashboardData("/api/categories");
  const isNew = !values.centerId;

  const [submit, busy] = useSubmit(async () => {
    const claim = values.centerId;
    await request("/api/center-applications", {
      method: "POST",
      body: {
        centerId: claim || null,
        name: claim ? null : values.name,
        category: claim ? null : values.category,
        district: claim ? null : values.district,
        address: claim ? null : values.address,
        landmark: claim ? null : values.landmark,
        age: claim ? null : values.age,
        phone: claim ? null : values.phone,
        lat: claim ? null : Number(values.lat),
        lng: claim ? null : Number(values.lng)
      }
    });
    reset();
    data.reload();
    lists.reload();
    notify("Заявка отправлена на проверку.");
    onSubmitted?.();
  });

  const required = name => isNew && !optionalCenterFields.includes(name);

  return (
    <section className="dashboard-panel dashboard-section" id="center-application">
      <h2>{t("Подключить учебный центр")}</h2>
      <p>{t("Администратор проверит заявку на новый центр или право владения существующим.")}</p>
      <form className="dashboard-form" onSubmit={submit}>
        <label>{t("Существующий центр (необязательно)")}
          <select {...field("centerId")}>
            <option value="">{t("Подать заявку на новый центр")}</option>
            {(lists.data || []).map(center => <option key={center.id} value={center.id}>{center.name} · {t(center.district)}</option>)}
          </select>
        </label>
        <div className="dashboard-form" hidden={!isNew}>
          <label>{t("Название центра")}<input {...field("name")} required={required("name")} maxLength={180} /></label>
          <label>{t("Направление")}
            <select {...field("category")} required={required("category")}>
              {categories.data
                ? <><option value="">{t("Выберите направление")}</option>{categories.data.map(category => <option key={category.id} value={category.name}>{t(category.name)}</option>)}</>
                : <option value="">{t("Загружаем категории…")}</option>}
            </select>
          </label>
          <label>{t("Район")}<input {...field("district")} required={required("district")} maxLength={100} /></label>
          <label>{t("Адрес")}<input {...field("address")} required={required("address")} maxLength={240} /></label>
          <label>{t("Ориентир")}<input {...field("landmark")} maxLength={180} /></label>
          <label>{t("Возраст учеников")}<input {...field("age")} maxLength={80} placeholder={t("Например, 6–13 лет")} /></label>
          <label>{t("Телефон центра")}<input {...field("phone")} inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
          <label>{t("Широта")}<input {...field("lat")} type="number" step="any" required={required("lat")} /></label>
          <label>{t("Долгота")}<input {...field("lng")} type="number" step="any" required={required("lng")} /></label>
        </div>
        <button className="submit-button" type="submit" disabled={busy}>{t("Отправить заявку")}</button>
      </form>
      <div className="dashboard-users dashboard-section">
        <AsyncBlock state={data} loadingText="Загружаем заявки…">
          {applications => applications.length ? applications.map(application => (
            <article key={application.id} className="dashboard-user-row">
              <span><strong>{application.centerName || t("Учебный центр")}</strong><small>{application.createdAt.slice(0, 10)}</small></span>
              <span>{t(applicationStatusText(application.status))}</span>
              <small>{application.reviewNote || ""}</small>
            </article>
          )) : <Empty>Заявок пока нет.</Empty>}
        </AsyncBlock>
      </div>
    </section>
  );
}

// Заявка на роль администратора (рассматривает SuperAdmin).
export function AdminRoleApplicationPanel() {
  const t = useT();
  const { request, notify } = useDashboard();
  const application = useDashboardData("/api/account/admin-application");
  const [note, setNote] = useState("");
  const [submit, busy] = useSubmit(async () => {
    await request("/api/account/admin-application", { method: "POST", body: { note } });
    setNote("");
    application.reload();
    notify("Заявка отправлена SuperAdmin.");
  });
  const current = application.data;
  const statusText = current
    ? current.status === "Pending" ? "Ожидает рассмотрения" : current.status === "Approved" ? "Одобрена" : "Отклонена"
    : "";

  return (
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Заявка на роль администратора")}</h2>
      <p>{t("Заявку рассмотрит SuperAdmin. Отправка запроса не выдаёт права автоматически.")}</p>
      <form className="dashboard-form" onSubmit={submit} hidden={current?.status === "Pending"}>
        <label>{t("Почему вы хотите стать администратором?")}<textarea value={note} onChange={event => setNote(event.target.value)} maxLength={1000} /></label>
        <button className="submit-button" type="submit" disabled={busy}>{t("Подать заявку на Admin")}</button>
      </form>
      <div className="dashboard-section">
        {application.error ? <p className="error-state">{t(application.error.message)}</p>
          : current ? <p>{t(statusText)}{current.reviewNote ? ` · ${current.reviewNote}` : ""}</p> : null}
      </div>
    </section>
  );
}

