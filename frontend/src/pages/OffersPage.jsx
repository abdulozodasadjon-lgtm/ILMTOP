import { CentersGrid } from "../components/CenterCard.jsx";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { useAsync } from "../lib/useAsync.js";

export default function OffersPage() {
  const t = useT();
  useDocumentTitle("Пробные уроки и скидки — ILM");
  const { data, error, loading } = useAsync(() => api("/api/centers"), []);
  const offers = (data || []).filter(center => center.freeTrial || Number(center.discount) > 0);
  return (
    <PageLayout page="offers">
      {loading ? <Loading /> : error ? <LoadError error={error} /> : <>
        <PageHeading kicker="СПЕЦИАЛЬНЫЕ ПРЕДЛОЖЕНИЯ" title="Попробуйте и выберите" description="Центры с бесплатными пробными занятиями и актуальными скидками." />
        <section className="page-section">
          <div className="offer-intro">
            <span className="offer-icon"><Icon name="redeem" /></span>
            <div><h2>{t("Начните без риска")}</h2><p>{t("Запросите занятие на странице центра и получите промокод для записи.")}</p></div>
          </div>
          <CentersGrid items={offers} emptyMessage="Сейчас предложений нет. Посмотрите все занятия в каталоге." />
        </section>
      </>}
    </PageLayout>
  );
}
