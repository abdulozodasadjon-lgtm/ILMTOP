import { useState } from "react";
import { useT } from "../../i18n/preferences.jsx";
import { personalDetailsText } from "../../lib/format.js";
import {
  AsyncBlock, DashboardHeading, Empty, GenderAndBirthDate, Notice, useDashboard, useDashboardData, useForm, useSubmit
} from "./common.jsx";
import { AdminRoleApplicationPanel, CenterApplicationPanel, ResultsViewer } from "./panels.jsx";

function ChildCreateForm({ onCreated }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const { values, field, reset } = useForm({ fullName: "", phone: "", password: "", gender: "", birthDate: "" });
  const [submit, busy] = useSubmit(async () => {
    await request("/api/parent/children", {
      method: "POST",
      body: { ...values, gender: values.gender || null, birthDate: values.birthDate || null }
    });
    reset();
    onCreated();
    notify("Аккаунт ученика создан.");
  });
  return (
    <section className="dashboard-panel">
      <h2>{t("Добавить ученика")}</h2>
      <form className="dashboard-form" onSubmit={submit}>
        <label>{t("Имя ученика")}<input {...field("fullName")} required maxLength={120} autoComplete="name" /></label>
        <label>{t("Номер телефона ученика")}<input {...field("phone")} required inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
        <label>{t("Пароль для входа")}<input {...field("password")} required type="password" minLength={8} maxLength={128} autoComplete="new-password" /></label>
        <GenderAndBirthDate field={field} />
        <button className="submit-button" type="submit" disabled={busy}>{t("Создать аккаунт ученика")}</button>
      </form>
    </section>
  );
}

function ActionButtons({ actions }) {
  const t = useT();
  return (
    <div className="dashboard-actions">
      {actions.map(([label, className, onClick]) => (
        <button key={label} className={`dashboard-action ${className}`} type="button" onClick={onClick}>{t(label)}</button>
      ))}
    </div>
  );
}

export default function ParentDashboard() {
  const t = useT();
  const { request, notify } = useDashboard();
  const children = useDashboardData("/api/parent/children");
  const enrollments = useDashboardData("/api/parent/center-enrollment-requests");
  const linkRequests = useDashboardData("/api/parent/student-link-requests");
  const [selectedChild, setSelectedChild] = useState(null);

  async function act(action, message, reloads) {
    try {
      await action();
      reloads.forEach(state => state.reload());
      notify(message);
    } catch (error) {
      notify(error.message, true);
    }
  }

  function reviewEnrollment(item, approve, revoke = false) {
    act(
      () => request(`/api/parent/center-enrollment-requests/${encodeURIComponent(item.centerId)}/${encodeURIComponent(item.studentId)}`, { method: "PATCH", body: { approve } }),
      revoke ? "Доступ центра закрыт." : approve ? "Разрешение центру выдано." : "Запрос отклонён.",
      [enrollments]
    );
  }

  function reviewLink(item, approve) {
    act(
      () => request(`/api/parent/student-link-requests/${encodeURIComponent(item.studentId)}`, { method: "PATCH", body: { approve } }),
      approve ? "Ученик связан с аккаунтом." : "Запрос на привязку отклонён.",
      [linkRequests, children]
    );
  }

  return <>
    <DashboardHeading title="Мои дети" description="Добавьте аккаунт ребёнка или откройте его результаты." />
    <Notice />
    <div className="dashboard-grid">
      <ChildCreateForm onCreated={children.reload} />
      <section className="dashboard-panel">
        <h2>{t("Мои дети")}</h2>
        <div className="dashboard-child-list">
          <AsyncBlock state={children} loadingText="Загружаем учеников…">
            {list => list.length ? list.map(child => (
              <article key={child.id} className="dashboard-child">
                <span><strong>{child.fullName}</strong><small>{t([child.phone, personalDetailsText(child)].filter(Boolean).join(" · "))}</small></span>
                <button className="dashboard-action primary" type="button" onClick={() => setSelectedChild(child)}>{t("Результаты")}</button>
              </article>
            )) : <Empty>Вы ещё не добавили детей.</Empty>}
          </AsyncBlock>
        </div>
      </section>
    </div>
    {selectedChild && (
      <ResultsViewer
        key={selectedChild.id}
        title={`${t("Результаты")}: ${selectedChild.fullName || t("Ученик")}`}
        url={`/api/parent/children/${encodeURIComponent(selectedChild.id)}/results`}
      />
    )}
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Запросы от учебных центров")}</h2>
      <div>
        <AsyncBlock state={enrollments} loadingText="Загружаем запросы…">
          {list => list.length ? list.map(item => (
            <article key={`${item.centerId}-${item.studentId}`} className="dashboard-user-row">
              <span><strong>{item.studentName}</strong><small>{item.centerName || t("Учебный центр")}</small></span>
              {item.status === "Approved" ? (
                <div className="dashboard-actions">
                  <small>{t("Доступ разрешён")}</small>
                  <button className="dashboard-action danger" type="button" onClick={() => reviewEnrollment(item, false, true)}>{t("Отключить центр")}</button>
                </div>
              ) : <ActionButtons actions={[
                ["Разрешить", "primary", () => reviewEnrollment(item, true)],
                ["Отклонить", "danger", () => reviewEnrollment(item, false)]
              ]} />}
            </article>
          )) : <Empty>Новых запросов нет.</Empty>}
        </AsyncBlock>
      </div>
    </section>
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Запросы на привязку аккаунта ученика")}</h2>
      <div>
        <AsyncBlock state={linkRequests} loadingText="Загружаем запросы…">
          {list => list.length ? list.map(item => (
            <article key={item.studentId} className="dashboard-user-row">
              <span><strong>{item.fullName}</strong><small>{item.phone}</small></span>
              <ActionButtons actions={[
                ["Подтвердить", "primary", () => reviewLink(item, true)],
                ["Отклонить", "danger", () => reviewLink(item, false)]
              ]} />
            </article>
          )) : <Empty>Запросов на привязку нет.</Empty>}
        </AsyncBlock>
      </div>
    </section>
    <CenterApplicationPanel />
    <AdminRoleApplicationPanel />
  </>;
}
