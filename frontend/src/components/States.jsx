import { useT } from "../i18n/preferences.jsx";
import { PageHeading } from "./Layout.jsx";
import Icon from "./Icon.jsx";

export function Loading({ text = "Загрузка данных…" }) {
  const t = useT();
  return <p className="loading-state">{t(text)}</p>;
}

export function ErrorText({ error }) {
  const t = useT();
  if (!error) return null;
  return <p className="error-state">{t(error.message || String(error))}</p>;
}

// Страница не загрузилась: та же подсказка и кнопка «Попробовать снова», что и раньше.
export function LoadError({ error }) {
  const t = useT();
  return (
    <>
      <PageHeading kicker="ОШИБКА ЗАГРУЗКИ" title="Не удалось загрузить данные" description="Проверьте, что backend запущен, затем обновите страницу." />
      <p className="error-state">{error.message}</p>
      <button className="filter-button retry-button" type="button" onClick={() => window.location.reload()}><Icon name="refresh" /> {t("Попробовать снова")}</button>
    </>
  );
}
