import { useState } from "react";
import { Link } from "react-router-dom";
import { useT } from "../i18n/preferences.jsx";
import { useBookingGuard } from "../lib/auth.jsx";
import { useFavorites } from "../lib/favorites.jsx";
import { centerUrl, pluralReviews } from "../lib/format.js";
import Icon from "./Icon.jsx";

export function Rating({ center }) {
  const t = useT();
  const count = Number(center.reviews) || 0;
  return count
    ? <><strong>{Number(center.rating).toFixed(1)}</strong><span>{t(`(${count} ${pluralReviews(count)})`)}</span></>
    : <span>{t("Пока нет отзывов")}</span>;
}

// Картинка центра; если не загрузилась — показываем заглушку со значком.
export function CenterImage({ center, as: Tag = "div", className = "card-image", children, lazy = true, ...rest }) {
  const t = useT();
  const [failed, setFailed] = useState(false);
  const unavailable = !center.image || failed;
  return (
    <Tag className={`${className}${unavailable ? " image-unavailable" : ""}`} {...rest}>
      {center.image && !failed && <img src={center.image} alt={center.name} loading={lazy ? "lazy" : undefined} onError={() => setFailed(true)} />}
      <span className="image-fallback" role="img" aria-label={t("Фото центра недоступно")}><Icon name="school" /></span>
      {children}
    </Tag>
  );
}

function FavoriteButton({ id, className = "favorite-button" }) {
  const t = useT();
  const { has, toggle } = useFavorites();
  const saved = has(id);
  return (
    <button
      type="button"
      className={`${className}${saved ? " active" : ""}`}
      aria-label={t(saved ? "Убрать из избранного" : "Добавить в избранное")}
      onClick={event => { event.preventDefault(); event.stopPropagation(); toggle(id); }}
    >
      <Icon name="favorite" />
    </button>
  );
}

export { FavoriteButton };

function Badges({ center, as: Tag = "span" }) {
  const t = useT();
  return (
    <Tag className="badges">
      {center.freeTrial && <span className="badge">{t("Пробный урок 0 с.")}</span>}
      {center.discount ? <span className="badge white">−{center.discount}%</span> : null}
    </Tag>
  );
}

function CardBody({ center, actions }) {
  const t = useT();
  const address = [center.district, center.landmark].filter(Boolean).map(t).join(", ");
  return (
    <div className="card-body">
      <div className="card-title-row">
        <h3>{center.name}</h3>
        {center.verified && <span className="verified" title={t("Проверенный центр")}><Icon name="verified" /></span>}
      </div>
      <div className="rating"><Icon name="star" /><Rating center={center} /></div>
      <p className="address"><Icon name="location_on" />{address || t("Душанбе")}</p>
      <div className="course-line">
        <span>{t(center.category)}{center.age ? ` · ${t(center.age)}` : ""}</span>
        <strong>{t(`от ${center.minPrice} с.`)}</strong>
      </div>
      <div className="card-actions">{actions}</div>
    </div>
  );
}

// Карточка центра на страницах сайта: «Записаться» сначала проверяет вход.
export default function CenterCard({ center }) {
  const t = useT();
  const goToBooking = useBookingGuard();
  const id = String(center.id);
  return (
    <article className="center-card">
      <CenterImage center={center} as={Link} to={centerUrl(id)} aria-label={t(`Подробнее о ${center.name}`)}>
        <Badges center={center} />
      </CenterImage>
      <FavoriteButton id={id} />
      <CardBody center={center} actions={<>
        <a className="primary-card-button" href={centerUrl(id, "#booking")} onClick={event => { event.preventDefault(); goToBooking(id); }}>{t("Записаться")}</a>
        <Link className="secondary-card-button" to={centerUrl(id)}>{t("Подробнее")}</Link>
      </>} />
    </article>
  );
}

// Карточка на главной: «Записаться» открывает окно заявки прямо на странице.
export function HomeCenterCard({ center, onLead, onOpen }) {
  const t = useT();
  const id = String(center.id);
  return (
    <article className="center-card">
      <CenterImage center={center}>
        <FavoriteButton id={id} />
        <Badges center={center} as="div" />
      </CenterImage>
      <CardBody center={center} actions={<>
        <button className="primary-card-button" type="button" onClick={() => onLead(id)}>{t("Записаться")}</button>
        <button className="secondary-card-button" type="button" onClick={() => onOpen(id)}>{t("Подробнее")}</button>
      </>} />
    </article>
  );
}

export function CentersGrid({ items, emptyMessage }) {
  const t = useT();
  if (!items.length) {
    return (
      <div className="empty-state">
        <Icon name="search_off" /><p>{t(emptyMessage)}</p>
        <Link className="empty-link" to="/catalog">{t("Перейти в каталог")}</Link>
      </div>
    );
  }
  return <div className="centers-grid">{items.map(center => <CenterCard key={center.id} center={center} />)}</div>;
}
