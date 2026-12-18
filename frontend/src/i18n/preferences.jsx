import { createContext, useCallback, useContext, useEffect, useMemo, useState } from "react";
import { reverseCategories } from "./dictionary.js";
import { translateTo } from "./translate.js";

const storageKey = "ilm-preferences";
export const themes = ["green", "blue", "rose", "amber", "teal", "purple", "coral", "navy"];
const defaults = {
  theme: "green",
  language: "ru",
  displayName: "",
  avatar: "",
  appearance: "system",
  textSize: "normal",
  compact: false,
  reduceMotion: false,
  sortOrder: "rating"
};

function normalize(saved) {
  return {
    ...defaults,
    ...saved,
    theme: themes.includes(saved.theme) ? saved.theme : defaults.theme,
    language: saved.language === "tg" ? "tg" : "ru",
    appearance: ["system", "light", "dark"].includes(saved.appearance) ? saved.appearance : defaults.appearance,
    textSize: saved.textSize === "large" ? "large" : "normal",
    compact: saved.compact === true,
    reduceMotion: saved.reduceMotion === true,
    sortOrder: ["rating", "price", "name"].includes(saved.sortOrder) ? saved.sortOrder : defaults.sortOrder
  };
}

function readSettings() {
  try {
    const saved = JSON.parse(localStorage.getItem(storageKey) || "{}");
    return saved && typeof saved === "object" ? normalize(saved) : { ...defaults };
  } catch (error) {
    console.error("Не удалось загрузить настройки профиля", error);
    return { ...defaults };
  }
}

const systemColorScheme = typeof window !== "undefined" && window.matchMedia
  ? window.matchMedia("(prefers-color-scheme: dark)")
  : null;

// Тема, тёмный режим, размер текста и т. п. задаются атрибутами <html>, на них опирается styles.css.
export function applySettingsToDocument(settings) {
  const root = document.documentElement;
  const isDark = settings.appearance === "dark" || (settings.appearance === "system" && systemColorScheme?.matches);
  root.dataset.theme = settings.theme;
  root.dataset.colorScheme = isDark ? "dark" : "light";
  root.dataset.textSize = settings.textSize;
  root.dataset.compact = String(settings.compact);
  root.dataset.reduceMotion = String(settings.reduceMotion);
  root.lang = settings.language === "tg" ? "tg" : "ru";
}

const PreferencesContext = createContext(null);

export function PreferencesProvider({ children }) {
  const [settings, setSettings] = useState(readSettings);

  useEffect(() => {
    applySettingsToDocument(settings);
    if (!systemColorScheme) return undefined;
    const onChange = () => applySettingsToDocument(settings);
    systemColorScheme.addEventListener("change", onChange);
    return () => systemColorScheme.removeEventListener("change", onChange);
  }, [settings]);

  // Возвращает false, если браузер не дал сохранить (например, нет места под фото).
  const update = useCallback(patch => {
    const next = normalize({ ...settings, ...patch });
    try {
      localStorage.setItem(storageKey, JSON.stringify(next));
    } catch (error) {
      console.error("Не удалось сохранить настройки профиля", error);
      return false;
    }
    setSettings(next);
    return true;
  }, [settings]);

  const t = useCallback(value => translateTo(settings.language, value), [settings.language]);

  const value = useMemo(() => ({
    settings,
    update,
    t,
    toggleLanguage: () => update({ language: settings.language === "ru" ? "tg" : "ru" }),
    toRussian: text => reverseCategories[text] || text
  }), [settings, update, t]);

  return <PreferencesContext.Provider value={value}>{children}</PreferencesContext.Provider>;
}

export function usePreferences() {
  return useContext(PreferencesContext);
}

export function useT() {
  return useContext(PreferencesContext).t;
}

// Заголовок вкладки браузера, переведённый на выбранный язык.
export function useDocumentTitle(title) {
  const t = useT();
  useEffect(() => {
    if (title) document.title = t(title);
  }, [title, t]);
}
