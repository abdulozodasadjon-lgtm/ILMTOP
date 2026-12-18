import { CentersGrid } from "../components/CenterCard.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { useFavorites } from "../lib/favorites.jsx";
import { useAsync } from "../lib/useAsync.js";

export default function FavoritesPage() {
  useDocumentTitle("Избранное — ILM");
  const { has } = useFavorites();
  const { data, error, loading } = useAsync(() => api("/api/centers"), []);
  const saved = (data || []).filter(center => has(center.id));
  return (
    <PageLayout page="favorites">
      {loading ? <Loading /> : error ? <LoadError error={error} /> : <>
        <PageHeading kicker="ВАШ ВЫБОР" title="Избранные центры" description="Сохранённые варианты доступны здесь на этом устройстве." />
        <section className="page-section">
          <CentersGrid items={saved} emptyMessage="Пока ничего не сохранено. Нажмите на сердечко в карточке центра, чтобы добавить его сюда." />
        </section>
      </>}
    </PageLayout>
  );
}
