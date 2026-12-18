import { Link } from "react-router-dom";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";

export default function NotFoundPage() {
  const t = useT();
  useDocumentTitle("Страница не найдена — ILM");
  return (
    <PageLayout page="notfound">
      <PageHeading kicker="404" title="Страница не найдена" description="Проверьте ссылку или выберите центр из каталога." />
      <Link className="filter-button inline-button" to="/catalog">{t("Открыть каталог")}</Link>
    </PageLayout>
  );
}
