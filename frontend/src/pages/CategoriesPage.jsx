import { Link } from "react-router-dom";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { pluralCenters } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";

export default function CategoriesPage() {
  const t = useT();
  useDocumentTitle("Направления занятий — ILM");
  const { data: categories, error, loading } = useAsync(() => api("/api/categories"), []);

  return (
    <PageLayout page="categories">
      {loading ? <Loading /> : error ? <LoadError error={error} /> : <>
        <PageHeading kicker="НАЙДИТЕ СВОЁ" title="Направления занятий" description="Выберите интерес ребёнка и посмотрите подходящие центры Душанбе." />
        <section className="page-section">
          <div className="page-category-grid">
            {categories.map(category => (
              <Link key={category.id} className="category-card" to={`/catalog?category=${encodeURIComponent(category.name)}`}>
                <span className="category-icon"><Icon name={category.icon || "category"} /></span>
                <span><strong>{t(category.name)}</strong><small>{t(pluralCenters(category.count || 0))}</small></span>
                <Icon name="arrow_forward" />
              </Link>
            ))}
          </div>
        </section>
        <section className="page-section compact-section">
          <div className="section-heading"><div><span className="section-kicker">{t("ПОПУЛЯРНОЕ")}</span><h2>{t("Подборки для вас")}</h2></div></div>
          <div className="page-offer-links">
            <Link to="/offers"><Icon name="volunteer_activism" /><span><strong>{t("Бесплатный пробный урок")}</strong><small>{t("Попробуйте перед записью")}</small></span><Icon name="arrow_forward" /></Link>
            <Link to="/offers"><Icon name="sell" /><span><strong>{t("Скидки и предложения")}</strong><small>{t("Найдите выгодные занятия")}</small></span><Icon name="arrow_forward" /></Link>
          </div>
        </section>
      </>}
    </PageLayout>
  );
}
