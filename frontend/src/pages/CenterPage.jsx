import { useCallback, useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { CenterImage, FavoriteButton, Rating } from "../components/CenterCard.jsx";
import Icon from "../components/Icon.jsx";
import { PageHeading, PageLayout } from "../components/Layout.jsx";
import { LoadError, Loading } from "../components/States.jsx";
import { useDocumentTitle, useT } from "../i18n/preferences.jsx";
import { api, ApiError } from "../lib/api.js";
import { useAuth } from "../lib/auth.jsx";
import { centerUrl, whatsappLink } from "../lib/format.js";
import { useAsync } from "../lib/useAsync.js";

export function ReviewStars({ rating }) {
  const t = useT();
  return (
    <span className="review-stars" aria-label={t(`Оценка ${rating} из 5`)}>
      {"★".repeat(rating)}<span>{"★".repeat(5 - rating)}</span>
    </span>
  );
}

function Feedback({ feedback }) {
  const t = useT();
  return (
    <p className={`form-feedback${feedback?.type ? ` ${feedback.type}-feedback` : ""}`} role="status" aria-live="polite">
      {feedback ? <>{t(feedback.text)}{feedback.link}</> : null}
    </p>
  );
}

function ReviewForm({ centerId, mine, onSaved }) {
  const t = useT();
  const [rating, setRating] = useState(mine?.rating || 5);
  const [text, setText] = useState(mine?.text || "");
  const [feedback, setFeedback] = useState(null);

  async function submit(event) {
    event.preventDefault();
    try {
      const saved = await api(`/api/centers/${encodeURIComponent(centerId)}/reviews/mine`, { method: "PUT", body: { rating: Number(rating), text } });
      onSaved(saved);
    } catch (error) {
      setFeedback({ type: "error", text: error.message });
    }
  }

  async function remove() {
    try {
      await api(`/api/centers/${encodeURIComponent(centerId)}/reviews/mine`, { method: "DELETE" });
      onSaved(null);
    } catch (error) {
      setFeedback({ type: "error", text: error.message });
    }
  }

  return (
    <form className="review-form" onSubmit={submit}>
      <label>{t("Ваша оценка")}
        <select value={rating} onChange={event => setRating(event.target.value)} required>
          {[5, 4, 3, 2, 1].map(value => <option key={value} value={value}>{"★".repeat(value)} {value}</option>)}
        </select>
      </label>
      <label>{t("Отзыв")} <small>{t("(необязательно)")}</small>
        <textarea value={text} onChange={event => setText(event.target.value)} rows={3} maxLength={1000} placeholder={t("Что понравилось, что можно улучшить")} />
      </label>
      <div className="card-actions">
        <button className="submit-button" type="submit">{t(mine ? "Обновить отзыв" : "Оставить отзыв")}</button>
        {mine && <button className="secondary-card-button" type="button" onClick={remove}>{t("Удалить отзыв")}</button>}
      </div>
      <Feedback feedback={feedback} />
    </form>
  );
}

function Reviews({ centerId, version, onRatingChange }) {
  const t = useT();
  const reviews = useAsync(() => api(`/api/centers/${encodeURIComponent(centerId)}/reviews`), [centerId, version]);
  const mine = reviews.data?.items.find(item => item.mine);

  function onSaved(saved) {
    if (saved) onRatingChange({ rating: saved.centerRating, reviews: saved.centerReviews });
    reviews.reload();
  }

  return (
    <section className="detail-reviews" id="reviews">
      <div className="detail-reviews-head"><div><span className="section-kicker">{t("ОТЗЫВЫ")}</span><h2>{t("Что говорят родители")}</h2></div></div>
      <div>{reviews.data?.canReview && <ReviewForm key={mine?.id || "new"} centerId={centerId} mine={mine} onSaved={onSaved} />}</div>
      <div>
        {reviews.loading && !reviews.data ? <p className="loading-state">{t("Загружаем отзывы…")}</p>
          : reviews.error ? <p className="error-state">{t(reviews.error.message)}</p>
            : reviews.data.items.length ? reviews.data.items.map((item, index) => (
              <article key={item.id || index} className="review-card">
                <div className="review-card-head">
                  <strong>{item.author}</strong><ReviewStars rating={item.rating} />
                  <small>{new Date(item.createdAt).toLocaleDateString()}</small>
                </div>
                {item.text && <p>{item.text}</p>}
              </article>
            )) : <p className="dashboard-empty">{t("Отзывов пока нет. Их могут оставить родители, которые записывались в этот центр.")}</p>}
      </div>
    </section>
  );
}

const emptyBooking = { parentName: "", phone: "", childAge: "", comment: "" };

function BookingForm({ center, onBooked }) {
  const t = useT();
  const { refresh, openLogin } = useAuth();
  const [form, setForm] = useState(emptyBooking);
  const [feedback, setFeedback] = useState(null);
  const [busy, setBusy] = useState(false);

  // Контакты родителя подставляются сами: из аккаунта родителя или из связанного аккаунта ученика.
  const contacts = useCallback(async () => {
    try {
      const account = await refresh();
      if (account?.role === "Parent") return { parentName: account.fullName || "", phone: account.phone || "" };
      if (account?.role === "Student") {
        const status = await api("/api/student/parent-link-status");
        if (status.linked) return { parentName: status.parentName || "", phone: status.parentPhone || "" };
      }
    } catch (error) {
      console.error("Не удалось заполнить контакты заявки", error);
    }
    return {};
  }, [refresh]);

  useEffect(() => {
    let cancelled = false;
    contacts().then(values => { if (!cancelled) setForm(current => ({ ...current, ...values })); });
    return () => { cancelled = true; };
  }, [contacts]);

  const field = name => ({ value: form[name], onChange: event => setForm(current => ({ ...current, [name]: event.target.value })) });

  async function submit(event) {
    event.preventDefault();
    setBusy(true);
    setFeedback({ text: "Отправляем заявку…" });
    try {
      const account = await refresh();
      if (!account) {
        setFeedback(null);
        openLogin({ returnTo: centerUrl(center.id, "#booking") });
        return;
      }
      if (account.role !== "Parent" && account.role !== "Student") {
        setFeedback({ type: "error", text: "Записаться могут родители и ученики, связанные с родителем." });
        return;
      }
      if (account.role === "Student") {
        const status = await api("/api/student/parent-link-status");
        if (!status.linked) {
          setFeedback({ type: "error", text: "Сначала свяжите аккаунт с родителем.", link: <> <Link to="/dashboard">{t("Открыть кабинет")}</Link></> });
          return;
        }
      }
      const result = await api("/api/leads", {
        method: "POST",
        body: {
          centerId: center.id,
          course: center.category || "Пробное занятие",
          parentName: form.parentName,
          childAge: Number(form.childAge),
          phone: form.phone,
          comment: form.comment
        }
      });
      setForm({ ...emptyBooking, ...(await contacts()) });
      setFeedback({ type: "success", text: `${t("Заявка отправлена! Ваш промокод:")} ${result.promoCode}` });
      onBooked();
    } catch (error) {
      setFeedback({ type: "error", text: `${t("Не удалось отправить заявку:")} ${error.message}` });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form className="booking-form" onSubmit={submit}>
      <label>{t("Ваше имя")}<input {...field("parentName")} autoComplete="name" required maxLength={120} placeholder={t("Как к вам обращаться")} /></label>
      <div className="booking-row">
        <label>{t("Телефон")}<input {...field("phone")} type="tel" autoComplete="tel" required maxLength={30} placeholder="+992 90 000 00 00" /></label>
        <label>{t("Возраст ребёнка")}<input {...field("childAge")} type="number" min={1} max={18} required placeholder={t("Лет")} /></label>
      </div>
      <label>{t("Комментарий")} <small>{t("(необязательно)")}</small><textarea {...field("comment")} rows={3} maxLength={500} placeholder={t("Удобное время или вопрос")} /></label>
      <button className="submit-button" type="submit" disabled={busy}>{t("Отправить заявку")} <Icon name="arrow_forward" /></button>
      <Feedback feedback={feedback} />
    </form>
  );
}

export default function CenterPage() {
  const t = useT();
  const { id } = useParams();
  const [reviewsVersion, setReviewsVersion] = useState(0);
  const centerState = useAsync(async () => {
    try {
      return await api(`/api/centers/${encodeURIComponent(id)}`);
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) return null;
      throw error;
    }
  }, [id]);
  const center = centerState.data;
  useDocumentTitle(center ? `${center.name} — ILM` : "Учебный центр — ILM");

  let content;
  if (centerState.loading && center === undefined) content = <Loading />;
  else if (centerState.error) content = <LoadError error={centerState.error} />;
  else if (!center) {
    content = <>
      <PageHeading kicker="ЦЕНТР НЕ НАЙДЕН" title="Не удалось открыть страницу" description="Проверьте ссылку или выберите центр из каталога." />
      <Link className="filter-button inline-button" to="/catalog">{t("Открыть каталог")}</Link>
    </>;
  } else {
    const address = [center.district, center.landmark].filter(Boolean).map(t).join(", ");
    content = <>
      <Link className="back-link" to="/catalog"><Icon name="arrow_back" /> {t("Вернуться в каталог")}</Link>
      <section className="center-detail">
        <CenterImage center={center} className="detail-cover" lazy={false} />
        <div className="detail-main">
          <div className="detail-title-row">
            <div><span className="section-kicker">{t(center.category || "ЗАНЯТИЯ В ДУШАНБЕ")}</span><h1>{center.name}</h1></div>
            <FavoriteButton id={String(center.id)} className="favorite-button detail-favorite" />
          </div>
          <div className="detail-facts">
            <span><Icon name="star" /><Rating center={center} /></span>
            <span><Icon name="location_on" />{address || t("Душанбе")}</span>
            {center.age && <span><Icon name="child_care" />{t(`Возраст: ${center.age}`)}</span>}
            <span><Icon name="payments" />{t(`от ${center.minPrice} с.`)}</span>
          </div>
          <div className="detail-tags">
            {center.verified && <span className="detail-tag"><Icon name="verified" /> {t("Проверенный центр")}</span>}
            {center.freeTrial && <span className="detail-tag"><Icon name="volunteer_activism" /> {t("Пробное занятие бесплатно")}</span>}
            {center.discount ? <span className="detail-tag"><Icon name="sell" /> {t("Скидка")} {center.discount}%</span> : null}
          </div>
          <p className="detail-description">
            {center.description || t(`Занятия по направлению «${center.category || "обучение"}» для детей в Душанбе. Оставьте заявку, чтобы узнать расписание и подробности.`)}
          </p>
          {center.phone && (
            <div className="detail-contacts">
              <a className="secondary-card-button" href={`tel:${center.phone}`}><Icon name="call" /> {center.phone}</a>
              <a className="messenger-button whatsapp" href={whatsappLink(center.phone, `Здравствуйте! Пишу с ILM по поводу занятий в «${center.name}».`)} target="_blank" rel="noopener noreferrer"><Icon name="chat" /> WhatsApp</a>
            </div>
          )}
        </div>
      </section>
      <section className="detail-booking" id="booking">
        <div>
          <span className="section-kicker">{t("ПЕРВОЕ ЗАНЯТИЕ")}</span>
          <h2>{t("Запишитесь на пробный урок")}</h2>
          <p>{t("Оставьте контакты — центр свяжется с вами и поможет выбрать удобное время.")}</p>
        </div>
        <BookingForm center={center} onBooked={() => setReviewsVersion(value => value + 1)} />
      </section>
      <Reviews
        centerId={center.id}
        version={reviewsVersion}
        onRatingChange={values => centerState.setData(current => ({ ...current, ...values }))}
      />
    </>;
  }

  return <PageLayout page="center" current="catalog">{content}</PageLayout>;
}
