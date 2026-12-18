import { useCallback, useEffect, useMemo, useState } from "react";
import { Link, useLocation } from "react-router-dom";
import { DashboardLayout } from "../../components/Layout.jsx";
import { useDocumentTitle, useT } from "../../i18n/preferences.jsx";
import { api, ApiError } from "../../lib/api.js";
import { useAuth } from "../../lib/auth.jsx";
import AdminDashboard from "./AdminDashboard.jsx";
import { PartnerDashboard, TeacherDashboard } from "./CenterDashboards.jsx";
import { DashboardContext, DashboardHeading, Notice, useDashboardApi } from "./common.jsx";
import ParentDashboard from "./ParentDashboard.jsx";
import StudentDashboard from "./StudentDashboard.jsx";

const roleViews = {
  Parent: ParentDashboard,
  Student: StudentDashboard,
  Admin: AdminDashboard,
  SuperAdmin: AdminDashboard,
  Partner: PartnerDashboard,
  Teacher: TeacherDashboard
};

export function LoginPrompt({ title, text }) {
  const t = useT();
  const location = useLocation();
  return (
    <section className="dashboard-panel dashboard-login">
      <h1>{t(title)}</h1>
      <p>{t(text)}</p>
      <Link className="filter-button" to={`/?login=1&return=${encodeURIComponent(location.pathname + location.hash)}`}>{t("Войти в ILM")}</Link>
    </section>
  );
}

// Кто вошёл: undefined — ещё проверяем, null — не вошли.
export function useCurrentAccount() {
  const { setUser } = useAuth();
  const [state, setState] = useState({ user: undefined, error: null });
  useEffect(() => {
    api("/api/auth/me")
      .then(user => { setUser(user); setState({ user, error: null }); })
      .catch(error => setState(error instanceof ApiError && error.status === 401 ? { user: null, error: null } : { user: undefined, error }));
  }, [setUser]);
  return state;
}

export default function DashboardPage() {
  const t = useT();
  const location = useLocation();
  useDocumentTitle("Личный кабинет — ILM");
  const { user, error } = useCurrentAccount();
  const [notice, setNotice] = useState({ message: "", isError: false });
  const request = useDashboardApi(user);
  const notify = useCallback((message, isError = false) => setNotice({ message: message || "", isError }), []);
  const context = useMemo(() => ({ user, request, notify, notice }), [user, request, notify, notice]);

  // Ссылка «Подключить центр» ведёт на #center-application; у ролей без этой формы объясняем, почему её нет.
  useEffect(() => {
    if (!user || location.hash !== "#center-application") return undefined;
    const timer = setTimeout(() => {
      if (!document.getElementById("center-application"))
        notify("Заявку на центр подают с аккаунта родителя или владельца центра. Зарегистрируйтесь под таким аккаунтом.");
    }, 1500);
    return () => clearTimeout(timer);
  }, [user, location.hash, notify]);

  let content;
  if (error) content = <p className="error-state">{t(error.message)}</p>;
  else if (user === undefined) content = <p className="loading-state">{t("Загружаем личный кабинет…")}</p>;
  else if (user === null) content = <LoginPrompt title="Войдите в личный кабинет" text="Результаты и управление аккаунтами доступны после входа." />;
  else {
    const View = roleViews[user.role];
    content = View ? <View /> : <>
      <DashboardHeading title="Личный кабинет" description="Для этой роли отдельная панель пока недоступна." />
      <Notice />
      <p>{t("Партнёрские заявки доступны через кабинет учебного центра.")}</p>
    </>;
  }

  return (
    <DashboardLayout className="dashboard-page" contentId="dashboard-content" links={[["/catalog", "Каталог"], ["/profile", "Профиль"]]}>
      <DashboardContext.Provider value={context}>{content}</DashboardContext.Provider>
    </DashboardLayout>
  );
}
