import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { useT } from "../../i18n/preferences.jsx";
import { apiRequest, ApiError } from "../../lib/api.js";
import { todayIso } from "../../lib/format.js";
import { useAsync } from "../../lib/useAsync.js";

export const roleNames = {
  Parent: "Родитель",
  Student: "Ученик",
  Teacher: "Учитель",
  Partner: "Учебный центр",
  Admin: "Администратор",
  SuperAdmin: "Супер-администратор"
};
export const allRoles = ["Parent", "Student", "Teacher", "Partner", "Admin", "SuperAdmin"];

export const DashboardContext = createContext(null);

export function useDashboard() {
  return useContext(DashboardContext);
}

// Cookie входа общий для всех вкладок: если в другой вкладке вошли под другим аккаунтом,
// эта страница шлёт запросы уже от него. Объясняем это вместо голого «403».
async function describeAccessProblem(status, user) {
  try {
    const response = await fetch("/api/auth/me", { credentials: "same-origin" });
    if (!response.ok) return "Сессия закончилась. Войдите снова.";
    const current = await response.json();
    if (user && (current.id !== user.id || current.role !== user.role))
      return `Вы вошли под другим аккаунтом (${current.fullName}, ${roleNames[current.role] || current.role}), например в другой вкладке. Обновите страницу или войдите снова под нужным аккаунтом.`;
  } catch {
    // сеть недоступна: ниже общий текст
  }
  return status === 401 ? "Сессия закончилась. Войдите снова." : "Недостаточно прав для этого действия.";
}

// Запрос кабинета: возвращает { data, total } и даёт понятный текст ошибки доступа.
export function useDashboardApi(user) {
  return useCallback(async (url, options) => {
    try {
      return await apiRequest(url, options);
    } catch (error) {
      if (error instanceof ApiError && !error.message) {
        error.message = error.status === 401 || error.status === 403
          ? await describeAccessProblem(error.status, user)
          : `Ошибка запроса (${error.status})`;
      }
      throw error;
    }
  }, [user]);
}

// Данные кабинета: как useAsync, но через запрос кабинета; data — тело ответа.
export function useDashboardData(url, deps = []) {
  const { request } = useDashboard();
  return useAsync(async () => (url ? (await request(url)).data : null), [url, ...deps]);
}

// Состояние формы: field("name") даёт value/onChange для поля.
export function useForm(initial) {
  const [values, setValues] = useState(initial);
  const field = name => ({
    name,
    value: values[name] ?? "",
    onChange: event => setValues(current => ({ ...current, [name]: event.target.value }))
  });
  return { values, setValues, field, reset: () => setValues(initial) };
}

// Отправка формы: ошибки показываются в общем уведомлении кабинета.
export function useSubmit(action) {
  const { notify } = useDashboard();
  const [busy, setBusy] = useState(false);
  return [async event => {
    event?.preventDefault();
    setBusy(true);
    try {
      await action();
    } catch (error) {
      notify(error.message, true);
    } finally {
      setBusy(false);
    }
  }, busy];
}

export function Notice() {
  const t = useT();
  const { notice } = useDashboard();
  return (
    <div className={`dashboard-notice${notice.isError ? " error" : ""}`} role="status" hidden={!notice.message}>
      {notice.message ? t(notice.message) : ""}
    </div>
  );
}

export function DashboardHeading({ title, description }) {
  const t = useT();
  const { user } = useDashboard();
  return (
    <div className="dashboard-heading">
      <div>
        <span className="section-kicker">{t(`ILM · ${roleNames[user.role] || user.role}`)}</span>
        <h1>{t(title)}</h1><p>{t(description)}</p>
      </div>
    </div>
  );
}

export function Empty({ children }) {
  const t = useT();
  return <div className="dashboard-empty">{typeof children === "string" ? t(children) : children}</div>;
}

// Список, который грузится с сервера: «Загружаем…», ошибка или содержимое.
export function AsyncBlock({ state, loadingText, children }) {
  const t = useT();
  if (state.loading && state.data == null) return <p className="loading-state">{t(loadingText)}</p>;
  if (state.error) return <p className="error-state">{t(state.error.message)}</p>;
  if (state.data == null) return null;
  return children(state.data);
}

export function GenderAndBirthDate({ field }) {
  const t = useT();
  return (
    <div className="form-row-2">
      <label>{t("Пол")}
        <select {...field("gender")}>
          <option value="">{t("Не указан")}</option>
          <option value="Male">{t("Мужской")}</option>
          <option value="Female">{t("Женский")}</option>
        </select>
      </label>
      <label>{t("Дата рождения")}<input {...field("birthDate")} type="date" max={todayIso()} /></label>
    </div>
  );
}

export function applicationStatusText(status) {
  return status === "Pending" ? "На проверке" : status === "Approved" ? "Одобрена" : "Отклонена";
}

// Прокрутка к панели, которая только что открылась (результаты ученика и т. п.).
export function useScrollIntoView(ref, key) {
  useEffect(() => {
    if (key) ref.current?.scrollIntoView({ behavior: "smooth", block: "start" });
  }, [ref, key]);
}
