import { useState } from "react";
import { useT } from "../../i18n/preferences.jsx";
import { AsyncBlock, DashboardHeading, Notice, useDashboard, useDashboardData, useSubmit } from "./common.jsx";
import { AdminRoleApplicationPanel, ResultsList } from "./panels.jsx";

function ParentLinkPanel() {
  const t = useT();
  const { request, notify } = useDashboard();
  const status = useDashboardData("/api/student/parent-link-status");
  const [parentPhone, setParentPhone] = useState("");
  const [submit, busy] = useSubmit(async () => {
    await request("/api/student/parent-link-requests", { method: "POST", body: { parentPhone } });
    setParentPhone("");
    status.reload();
    notify("Если аккаунт родителя найден, запрос отправлен ему.");
  });
  const linked = status.data?.linked;
  return (
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Привязать родителя")}</h2>
      <p>{t("Подтверждение родителя нужно для записи на курсы и связи с учебным центром.")}</p>
      <div>
        <AsyncBlock state={status} loadingText="Проверяем связь…">
          {data => data.linked
            ? <p>{t("Аккаунт связан с родителем:")} <strong>{data.parentName || ""}</strong>.</p>
            : t(data.requestStatus === "Pending" ? "Запрос отправлен. Ожидается подтверждение родителя."
              : data.requestStatus === "Rejected" ? "Предыдущий запрос отклонён. Можно отправить новый."
                : "Аккаунт пока не связан с родителем.")}
        </AsyncBlock>
      </div>
      <form className="dashboard-form" onSubmit={submit} hidden={linked}>
        <label>{t("Телефон родителя")}<input value={parentPhone} onChange={event => setParentPhone(event.target.value)} required inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
        <button className="submit-button" type="submit" disabled={busy}>{t("Отправить запрос родителю")}</button>
      </form>
    </section>
  );
}

export default function StudentDashboard() {
  const results = useDashboardData("/api/student/results");
  return <>
    <DashboardHeading title="Мои результаты" description="Оценки и результаты, добавленные администрацией." />
    <Notice />
    <section className="dashboard-panel">
      <div>
        <AsyncBlock state={results} loadingText="Загружаем результаты…">{data => <ResultsList results={data} />}</AsyncBlock>
      </div>
    </section>
    <ParentLinkPanel />
    <AdminRoleApplicationPanel />
  </>;
}
