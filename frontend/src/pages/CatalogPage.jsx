import { useEffect, useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";
import { CentersGrid } from "../components/CenterCard.jsx";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle, usePreferences } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { pluralCenters, sortCenters } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";

const filterKeys = ["category", "district", "age"];

function queryFrom(params) {
  const query = new URLSearchParams();
  for (const key of filterKeys) {
    const value = (params.get(key) || "").trim();
    if (value) query.set(key, value);
  }
  return query.toString();
}

export default function CatalogPage() {
  const { t, settings, update } = usePreferences();
  useDocumentTitle("Каталог занятий — ILM");
  const [searchParams, setSearchParams] = useSearchParams();
  const query = queryFrom(searchParams);
  const [filters, setFilters] = useState(() => Object.fromEntries(filterKeys.map(key => [key, searchParams.get(key) || ""])));
  const [districts, setDistricts] = useState(null);
  const [sortError, setSortError] = useState(false);

  const categories = useAsync(() => api("/api/categories"), []);
  const centers = useAsync(() => api(query ? `/api/centers?${query}` : "/api/centers"), [query]);

  // Список районов берём из первой загрузки, чтобы он не сужался после фильтра.
  useEffect(() => {
    if (centers.data && !districts)
      setDistricts([...new Set(centers.data.map(center => center.district).filter(Boolean))].sort());
  }, [centers.data, districts]);

  const sorted = useMemo(() => sortCenters(centers.data || [], settings.sortOrder), [centers.data, settings.sortOrder]);

  function submit(event) {
    event.preventDefault();
    const next = new URLSearchParams();
    for (const key of filterKeys) if (filters[key].trim()) next.set(key, filters[key].trim());
    if (next.toString() === query) centers.reload();
    else setSearchParams(next, { replace: true });
  }

  const setFilter = key => event => setFilters(current => ({ ...current, [key]: event.target.value }));

  const firstLoad = categories.loading || (centers.loading && !districts);
  const loadError = categories.error || (!districts && centers.error);
  return (
    <PageLayout page="catalog">
      {firstLoad ? <Loading /> : loadError ? <LoadError error={loadError} /> : <>
        <PageHeading kicker="КАТАЛОГ ILM" title="Занятия для каждого ребёнка" description="Сравните учебные центры, условия и цены — и выберите подходящее." />
        <form className="catalog-filters" onSubmit={submit}>
          <label>{t("Направление")}
            <select value={filters.category} onChange={setFilter("category")}>
              <option value="">{t("Все направления")}</option>
              {categories.data.map(category => <option key={category.id} value={category.name}>{t(category.name)}</option>)}
            </select>
          </label>
          <label>{t("Район")}
            <select value={filters.district} onChange={setFilter("district")}>
              <option value="">{t("Весь Душанбе")}</option>
              {(districts || []).map(district => <option key={district} value={district}>{t(district)}</option>)}
            </select>
          </label>
          <label>{t("Возраст от")}<input value={filters.age} onChange={setFilter("age")} type="number" min={1} max={18} inputMode="numeric" placeholder={t("Например, 7")} /></label>
          <label>{t("Сортировка")}
            <select value={settings.sortOrder} onChange={event => setSortError(!update({ sortOrder: event.target.value }))}>
              <option value="rating">{t("По рейтингу")}</option>
              <option value="price">{t("Сначала дешевле")}</option>
              <option value="name">{t("По названию")}</option>
            </select>
          </label>
          <button className="filter-button" type="submit"><Icon name="search" /> {t("Найти")}</button>
        </form>
        <section className="page-section catalog-results">
          <div className="section-heading">
            <div><span className="section-kicker">{t("ВЫБИРАЙТЕ СВОЁ")}</span><h2>{t("Учебные центры")}</h2></div>
            <span className="result-count">{t(pluralCenters(sorted.length))}</span>
          </div>
          {sortError && <p className="error-state">{t("Не удалось сохранить сортировку в браузере.")}</p>}
          <div>
            {centers.loading ? <p className="loading-state">{t("Загружаем занятия…")}</p>
              : centers.error ? <p className="error-state">{t(centers.error.message)}. {t("Обновите страницу и попробуйте снова.")}</p>
                : <CentersGrid items={sorted} emptyMessage="По вашему запросу ничего не найдено." />}
          </div>
        </section>
      </>}
    </PageLayout>
  );
}
