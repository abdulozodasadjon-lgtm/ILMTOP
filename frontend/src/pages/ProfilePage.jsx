import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { useDocumentTitle, usePreferences } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { useAuth } from "../lib/auth.jsx";
import { ageFrom, pluralYears, todayIso } from "../lib/format.js";

const themeChoices = [
  ["green", "Зелёный"], ["blue", "Синий"], ["rose", "Розовый"], ["amber", "Янтарный"],
  ["teal", "Бирюзовый"], ["purple", "Фиолетовый"], ["coral", "Коралловый"], ["navy", "Тёмно-синий"]
];

// Уменьшает фото профиля до 320 px и сохраняет как JPEG data URL (хранится только в браузере).
function compressImage(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onerror = () => reject(new Error("Не удалось прочитать файл."));
    reader.onload = () => {
      const image = new Image();
      image.onerror = () => reject(new Error("Выберите корректное изображение."));
      image.onload = () => {
        const scale = Math.min(1, 320 / Math.max(image.width, image.height));
        const canvas = document.createElement("canvas");
        canvas.width = Math.max(1, Math.round(image.width * scale));
        canvas.height = Math.max(1, Math.round(image.height * scale));
        const context = canvas.getContext("2d");
        if (!context) {
          reject(new Error("Браузер не смог обработать изображение."));
          return;
        }
        context.drawImage(image, 0, 0, canvas.width, canvas.height);
        canvas.toBlob(blob => {
          if (!blob) {
            reject(new Error("Не удалось обработать изображение."));
            return;
          }
          const result = new FileReader();
          result.onerror = () => reject(new Error("Не удалось сохранить изображение."));
          result.onload = () => resolve(result.result);
          result.readAsDataURL(blob);
        }, "image/jpeg", 0.8);
      };
      image.src = reader.result;
    };
    reader.readAsDataURL(file);
  });
}

function Feedback({ feedback }) {
  const { t } = usePreferences();
  return (
    <p className={`form-feedback${feedback ? ` ${feedback.error ? "error" : "success"}-feedback` : ""}`} role="status" aria-live="polite">
      {feedback ? t(feedback.text) : null}
    </p>
  );
}

// Личные данные аккаунта (имя, пол, дата рождения) хранятся на сервере.
function AccountDetailsForm({ account, onSaved }) {
  const { t } = usePreferences();
  const [form, setForm] = useState({ fullName: "", gender: "", birthDate: "" });
  const [feedback, setFeedback] = useState(null);

  useEffect(() => {
    setForm({
      fullName: account.fullName || "",
      gender: account.gender === "Male" || account.gender === "Female" ? account.gender : "",
      birthDate: account.birthDate || ""
    });
  }, [account]);

  const age = ageFrom(form.birthDate);
  const field = name => ({ value: form[name], onChange: event => setForm(current => ({ ...current, [name]: event.target.value })) });

  async function submit(event) {
    event.preventDefault();
    try {
      const result = await api("/api/account/profile", {
        method: "PUT",
        body: { fullName: form.fullName, gender: form.gender || null, birthDate: form.birthDate || null }
      });
      onSaved(result);
      setFeedback({ text: "Данные сохранены" });
    } catch (error) {
      setFeedback({ error: true, text: error.message });
    }
  }

  return (
    <form className="account-details-form" onSubmit={submit}>
      <span className="section-kicker">{t("ЛИЧНЫЕ ДАННЫЕ")}</span>
      <label className="profile-field">{t("Имя и фамилия")}<input {...field("fullName")} required maxLength={120} autoComplete="name" /></label>
      <label className="profile-field">{t("Пол")}
        <select {...field("gender")}>
          <option value="">{t("Не указан")}</option>
          <option value="Male">{t("Мужской")}</option>
          <option value="Female">{t("Женский")}</option>
        </select>
      </label>
      <label className="profile-field">{t("Дата рождения")}<input {...field("birthDate")} type="date" max={todayIso()} />
        <small>{age !== null && age >= 0 ? t(`Возраст: ${pluralYears(age)}`) : ""}</small>
      </label>
      <button className="submit-button" type="submit">{t("Сохранить данные")}</button>
      <Feedback feedback={feedback} />
    </form>
  );
}

function AccountStatus({ account, error, loggedOut, displayName, onLogout }) {
  const { t } = usePreferences();
  if (error) return <div className="account-status"><p className="error-state">{t(error.message)}</p></div>;
  if (account === undefined) return <div className="account-status">{t("Проверяем аккаунт…")}</div>;
  if (!account) {
    return (
      <div className="account-status">
        <p>{t(loggedOut ? "Вы вышли из аккаунта." : "Аккаунт не найден. Войдите, чтобы отправлять заявки и смотреть их историю.")}</p>
        <Link className="filter-button" to="/?login=1">{t("Войти в аккаунт")}</Link>
      </div>
    );
  }
  return (
    <div className="account-status">
      <span className="section-kicker">{t("АККАУНТ ILM")}</span>
      <strong>{displayName || account.fullName || t("Пользователь")}</strong>
      <small>{account.phone || ""}</small>
      <p>{t("Имя, пол и дату рождения можно изменить ниже, в блоке «Личные данные».")}</p>
      <Link className="filter-button" to="/dashboard">{t("Открыть личный кабинет")}</Link>
      <button className="text-button profile-logout" type="button" onClick={onLogout}>{t("Выйти")}</button>
    </div>
  );
}

export default function ProfilePage() {
  const { t, settings, update } = usePreferences();
  const { refresh, logout, setUser } = useAuth();
  useDocumentTitle("Мой профиль — ILM");
  const [account, setAccount] = useState(undefined);
  const [accountError, setAccountError] = useState(null);
  const [loggedOut, setLoggedOut] = useState(false);
  const [avatar, setAvatar] = useState(settings.avatar);
  const [displayName, setDisplayName] = useState(settings.displayName);
  const [feedback, setFeedback] = useState(null);

  useEffect(() => {
    refresh().then(setAccount).catch(error => {
      console.error("Не удалось проверить аккаунт", error);
      setAccountError(error);
    });
  }, [refresh]);

  function savePreference(patch) {
    if (!update(patch)) setFeedback({ error: true, text: "Не удалось сохранить настройку. Проверьте свободное место в браузере." });
  }

  async function onAvatarFile(event) {
    const input = event.target;
    const file = input.files && input.files[0];
    if (!file) return;
    if (!file.type.startsWith("image/")) {
      setFeedback({ error: true, text: "Выберите файл изображения." });
      input.value = "";
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      setFeedback({ error: true, text: "Размер изображения должен быть меньше 5 МБ." });
      input.value = "";
      return;
    }
    try {
      setAvatar(await compressImage(file));
      setFeedback({ text: "Фото готово. Нажмите «Сохранить настройки»." });
    } catch (error) {
      setFeedback({ error: true, text: error.message });
    }
  }

  function submit(event) {
    event.preventDefault();
    const saved = update({ displayName: displayName.trim(), avatar });
    setFeedback(saved
      ? { text: "Настройки сохранены" }
      : { error: true, text: "Не удалось сохранить настройки. Проверьте свободное место в браузере." });
  }

  async function onLogout() {
    try {
      await logout();
      setAccount(null);
      setLoggedOut(true);
    } catch {
      setFeedback({ error: true, text: "Не удалось выйти из аккаунта. Попробуйте снова." });
    }
  }

  return (
    <PageLayout page="profile">
      <PageHeading kicker="ILM PROFILE" title="Настройки профиля" description="Оформите ILM под себя: выберите фото, цвет, язык и удобный режим отображения." />
      <section className="profile-layout">
        <div className="profile-card">
          <div className="profile-avatar-wrap">
            <div className="profile-avatar-preview">{avatar ? <img src={avatar} alt={t("Фото профиля")} /> : <Icon name="person" />}</div>
            <label className="avatar-upload-button" htmlFor="avatar-file"><Icon name="add_a_photo" /> {t("Загрузить фото")}</label>
            <input id="avatar-file" type="file" accept="image/*" hidden onChange={onAvatarFile} />
            <button className="remove-avatar-button" type="button" onClick={() => setAvatar("")}>{t("Удалить фото")}</button>
          </div>
          <AccountStatus account={account} error={accountError} loggedOut={loggedOut} displayName={settings.displayName} onLogout={onLogout} />
          {account && <AccountDetailsForm account={account} onSaved={result => { setAccount(result); setUser(result); }} />}
        </div>
        <form className="profile-settings" onSubmit={submit}>
          <label className="profile-field">{t("Имя для отображения")}
            <input value={displayName} onChange={event => setDisplayName(event.target.value)} maxLength={60} placeholder={t("Например, Ситора")} />
            <small>{t("Это имя видно только в вашем браузере.")}</small>
          </label>
          <fieldset className="profile-fieldset">
            <legend>{t("Цвет оформления")}</legend>
            <div className="theme-options">
              {themeChoices.map(([theme, name]) => (
                <button key={theme} type="button" className={`theme-choice theme-${theme}${settings.theme === theme ? " selected" : ""}`} aria-label={t(name)} onClick={() => savePreference({ theme })} />
              ))}
            </div>
          </fieldset>
          <label className="profile-field" htmlFor="profile-language">{t("Язык интерфейса")}
            <select id="profile-language" value={settings.language} onChange={event => savePreference({ language: event.target.value })}>
              <option value="ru">{t("Русский")}</option>
              <option value="tg">{t("Тоҷикӣ")}</option>
            </select>
          </label>
          <fieldset className="profile-fieldset additional-settings">
            <legend>{t("Дополнительные настройки")}</legend>
            <label className="profile-field" htmlFor="profile-appearance">{t("Внешний вид")}
              <select id="profile-appearance" value={settings.appearance} onChange={event => savePreference({ appearance: event.target.value })}>
                <option value="system">{t("Как в системе")}</option>
                <option value="light">{t("Светлая")}</option>
                <option value="dark">{t("Тёмная")}</option>
              </select>
            </label>
            <label className="profile-field" htmlFor="profile-text-size">{t("Размер текста")}
              <select id="profile-text-size" value={settings.textSize} onChange={event => savePreference({ textSize: event.target.value })}>
                <option value="normal">{t("Обычный")}</option>
                <option value="large">{t("Увеличенный")}</option>
              </select>
            </label>
            <label className="profile-field" htmlFor="profile-sort-order">{t("Сортировка каталога")}
              <select id="profile-sort-order" value={settings.sortOrder} onChange={event => savePreference({ sortOrder: event.target.value })}>
                <option value="rating">{t("По рейтингу")}</option>
                <option value="price">{t("Сначала дешевле")}</option>
                <option value="name">{t("По названию")}</option>
              </select>
              <small>{t("Сортировка применяется к списку центров в каталоге.")}</small>
            </label>
            <label className="setting-toggle" htmlFor="profile-compact">
              <span><strong>{t("Компактный каталог")}</strong><small>{t("Карточки занимают меньше места.")}</small></span>
              <input id="profile-compact" type="checkbox" checked={settings.compact} onChange={event => savePreference({ compact: event.target.checked })} />
            </label>
            <label className="setting-toggle" htmlFor="profile-reduce-motion">
              <span><strong>{t("Уменьшить анимацию")}</strong><small>{t("Меньше движения и переходов на страницах.")}</small></span>
              <input id="profile-reduce-motion" type="checkbox" checked={settings.reduceMotion} onChange={event => savePreference({ reduceMotion: event.target.checked })} />
            </label>
          </fieldset>
          <button className="submit-button profile-save-button" type="submit">{t("Сохранить настройки")} <Icon name="check" /></button>
          <Feedback feedback={feedback} />
        </form>
      </section>
    </PageLayout>
  );
}
