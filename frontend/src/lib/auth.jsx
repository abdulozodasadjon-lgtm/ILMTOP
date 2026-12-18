import { createContext, useCallback, useContext, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import { api } from "./api.js";
import { centerUrl } from "./format.js";
import AuthModal from "../components/AuthModal.jsx";

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [loginRequest, setLoginRequest] = useState(null);

  // Спрашивает сервер, кто вошёл. null — не вошли; ошибка сети пробрасывается.
  const refresh = useCallback(async () => {
    const response = await fetch("/api/auth/me", { credentials: "same-origin" });
    if (response.status === 401) {
      setUser(null);
      return null;
    }
    if (!response.ok) throw new Error("Не удалось проверить аккаунт");
    const account = await response.json();
    setUser(account);
    return account;
  }, []);

  const logout = useCallback(async () => {
    const response = await fetch("/api/auth/logout", { method: "POST", credentials: "same-origin" });
    if (!response.ok) throw new Error("Не удалось выйти из аккаунта. Попробуйте снова.");
    setUser(null);
  }, []);

  // Окно входа. returnTo — куда перейти после входа, onSuccess — что сделать вместо перехода.
  const openLogin = useCallback((options = {}) => setLoginRequest({ ...options, key: Date.now() }), []);

  const value = useMemo(() => ({ user, setUser, refresh, logout, openLogin }), [user, refresh, logout, openLogin]);

  return (
    <AuthContext.Provider value={value}>
      {children}
      <AuthModal
        request={loginRequest}
        onClose={() => setLoginRequest(null)}
        onLoggedIn={account => setUser(account)}
      />
    </AuthContext.Provider>
  );
}

export function useAuth() {
  return useContext(AuthContext);
}

// Переход к записи на пробный урок: записаться могут родители и ученики, связанные с родителем.
export function useBookingGuard() {
  const { refresh, openLogin } = useAuth();
  const navigate = useNavigate();
  return useCallback(async centerId => {
    const destination = centerUrl(centerId, "#booking");
    try {
      const account = await refresh();
      if (!account) {
        openLogin({ returnTo: destination });
        return;
      }
      if (account.role === "Student") {
        const status = await api("/api/student/parent-link-status");
        if (!status.linked) {
          navigate("/dashboard");
          return;
        }
      } else if (account.role !== "Parent") {
        throw new Error("Записаться могут родители и ученики, связанные с родителем.");
      }
      navigate(destination);
    } catch (error) {
      alert(error.message || "Не удалось проверить аккаунт");
    }
  }, [refresh, openLogin, navigate]);
}
