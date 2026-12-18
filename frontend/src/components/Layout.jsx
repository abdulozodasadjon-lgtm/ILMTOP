import { useEffect } from "react";
import { Link, NavLink } from "react-router-dom";
import { usePreferences } from "../i18n/preferences.jsx";
import { useAuth } from "../lib/auth.jsx";
import { useFavorites } from "../lib/favorites.jsx";
import Icon from "./Icon.jsx";

// Атрибуты <body>, на которые опираются стили (отступ под мобильное меню, тёмная шапка кабинета).
export function useBodyAttributes({ page, className }) {
  useEffect(() => {
    const body = document.body;
    if (page) body.dataset.page = page;
    else delete body.dataset.page;
    body.className = className || "";
    return () => {
      delete body.dataset.page;
      body.className = "";
    };
  }, [page, className]);
}

function Brand({ label = "ILM — главная" }) {
  const { t } = usePreferences();
  return (
    <Link className="brand" to="/" aria-label={t(label)}>
      <span className="brand-mark"><Icon name="auto_stories" /></span><span>ILM</span>
    </Link>
  );
}

const navItems = [
  ["catalog", "/catalog", "Каталог"],
  ["categories", "/categories", "Категории"],
  ["map", "/map", "Карта"],
  ["offers", "/offers", "Акции"]
];

function DesktopNav({ current }) {
  const { t } = usePreferences();
  return (
    <nav className="desktop-nav" aria-label={t("Главная навигация")}>
      {navItems.map(([id, href, title]) => (
        <Link key={id} className={`nav-link${current === id ? " current" : ""}`} to={href}>{t(title)}</Link>
      ))}
      <Link className="nav-link" to="/#business">{t("Для центров")}</Link>
    </nav>
  );
}

function FavoritesButton() {
  const { t } = usePreferences();
  const { favorites } = useFavorites();
  return (
    <Link className="icon-button" to="/favorites" aria-label={t("Избранное")}>
      <Icon name="favorite" /><span className="counter">{favorites.size}</span>
    </Link>
  );
}

// Шапка главной: язык, вход и выход прямо в шапке.
export function HomeHeader() {
  const { t, settings, toggleLanguage } = usePreferences();
  const { user, openLogin, logout } = useAuth();
  return (
    <header className="header">
      <div className="header-inner container">
        <Brand label="На главную" />
        <DesktopNav />
        <div className="header-actions">
          <button className="city-button" type="button"><Icon name="location_on" /><span>{t("Душанбе")}</span><Icon name="keyboard_arrow_down" className="chevron" /></button>
          <FavoritesButton />
          <button className="language-button" type="button" onClick={toggleLanguage}>
            {settings.language === "tg" ? <>TJ <span className="muted">/ RU</span></> : <>RU <span className="muted">/ TJ</span></>}
          </button>
          <Link className="profile-button" to="/profile" aria-label={t("Профиль")}><Icon name="person" /></Link>
          <button
            className="login-button"
            type="button"
            title={user ? `${t("Выйти")} (${user.fullName})` : t("Войти")}
            onClick={() => (user ? logout().catch(error => alert(error.message)) : openLogin())}
          >{t(user ? "Выйти" : "Войти")}</button>
          <button className="menu-button" type="button" aria-label={t("Меню")}><Icon name="menu" /></button>
        </div>
      </div>
    </header>
  );
}

// Шапка остальных страниц сайта.
export function PageHeader({ current }) {
  const { t } = usePreferences();
  return (
    <header id="site-header">
      <div className="header">
        <div className="header-inner container">
          <Brand />
          <DesktopNav current={current} />
          <div className="header-actions">
            <span className="city-button"><Icon name="location_on" /><span>{t("Душанбе")}</span></span>
            <FavoritesButton />
            <Link className="login-button page-login" to="/profile">{t("Профиль")}</Link>
          </div>
        </div>
      </div>
    </header>
  );
}

export function Footer({ variant = "page" }) {
  const { t } = usePreferences();
  const links = (
    <div className="footer-links">
      <Link to="/#how">{t("О проекте")}</Link><Link to="/#business">{t("Контакты")}</Link><Link to="/#business">{t("Для центров")}</Link>
    </div>
  );
  if (variant === "home") {
    return (
      <footer className="footer">
        <div className="container footer-inner">
          <Brand label="ILM" />
          <p>{t("© 2026 ILM. Образование рядом.")}</p>
          {links}
        </div>
      </footer>
    );
  }
  return (
    <footer id="site-footer">
      <div className="footer page-footer">
        <div className="footer-inner container">
          <Brand label="ILM" />
          <p>{t("© 2026 ILM. Учёба начинается здесь.")}</p>
          {links}
        </div>
      </div>
    </footer>
  );
}

const bottomItems = [
  ["home", "/", "home", "Главная"],
  ["catalog", "/catalog", "grid_view", "Каталог"],
  ["map", "/map", "map", "Карта"],
  ["favorites", "/favorites", "favorite", "Избранное"],
  ["profile", "/profile", "person", "Профиль"]
];

export function BottomNav({ current, variant = "page" }) {
  const { t } = usePreferences();
  return (
    <nav className={variant === "home" ? "bottom-nav" : "site-bottom-nav"} id={variant === "home" ? undefined : "site-bottom-nav"} aria-label={t("Мобильная навигация")}>
      {bottomItems.map(([id, href, icon, title]) => (
        <NavLink key={id} to={href} end className={() => (current === id ? "active" : "")}>
          <Icon name={icon} /><span>{t(title)}</span>
        </NavLink>
      ))}
    </nav>
  );
}

// Обёртка обычной страницы сайта (каталог, центр, карта…).
export function PageLayout({ page, current = page, children }) {
  useBodyAttributes({ page });
  return (
    <>
      <PageHeader current={current} />
      <main id="page-content" className="page-main container">{children}</main>
      <Footer />
      <BottomNav current={current} />
    </>
  );
}

// Шапка личного кабинета и панели контроля.
export function DashboardLayout({ className, links, children, contentId }) {
  const { t } = usePreferences();
  const { logout } = useAuth();
  useBodyAttributes({ className });
  async function onLogout() {
    try {
      await logout();
    } catch (error) {
      console.error(error);
    }
    window.location.assign("/");
  }
  return (
    <>
      <header className="header">
        <div className="header-inner container dashboard-header-inner">
          <Brand />
          <nav className="dashboard-nav">
            {links.map(([href, title]) => <Link key={href} to={href}>{t(title)}</Link>)}
          </nav>
          <button className="login-button" type="button" onClick={onLogout}>{t("Выйти")}</button>
        </div>
      </header>
      <main id={contentId} className="dashboard-main container" aria-live="polite">{children}</main>
    </>
  );
}

export function PageHeading({ kicker, title, description }) {
  const { t } = usePreferences();
  return (
    <div className="page-heading">
      <span className="section-kicker">{t(kicker)}</span>
      <h1>{t(title)}</h1>
      <p>{t(description)}</p>
    </div>
  );
}
