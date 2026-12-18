import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import { useT } from "../i18n/preferences.jsx";
import { formatPhone, safeReturnPath, todayIso } from "../lib/format.js";
import Icon from "./Icon.jsx";

const emptyForm = { fullName: "", role: "Parent", gender: "", birthDate: "", phone: "", password: "" };

export default function AuthModal({ request, onClose, onLoggedIn }) {
  const t = useT();
  const navigate = useNavigate();
  const [mode, setMode] = useState("login");
  const [form, setForm] = useState(emptyForm);
  const [message, setMessage] = useState("");
  const [busy, setBusy] = useState(false);
  const open = Boolean(request);
  const isRegister = mode === "register";

  useEffect(() => {
    if (!request) return;
    setMode("login");
    setMessage(request.message || "");
  }, [request]);

  const field = name => ({
    value: form[name],
    onChange: event => setForm(current => ({
      ...current,
      [name]: name === "phone" ? formatPhone(event.target.value) : event.target.value
    }))
  });

  function switchMode(next) {
    setMode(next);
    setMessage("");
  }

  async function submit(event) {
    event.preventDefault();
    setBusy(true);
    setMessage("");
    try {
      const response = await fetch(isRegister ? "/api/auth/register" : "/api/auth/login", {
        method: "POST",
        credentials: "same-origin",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          fullName: form.fullName,
          phone: form.phone,
          password: form.password,
          ...(isRegister ? { role: form.role, gender: form.gender || null, birthDate: form.birthDate || null } : {})
        })
      });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(result.message || "Не удалось выполнить вход");
      onLoggedIn(result);
      setForm(emptyForm);
      const current = request;
      onClose();
      if (current?.onSuccess) await current.onSuccess(result);
      else navigate(safeReturnPath(current?.returnTo) || "/dashboard");
    } catch (error) {
      setMessage(error.message || "Ошибка соединения с сервером");
    } finally {
      setBusy(false);
    }
  }

  return (
    <div
      className={`modal-backdrop${open ? " open" : ""}`}
      aria-hidden={!open}
      onClick={event => { if (event.target === event.currentTarget) onClose(); }}
    >
      <div className="modal" role="dialog" aria-modal="true" aria-labelledby="auth-title">
        <button className="modal-close" type="button" onClick={onClose} aria-label={t("Закрыть")}><Icon name="close" /></button>
        <span className="modal-kicker">{t("Аккаунт ILM")}</span>
        <h2 id="auth-title">{t(isRegister ? "Создать аккаунт" : "Войти в аккаунт")}</h2>
        <p className="modal-subtitle">{t("Записывайте детей на занятия, подавайте заявки центра или подключайтесь как учитель.")}</p>
        <div className="auth-tabs">
          <button type="button" className={isRegister ? "" : "active"} onClick={() => switchMode("login")}>{t("Вход")}</button>
          <button type="button" className={isRegister ? "active" : ""} onClick={() => switchMode("register")}>{t("Регистрация")}</button>
        </div>
        <form onSubmit={submit}>
          {isRegister && <>
            <label><span>{t("Ваше имя")}</span><input {...field("fullName")} required autoComplete="name" maxLength={120} placeholder={t("Имя и фамилия")} /></label>
            <label><span>{t("Тип аккаунта")}</span>
              <select {...field("role")}>
                <option value="Parent">{t("Родитель")}</option>
                <option value="Student">{t("Ученик")}</option>
                <option value="Teacher">{t("Учитель")}</option>
                <option value="Partner">{t("Учебный центр")}</option>
              </select>
            </label>
            <div className="form-row-2">
              <label><span>{t("Пол")}</span>
                <select {...field("gender")}>
                  <option value="">{t("Не указан")}</option>
                  <option value="Male">{t("Мужской")}</option>
                  <option value="Female">{t("Женский")}</option>
                </select>
              </label>
              <label><span>{t("Дата рождения")}</span><input {...field("birthDate")} type="date" max={todayIso()} /></label>
            </div>
          </>}
          <label><span>{t("Номер телефона")}</span><input {...field("phone")} required inputMode="tel" autoComplete="tel" placeholder="+992 (XX) XXX-XX-XX" /></label>
          <label><span>{t("Пароль")}</span><input {...field("password")} required type="password" minLength={8} maxLength={128} autoComplete={isRegister ? "new-password" : "current-password"} placeholder={t("Не менее 8 символов")} /></label>
          {message && <p className="auth-message" role="status">{t(message)}</p>}
          <button className="submit-button" type="submit" disabled={busy}>{t(isRegister ? "Зарегистрироваться" : "Войти")}</button>
        </form>
      </div>
    </div>
  );
}
