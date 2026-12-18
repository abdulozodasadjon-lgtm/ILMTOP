import { lazy, Suspense, useEffect } from "react";
import { Navigate, Route, Routes, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "./lib/auth.jsx";
import HomePage from "./pages/HomePage.jsx";
import CategoriesPage from "./pages/CategoriesPage.jsx";
import CatalogPage from "./pages/CatalogPage.jsx";
import OffersPage from "./pages/OffersPage.jsx";
import FavoritesPage from "./pages/FavoritesPage.jsx";
import CenterPage from "./pages/CenterPage.jsx";
import ProfilePage from "./pages/ProfilePage.jsx";
import NotFoundPage from "./pages/NotFoundPage.jsx";

// Карта (Leaflet), кабинет и панель контроля грузятся отдельно, только когда их открывают.
const MapPage = lazy(() => import("./pages/MapPage.jsx"));
const DashboardPage = lazy(() => import("./pages/dashboard/DashboardPage.jsx"));
const ControlPage = lazy(() => import("./pages/ControlPage.jsx"));

// Прокрутка как у обычного сайта: вверх при переходе, к якорю (#booking, #business) — если он есть.
function ScrollManager() {
  const { pathname, hash } = useLocation();
  useEffect(() => {
    if (!hash) {
      window.scrollTo(0, 0);
      return undefined;
    }
    // Содержимое часто догружается с сервера, поэтому ждём появления якоря.
    let attempts = 0;
    const timer = setInterval(() => {
      const target = document.getElementById(decodeURIComponent(hash.slice(1)));
      if (target || ++attempts > 20) {
        clearInterval(timer);
        target?.scrollIntoView({ behavior: "smooth", block: "start" });
      }
    }, 100);
    return () => clearInterval(timer);
  }, [pathname, hash]);
  return null;
}

// Ссылка вида /?login=1&return=/dashboard открывает окно входа.
function LoginFromQuery() {
  const location = useLocation();
  const navigate = useNavigate();
  const { openLogin } = useAuth();
  useEffect(() => {
    const params = new URLSearchParams(location.search);
    if (params.get("login") !== "1") return;
    openLogin({ returnTo: params.get("return") || undefined });
    params.delete("login");
    params.delete("return");
    const search = params.toString();
    navigate({ pathname: location.pathname, search: search ? `?${search}` : "", hash: location.hash }, { replace: true });
  }, [location, navigate, openLogin]);
  return null;
}

// Старые адреса (*.html) продолжают работать: ведут на новые.
function LegacyRedirect({ to }) {
  const { search, hash } = useLocation();
  if (to === "/center") {
    const id = new URLSearchParams(search).get("id");
    return <Navigate replace to={id ? `/center/${encodeURIComponent(id)}${hash}` : "/catalog"} />;
  }
  return <Navigate replace to={`${to}${search}${hash}`} />;
}

const legacyPages = ["catalog", "categories", "offers", "favorites", "center", "profile", "map", "dashboard", "control"];

export default function App() {
  return (
    <>
      <ScrollManager />
      <LoginFromQuery />
      <Suspense fallback={null}>
      <Routes>
        <Route path="/" element={<HomePage />} />
        <Route path="/index.html" element={<LegacyRedirect to="/" />} />
        <Route path="/categories" element={<CategoriesPage />} />
        <Route path="/catalog" element={<CatalogPage />} />
        <Route path="/offers" element={<OffersPage />} />
        <Route path="/favorites" element={<FavoritesPage />} />
        <Route path="/center/:id" element={<CenterPage />} />
        <Route path="/profile" element={<ProfilePage />} />
        <Route path="/map" element={<MapPage />} />
        <Route path="/dashboard" element={<DashboardPage />} />
        <Route path="/control" element={<ControlPage />} />
        {legacyPages.map(page => <Route key={page} path={`/${page}.html`} element={<LegacyRedirect to={`/${page}`} />} />)}
        <Route path="*" element={<NotFoundPage />} />
      </Routes>
      </Suspense>
    </>
  );
}
