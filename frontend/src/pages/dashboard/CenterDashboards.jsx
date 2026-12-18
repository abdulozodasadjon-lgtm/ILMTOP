import { useEffect, useState } from "react";
import { useT } from "../../i18n/preferences.jsx";
import {
  AsyncBlock, DashboardHeading, Empty, Notice, useDashboard, useDashboardData, useForm, useSubmit
} from "./common.jsx";
import { AdminRoleApplicationPanel, CenterApplicationPanel, ResultsEditor } from "./panels.jsx";

const leadStatusNames = {
  New: "Новая", Confirmed: "Подтверждена", Visited: "Посетил", NoAnswer: "Не ответили", Rejected: "Отклонена", Dispute: "Спор"
};
const centerLeadStatuses = ["Confirmed", "Visited", "NoAnswer", "Rejected"];

const id = value => encodeURIComponent(value);

function CenterStudents({ state, onResults }) {
  const t = useT();
  return (
    <AsyncBlock state={state} loadingText="Загружаем учеников…">
      {students => students.length ? students.map(student => (
        <article key={student.id} className="dashboard-child">
          <span><strong>{student.fullName}</strong><small>{student.phone}</small></span>
          <button className="dashboard-action primary" type="button" onClick={() => onResults(student)}>{t("Оценки")}</button>
        </article>
      )) : <Empty>После разрешения родителя ученики появятся здесь.</Empty>}
    </AsyncBlock>
  );
}

function CenterResults({ centerId, student }) {
  if (!student) return null;
  return (
    <ResultsEditor
      key={`${centerId}-${student.id}`}
      studentName={student.fullName}
      urls={{
        list: `/api/center/${id(centerId)}/students/${id(student.id)}/results`,
        create: `/api/center/${id(centerId)}/students/${id(student.id)}/results`,
        item: resultId => `/api/center/${id(centerId)}/results/${id(resultId)}`
      }}
    />
  );
}

function CenterProfile({ center, onSaved }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const [photo, setPhoto] = useState(null);
  const [photoKey, setPhotoKey] = useState(0);
  const { values, field } = useForm({
    phone: center.phone || "",
    minPrice: center.minPrice ?? "",
    description: center.description || "",
    telegramChatId: center.telegramChatId || ""
  });

  const [saveProfile, savingProfile] = useSubmit(async () => {
    const price = String(values.minPrice);
    await request(`/api/center/${id(center.id)}/profile`, {
      method: "PUT",
      body: { phone: values.phone, description: values.description, minPrice: price === "" ? null : Number(price), telegramChatId: values.telegramChatId }
    });
    notify("Профиль центра сохранён.");
    onSaved();
  });

  const [uploadPhoto, uploading] = useSubmit(async () => {
    if (!photo || !photo.size) throw new Error("Выберите файл с фотографией");
    if (photo.size > 3 * 1024 * 1024) throw new Error("Фото должно быть не больше 3 МБ");
    const body = new FormData();
    body.append("photo", photo);
    await request(`/api/center/${id(center.id)}/photo`, { method: "POST", body });
    setPhoto(null);
    setPhotoKey(key => key + 1);
    notify("Фото загружено.");
    onSaved();
  });

  const [deletePhoto] = useSubmit(async () => {
    await request(`/api/center/${id(center.id)}/photo`, { method: "DELETE" });
    notify("Фото удалено.");
    onSaved();
  });

  return (
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Профиль центра")}</h2>
      <p>
        {t("Телефон и описание видят родители на странице центра. Рейтинг считается только из настоящих отзывов")}
        {center.reviews ? ` (${t("сейчас")} ${Number(center.rating).toFixed(1)}, ${t("отзывов")}: ${center.reviews})` : ""}.
      </p>
      <div className="dashboard-photo">
        {center.image ? <img src={center.image} alt={t("Фото центра")} /> : <span className="dashboard-empty">{t("Фото ещё нет")}</span>}
        <form className="dashboard-form" onSubmit={uploadPhoto}>
          <label>{t("Фото центра (JPEG, PNG или WebP, до 3 МБ)")}
            <input key={photoKey} type="file" accept="image/jpeg,image/png,image/webp" required onChange={event => setPhoto(event.target.files?.[0] || null)} />
          </label>
          <button className="submit-button" type="submit" disabled={uploading}>{t("Загрузить фото")}</button>
        </form>
        {center.image && <button className="dashboard-action danger" type="button" onClick={deletePhoto}>{t("Удалить фото")}</button>}
      </div>
      <form className="dashboard-form dashboard-section" onSubmit={saveProfile}>
        <label>{t("Телефон центра")}<input {...field("phone")} inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
        <label>{t("Цена от (сомони в месяц)")}<input {...field("minPrice")} type="number" min="0" max="100000" step="1" /></label>
        <label>{t("Описание")}<textarea {...field("description")} maxLength={2000} /></label>
        <label>{t("Telegram chat id для заявок")} <small>{t("(необязательно: бот пришлёт сообщение о каждой новой заявке)")}</small>
          <input {...field("telegramChatId")} inputMode="numeric" />
        </label>
        <button className="submit-button" type="submit" disabled={savingProfile}>{t("Сохранить профиль")}</button>
      </form>
    </section>
  );
}

function CenterLeads({ centerId }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const leads = useDashboardData("/api/partner/leads");

  async function setStatus(leadId, status) {
    if (!status) return;
    try {
      await request(`/api/partner/leads/${id(leadId)}/status`, { method: "PATCH", body: { status } });
      notify("Статус обновлён, родитель получит уведомление.");
    } catch (error) {
      notify(error.message, true);
    }
    leads.reload();
  }

  return (
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Заявки родителей")}</h2>
      <div className="dashboard-users">
        <AsyncBlock state={leads} loadingText="Загружаем заявки…">
          {all => {
            const list = all.filter(lead => lead.centerId === centerId);
            return list.length ? list.map(lead => (
              <article key={lead.id} className="dashboard-user-row">
                <span><strong>{lead.parentName}</strong><small>{t(`${lead.phone} · ребёнок ${lead.childAge} лет`)}</small></span>
                <span><small>{t(lead.course || "")}</small><small>{lead.promoCode} · {new Date(lead.createdAt).toLocaleDateString()}</small></span>
                <small>{lead.comment || ""}</small>
                <select
                  className="lead-status-select"
                  value={centerLeadStatuses.includes(lead.status) ? lead.status : ""}
                  onChange={event => setStatus(lead.id, event.target.value)}
                  aria-label={t("Статус заявки")}
                >
                  {(lead.status === "New" || lead.status === "Dispute") && <option value="">{t(leadStatusNames[lead.status])}</option>}
                  {centerLeadStatuses.map(status => <option key={status} value={status}>{t(leadStatusNames[status])}</option>)}
                </select>
              </article>
            )) : <Empty>Заявок пока нет. Родитель получит SMS, когда вы измените статус заявки.</Empty>;
          }}
        </AsyncBlock>
      </div>
    </section>
  );
}

function CenterManagement({ center, onCenterChanged }) {
  const t = useT();
  const { request, notify } = useDashboard();
  const centerId = center.id;
  const teachers = useDashboardData(`/api/center/${id(centerId)}/teachers`);
  const students = useDashboardData(`/api/center/${id(centerId)}/students`);
  const [student, setStudent] = useState(null);
  const teacherForm = useForm({ fullName: "", phone: "", password: "" });
  const [studentPhone, setStudentPhone] = useState("");

  const [createTeacher, creatingTeacher] = useSubmit(async () => {
    await request(`/api/center/${id(centerId)}/teachers`, { method: "POST", body: teacherForm.values });
    teacherForm.reset();
    teachers.reload();
    notify("Аккаунт учителя создан и подключён к центру.");
  });

  const [requestStudent, requestingStudent] = useSubmit(async () => {
    await request(`/api/center/${id(centerId)}/student-requests`, { method: "POST", body: { phone: studentPhone } });
    setStudentPhone("");
    notify("Если ученик связан с родителем, запрос отправлен ему на подтверждение.");
  });

  async function reviewTeacher(teacherId, approve) {
    try {
      await request(`/api/center/${id(centerId)}/teacher-requests/${id(teacherId)}`, { method: "PATCH", body: { approve } });
      teachers.reload();
      notify(approve ? "Учителю разрешён доступ." : "Запрос учителя отклонён.");
    } catch (error) {
      notify(error.message, true);
    }
  }

  const teacherStatus = status => status === "Pending" ? "Запрос ожидает подтверждения" : status === "Approved" ? "Доступ активен" : "Запрос отклонён";

  return <>
    <CenterProfile key={JSON.stringify(center)} center={center} onSaved={onCenterChanged} />
    <CenterLeads centerId={centerId} />
    <div className="dashboard-grid">
      <section className="dashboard-panel">
        <h2>{t("Добавить учителя")}</h2>
        <p>{t("Создайте аккаунт и сразу предоставьте доступ к ученикам центра.")}</p>
        <form className="dashboard-form" onSubmit={createTeacher}>
          <label>{t("Имя учителя")}<input {...teacherForm.field("fullName")} required maxLength={120} /></label>
          <label>{t("Телефон учителя")}<input {...teacherForm.field("phone")} required inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
          <label>{t("Пароль для входа")}<input {...teacherForm.field("password")} required type="password" minLength={8} maxLength={128} autoComplete="new-password" /></label>
          <button className="submit-button" type="submit" disabled={creatingTeacher}>{t("Создать аккаунт учителя")}</button>
        </form>
        <div className="dashboard-users dashboard-section">
          <AsyncBlock state={teachers} loadingText="Загружаем учителей…">
            {list => list.length ? list.map(teacher => (
              <article key={teacher.id} className="dashboard-user-row">
                <span><strong>{teacher.fullName}</strong><small>{teacher.phone}</small></span>
                <span>{t(teacherStatus(teacher.status))}</span>
                {teacher.status === "Pending" && (
                  <div className="dashboard-actions">
                    <button className="dashboard-action primary" type="button" onClick={() => reviewTeacher(teacher.id, true)}>{t("Разрешить")}</button>
                    <button className="dashboard-action danger" type="button" onClick={() => reviewTeacher(teacher.id, false)}>{t("Отклонить")}</button>
                  </div>
                )}
              </article>
            )) : <Empty>Учителей пока нет. Учитель также может отправить запрос самостоятельно.</Empty>}
          </AsyncBlock>
        </div>
      </section>
      <section className="dashboard-panel">
        <h2>{t("Ученики центра")}</h2>
        <form className="dashboard-form" onSubmit={requestStudent}>
          <label>{t("Телефон ученика для запроса родителю")}<input value={studentPhone} onChange={event => setStudentPhone(event.target.value)} required inputMode="tel" placeholder="+992XXXXXXXXX" /></label>
          <button className="submit-button" type="submit" disabled={requestingStudent}>{t("Запросить разрешение родителя")}</button>
        </form>
        <div className="dashboard-child-list dashboard-section"><CenterStudents state={students} onResults={setStudent} /></div>
      </section>
    </div>
    <CenterResults centerId={centerId} student={student} />
  </>;
}

export function PartnerDashboard() {
  const t = useT();
  const centers = useDashboardData("/api/center/overview");
  const [centerId, setCenterId] = useState(null);
  const list = centers.data || [];

  useEffect(() => {
    if (list.length && !list.some(center => center.id === centerId)) setCenterId(list[0].id);
  }, [list, centerId]);

  const current = list.find(center => center.id === centerId);

  return <>
    <DashboardHeading title="Кабинет центра" description="Управляйте учителями и учениками своего учебного центра." />
    <Notice />
    <section className="dashboard-panel">
      <label className="dashboard-form">{t("Мой центр")}
        <select value={centerId || ""} onChange={event => setCenterId(event.target.value)}>
          {centers.data === undefined ? <option>{t("Загружаем…")}</option>
            : !list.length ? <option value="">{t("Нет подключённого центра")}</option>
              : list.map(center => <option key={center.id} value={center.id}>{center.name}{center.verified ? "" : ` · ${t("без значка «Проверено»")}`}</option>)}
        </select>
      </label>
    </section>
    <div className="dashboard-section">
      <AsyncBlock state={centers} loadingText="Загружаем центр…">
        {() => !list.length
          ? <CenterApplicationPanel onSubmitted={centers.reload} />
          : current ? <CenterManagement key={current.id} center={current} onCenterChanged={centers.reload} /> : null}
      </AsyncBlock>
    </div>
    <AdminRoleApplicationPanel />
  </>;
}

export function TeacherDashboard() {
  const t = useT();
  const { request, notify } = useDashboard();
  const centers = useDashboardData("/api/centers");
  const memberships = useDashboardData("/api/teacher/centers");
  const [requestCenter, setRequestCenter] = useState("");
  const [openCenter, setOpenCenter] = useState(null);
  const [student, setStudent] = useState(null);
  const students = useDashboardData(openCenter ? `/api/center/${id(openCenter)}/students` : null);

  const [sendRequest, busy] = useSubmit(async () => {
    await request("/api/teacher/center-requests", { method: "POST", body: { centerId: requestCenter } });
    setRequestCenter("");
    memberships.reload();
    notify("Запрос отправлен центру.");
  });

  const membershipStatus = status => status === "Pending" ? "Ожидает подтверждения" : status === "Approved" ? "Доступ разрешён" : "Запрос отклонён";

  return <>
    <DashboardHeading title="Кабинет учителя" description="Запросите доступ к центру или откройте список назначенных учеников." />
    <Notice />
    <section className="dashboard-panel">
      <h2>{t("Запросить доступ к центру")}</h2>
      <form className="dashboard-form" onSubmit={sendRequest}>
        <label>{t("Учебный центр")}
          <select value={requestCenter} onChange={event => setRequestCenter(event.target.value)} required>
            {centers.data
              ? <><option value="">{t("Выберите центр")}</option>{centers.data.map(center => <option key={center.id} value={center.id}>{center.name} · {t(center.district)}</option>)}</>
              : <option value="">{t("Загружаем центры…")}</option>}
          </select>
        </label>
        <button className="submit-button" type="submit" disabled={busy}>{t("Отправить запрос")}</button>
      </form>
      <div className="dashboard-users dashboard-section">
        <AsyncBlock state={memberships} loadingText="Загружаем запросы…">
          {list => list.length ? list.map(center => (
            <article key={center.id} className="dashboard-user-row">
              <span><strong>{center.name}</strong><small>{t(center.category)} · {t(center.district)}</small></span>
              <span>{t(membershipStatus(center.status))}</span>
              {center.status === "Approved" && (
                <button className="dashboard-action primary" type="button" onClick={() => { setOpenCenter(center.id); setStudent(null); }}>{t("Показать учеников")}</button>
              )}
            </article>
          )) : <Empty>Запросов пока нет.</Empty>}
        </AsyncBlock>
      </div>
    </section>
    <section className="dashboard-panel dashboard-section">
      <h2>{t("Ученики центра")}</h2>
      <div className="dashboard-child-list">
        {openCenter ? <CenterStudents state={students} onResults={setStudent} /> : <Empty>Сначала выберите одобренный центр.</Empty>}
      </div>
    </section>
    <CenterResults centerId={openCenter} student={student} />
    <AdminRoleApplicationPanel />
  </>;
}
