import { useRef, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { BottomNav, Footer, HomeHeader, useBodyAttributes } from "../components/Layout.jsx";
import { HomeCenterCard } from "../components/CenterCard.jsx";
import Icon from "../components/Icon.jsx";
import LeadModal from "../components/LeadModal.jsx";
import { usePreferences, useDocumentTitle } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { useAuth } from "../lib/auth.jsx";
import { centerUrl, pluralCenters } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";

const districts = ["Сино", "Исмоили Сомони", "Фирдавси", "Шохмансур", "82 мкр", "91 мкр", "102 мкр", "Центр"];
const ages = ["Любой возраст", "3–5 лет", "6–9 лет", "10–13 лет", "14–17 лет"];
const collections = [
  ["БЕСПЛАТНО", "Бесплатный пробный урок", "volunteer_activism", ""],
  ["ВЫГОДНО", "Скидка до 20%", "sell", ""],
  ["НЦТ", "Подготовка к государственным экзаменам", "school", "Подготовка к НЦТ"],
  ["СПОРТ", "Секции для девочек и мальчиков", "sports_soccer", ""]
];
const steps = [
  ["01", "tune", "Подберите занятие", "Сравните цены, район и реальные отзывы родителей."],
  ["02", "confirmation_number", "Получите промокод", "Оставьте заявку за 15 секунд и получите персональный код."],
  ["03", "celebration", "Посетите пробный урок", "Покажите код центру и получите гарантированную выгоду."]
];

export default function HomePage() {
  const { t, toRussian } = usePreferences();
  const { user, refresh, openLogin } = useAuth();
  const navigate = useNavigate();
  const topCenters = useRef(null);
  const [categoryInput, setCategoryInput] = useState("");
  const [district, setDistrict] = useState("");
  const [ageIndex, setAgeIndex] = useState(0);
  const [searchResults, setSearchResults] = useState(null);
  const [leadRequest, setLeadRequest] = useState(null);
  useBodyAttributes({});
  useDocumentTitle("ILM — кружки и репетиторы в Душанбе");

  const { data, error } = useAsync(() => Promise.all([api("/api/categories"), api("/api/centers")]), []);
  const [categories, centers] = data || [[], []];
  const shownCenters = searchResults || centers;

  async function search(event) {
    event.preventDefault();
    const params = new URLSearchParams();
    const category = toRussian(categoryInput.trim());
    if (category) params.set("category", category);
    if (district) params.set("district", district);
    if (ageIndex) params.set("age", ages[ageIndex].split("–")[0]);
    try {
      setSearchResults(await api(`/api/centers?${params}`));
    } catch (searchError) {
      alert(searchError.message);
    }
    topCenters.current?.scrollIntoView({ behavior: "smooth" });
  }

  // Записаться могут родители и ученики, связанные с родителем.
  async function openLead(centerId) {
    let account = user;
    if (!account) {
      try {
        account = await refresh();
      } catch {
        alert("Не удалось проверить вход. Попробуйте ещё раз.");
        return;
      }
    }
    if (!account) {
      openLogin({ message: "Чтобы записаться на занятие, войдите или зарегистрируйтесь.", onSuccess: () => openLead(centerId) });
      return;
    }
    const center = centers.find(item => item.id === centerId);
    if (account.role === "Student") {
      const status = await api("/api/student/parent-link-status").catch(() => null);
      if (!status?.linked) {
        alert("Сначала отправьте запрос родителю и дождитесь подтверждения.");
        navigate("/dashboard");
        return;
      }
      setLeadRequest({ center, contact: { fullName: status.parentName, phone: status.parentPhone } });
      return;
    }
    if (account.role !== "Parent") {
      alert("Записаться могут родители и ученики, связанные с родителем.");
      return;
    }
    setLeadRequest({ center, contact: account });
  }

  return (
    <>
      <HomeHeader />
      <main>
        <section className="hero">
          <div className="container hero-grid">
            <div className="hero-copy">
              <span className="eyebrow">{t("ОБРАЗОВАНИЕ ДЛЯ КАЖДОГО РЕБЕНКА")}</span>
              <h1>{t("Найдите лучший кружок для вашего ребенка")}</h1>
              <p>{t("Секции, репетиторы и курсы в Душанбе с реальными отзывами и удобной записью.")}</p>
            </div>
            <div className="hero-art" aria-hidden="true">
              <div className="art-card art-card-main"><span className="art-icon"><Icon name="draw" /></span><span>{t("Творчество")}</span></div>
              <div className="art-card art-card-top"><span className="art-icon blue"><Icon name="language" /></span><span>{t("Английский")}</span></div>
              <div className="art-card art-card-bottom"><span className="art-icon coral"><Icon name="sports_soccer" /></span><span>{t("Спорт")}</span></div>
              <div className="hero-ring" />
            </div>
          </div>
          <div className="container search-wrap">
            <form className="search-panel" onSubmit={search}>
              <label className="search-field">
                <span>{t("Направление")}</span>
                <div className="input-shell">
                  <Icon name="search" />
                  <input value={categoryInput} onChange={event => setCategoryInput(event.target.value)} placeholder={t("Чему хотите научить?")} list="category-list" />
                  <datalist id="category-list">{categories.map(category => <option key={category.id} value={t(category.name)} />)}</datalist>
                </div>
              </label>
              <label className="search-field">
                <span>{t("Возраст ребенка")}</span>
                <button type="button" className="select-shell" onClick={() => setAgeIndex(index => (index + 1) % ages.length)}>
                  <span>{t(ages[ageIndex])}</span><Icon name="expand_more" />
                </button>
              </label>
              <label className="search-field">
                <span>{t("Район или ориентир")}</span>
                <select className="select-shell" value={district} onChange={event => setDistrict(event.target.value)}>
                  <option value="">{t("Любой район")}</option>
                  {districts.map(name => <option key={name} value={name}>{t(name)}</option>)}
                </select>
              </label>
              <button className="search-button" type="submit"><span>{t("Найти")}</span><Icon name="arrow_forward" /></button>
            </form>
          </div>
        </section>

        <section className="section container" id="categories">
          <div className="section-heading">
            <div><span className="section-kicker">{t("Выберите направление")}</span><h2>{t("Популярные категории")}</h2></div>
            <Link className="text-button" to="/categories">{t("Все категории")} <Icon name="arrow_forward" /></Link>
          </div>
          <div className="categories-grid">
            {categories.map(category => (
              <button key={category.id} type="button" className="category-card" onClick={() => setCategoryInput(t(category.name))}>
                <span className="category-icon"><Icon name={category.icon} /></span>
                <span><strong>{t(category.name)}</strong><small>{t(pluralCenters(category.count || 0))}</small></span>
              </button>
            ))}
          </div>
        </section>

        <section className="section collections-section">
          <div className="container">
            <div className="section-heading">
              <div><span className="section-kicker">{t("Подборки для вас")}</span><h2>{t("Начните с выгодного предложения")}</h2></div>
            </div>
            <div className="collections-grid">
              {collections.map(([kicker, title, icon, category]) => (
                <button key={title} type="button" className="collection-card" onClick={() => category && setCategoryInput(t(category))}>
                  <small>{t(kicker)}</small><strong>{t(title)}</strong><Icon name={icon} />
                </button>
              ))}
            </div>
          </div>
        </section>

        <section className="section container" id="top-centers" ref={topCenters}>
          <div className="section-heading">
            <div><span className="section-kicker">{t("Проверено родителями")}</span><h2>{t("Топ центров по отзывам")}</h2></div>
            <Link className="text-button" to="/catalog">{t("Смотреть все")} <Icon name="arrow_forward" /></Link>
          </div>
          <div className="centers-grid">
            {error
              ? <p className="error-state" style={{ gridColumn: "1/-1" }}>{t("Не удалось загрузить центры. Проверьте подключение и обновите страницу.")}</p>
              : data && !shownCenters.length
                ? <p style={{ gridColumn: "1/-1", color: "#77837c" }}>{t("По этим фильтрам пока ничего не найдено.")}</p>
                : shownCenters.map(center => (
                  <HomeCenterCard key={center.id} center={center} onLead={openLead} onOpen={id => navigate(centerUrl(id))} />
                ))}
          </div>
        </section>

        <section className="section container how-section" id="how">
          <div className="section-heading centered">
            <div><span className="section-kicker">{t("Просто и надежно")}</span><h2>{t("Как это работает")}</h2></div>
          </div>
          <div className="steps-grid">
            {steps.map(([number, icon, title, text]) => (
              <article key={number} className="step-card">
                <span className="step-number">{number}</span>
                <div className="step-icon"><Icon name={icon} /></div>
                <h3>{t(title)}</h3><p>{t(text)}</p>
              </article>
            ))}
          </div>
        </section>

        <section className="business-section" id="business">
          <div className="container business-card">
            <div>
              <span className="section-kicker">{t("Для учебных центров")}</span>
              <h2>{t("Получайте новых учеников")}<br />{t("без рекламы")}</h2>
              <p>{t("Подключайтесь к платформе и получайте целевые заявки от родителей. Войдите как родитель или владелец центра, заполните заявку, и администратор её проверит.")}</p>
              <Link className="business-button" to="/dashboard#center-application">{t("Подключить центр")} <Icon name="arrow_forward" /></Link>
            </div>
            <div className="business-art">
              <div className="mini-chart"><span /><span /><span /><span /><span /></div>
            </div>
          </div>
        </section>
      </main>
      <Footer variant="home" />
      <BottomNav current="home" variant="home" />
      <LeadModal request={leadRequest} onClose={() => setLeadRequest(null)} />
    </>
  );
}
