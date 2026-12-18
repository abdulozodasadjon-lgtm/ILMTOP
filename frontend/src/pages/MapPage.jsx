import { useEffect, useMemo, useRef, useState } from "react";
import { Link } from "react-router-dom";
import L from "leaflet";
import "leaflet/dist/leaflet.css";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { centerUrl } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";

function distanceKm(first, second) {
  const radians = value => value * Math.PI / 180;
  const latitudeDelta = radians(second.lat - first.lat);
  const longitudeDelta = radians(second.lng - first.lng);
  const rawValue = Math.sin(latitudeDelta / 2) ** 2 +
    Math.cos(radians(first.lat)) * Math.cos(radians(second.lat)) * Math.sin(longitudeDelta / 2) ** 2;
  const value = Math.min(1, Math.max(0, rawValue));
  return 6371 * 2 * Math.atan2(Math.sqrt(value), Math.sqrt(1 - value));
}

const geolocationErrors = {
  1: "Доступ к геолокации запрещён. Разрешите его в настройках браузера.",
  2: "Не удалось определить местоположение. Проверьте настройки устройства.",
  3: "Поиск местоположения занял слишком много времени. Попробуйте ещё раз."
};

// Карта Leaflet с подложкой OpenStreetMap; маркеры перерисовываются при смене выбора и местоположения.
function LeafletMap({ centers, selectedId, userLocation, onSelect, mapRef }) {
  const t = useT();
  const element = useRef(null);
  const markers = useRef(null);
  const userMarker = useRef(null);

  useEffect(() => {
    const map = L.map(element.current, { scrollWheelZoom: true, dragging: true, doubleClickZoom: true, zoomControl: true }).setView([38.56, 68.79], 12);
    L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
      maxZoom: 19,
      attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);
    markers.current = L.layerGroup().addTo(map);
    mapRef.current = map;
    const timer = setTimeout(() => map.invalidateSize(), 0);
    return () => {
      clearTimeout(timer);
      map.remove();
      mapRef.current = null;
    };
  }, [mapRef]);

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    markers.current.clearLayers();
    centers.forEach(center => {
      const id = String(center.id);
      const marker = L.circleMarker([center.lat, center.lng], {
        radius: id === selectedId ? 10 : 8,
        color: "#ffffff",
        weight: 3,
        fillColor: id === selectedId ? "#ee8d70" : "#2c7656",
        fillOpacity: 1
      });
      const tooltip = document.createElement("span");
      tooltip.textContent = center.name;
      marker.bindTooltip(tooltip);
      marker.on("click", () => onSelect(id));
      markers.current.addLayer(marker);
    });
    userMarker.current?.remove();
    userMarker.current = userLocation
      ? L.circleMarker([userLocation.lat, userLocation.lng], { radius: 9, color: "#ffffff", weight: 3, fillColor: "#3b82da", fillOpacity: 1 })
        .bindTooltip(t("Ваше местоположение")).addTo(map)
      : null;
  }, [centers, selectedId, userLocation, onSelect, mapRef, t]);

  return <div id="leaflet-map" ref={element} role="application" aria-label={t("Карта учебных центров Душанбе")} />;
}

function MapView({ centers }) {
  const t = useT();
  const mapRef = useRef(null);
  const [selectedId, setSelectedId] = useState(centers.length ? String(centers[0].id) : "");
  const [search, setSearch] = useState("");
  const [radius, setRadius] = useState(0);
  const [userLocation, setUserLocation] = useState(null);
  const [locating, setLocating] = useState(false);
  const [status, setStatus] = useState("Показываем все центры в Душанбе. Геолокация не включена.");

  const visible = useMemo(() => {
    const phrase = search.trim().toLocaleLowerCase();
    return centers.map(center => ({
      ...center,
      distanceKm: userLocation ? distanceKm(userLocation, { lat: center.lat, lng: center.lng }) : null
    })).filter(center => {
      const matchesSearch = !phrase || [center.name, center.category, center.district, center.landmark].some(value => {
        const text = String(value || "");
        return text.toLocaleLowerCase().includes(phrase) || t(text).toLocaleLowerCase().includes(phrase);
      });
      return matchesSearch && (!userLocation || !radius || center.distanceKm <= radius);
    }).sort((a, b) => (userLocation ? a.distanceKm - b.distanceKm : a.name.localeCompare(b.name)));
  }, [centers, search, radius, userLocation, t]);

  function locate() {
    if (!navigator.geolocation) {
      setStatus("Геолокация недоступна в этом браузере.");
      return;
    }
    setLocating(true);
    setStatus("Определяем ваше местоположение…");
    navigator.geolocation.getCurrentPosition(position => {
      const location = { lat: position.coords.latitude, lng: position.coords.longitude };
      setUserLocation(location);
      const map = mapRef.current;
      setStatus(map && !map.getBounds().contains([location.lat, location.lng])
        ? "Вы вне отображаемой карты Душанбе. Расстояния до центров рассчитаны здесь, в браузере."
        : "Местоположение используется только в этом браузере.");
      setLocating(false);
    }, error => {
      setStatus(geolocationErrors[error.code] || "Не удалось получить местоположение.");
      setLocating(false);
    }, { enableHighAccuracy: false, timeout: 12000, maximumAge: 60000 });
  }

  return <>
    <div className="map-toolbar">
      <label className="map-search"><Icon name="search" /><input type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder={t("Направление, центр или район")} /></label>
      <label className="map-radius-label">{t("Радиус")}
        <select value={radius} onChange={event => setRadius(Number(event.target.value))} disabled={!userLocation}>
          <option value="0">{t("Без ограничений")}</option>
          <option value="5">{t("До 5 км")}</option>
          <option value="10">{t("До 10 км")}</option>
          <option value="20">{t("До 20 км")}</option>
        </select>
      </label>
      <button className="filter-button" type="button" onClick={locate} disabled={locating}><Icon name="my_location" /> {t("Найти рядом")}</button>
    </div>
    <p className="map-status" role="status" aria-live="polite">{t(status)}</p>
    <div className="map-layout">
      <section className="local-map-panel" aria-label={t("Карта учебных центров")}>
        <div className="map-legend"><span><i className="legend-center" /> {t("Учебный центр")}</span><span><i className="legend-user" /> {t("Вы")}</span></div>
        <div id="map-canvas">
          <LeafletMap centers={centers} selectedId={selectedId} userLocation={userLocation} onSelect={setSelectedId} mapRef={mapRef} />
        </div>
        <p className="map-privacy"><Icon name="shield" /> {t("Колесо мыши — приблизить или отдалить; перетаскивание — переместить карту. Подложка — OpenStreetMap; геолокация обрабатывается в браузере и не отправляется в API.")}</p>
      </section>
      <aside className="map-results-panel">
        <div className="map-results-heading">
          <div><span className="section-kicker">{t("ВЫБИРАЙТЕ РЯДОМ")}</span><h2>{t("Учебные центры")}</h2></div>
          <span>{visible.length} {t("центров")}</span>
        </div>
        <div>
          {visible.length ? visible.map(center => (
            <article key={center.id} className={`map-result${String(center.id) === selectedId ? " selected" : ""}`}>
              <button className="map-result-select" type="button" onClick={() => setSelectedId(String(center.id))}>
                <span className="map-result-icon"><Icon name="school" /></span>
                <span className="map-result-copy">
                  <strong>{center.name}</strong><small>{t(center.category)} · {t(center.district)}</small>
                  {center.distanceKm !== null && <small className="map-distance"><Icon name="near_me" /> {center.distanceKm.toFixed(1)} км</small>}
                </span>
              </button>
              <Link to={centerUrl(center.id)}>{t("Подробнее")}</Link>
            </article>
          )) : (
            <div className="empty-state map-empty">
              <Icon name="location_off" />
              <p>{t(userLocation ? "Рядом пока нет центров в выбранном радиусе." : "Поиск не нашёл центры. Попробуйте другое название.")}</p>
            </div>
          )}
        </div>
      </aside>
    </div>
  </>;
}

export default function MapPage() {
  useDocumentTitle("Карта учебных центров — ILM");
  const { data, error, loading } = useAsync(() => api("/api/centers"), []);
  return (
    <PageLayout page="map">
      {loading ? <Loading /> : error ? <LoadError error={error} /> : <>
        <PageHeading kicker="КРУЖКИ РЯДОМ" title="Найдите занятия поблизости" description="Разрешите геолокацию, чтобы увидеть ближайшие учебные центры и расстояние до них." />
        <MapView centers={data} />
      </>}
    </PageLayout>
  );
}
