import { useEffect, useRef, useState } from "react";
import { useT } from "../i18n/preferences.jsx";
import { api } from "../lib/api.js";
import { formatPhone, whatsappLink } from "../lib/format.js";
import Icon from "./Icon.jsx";

const courses = ["Английский язык", "Программирование", "Футбол", "Рисование"];

// Окно «Запись на пробный урок» на главной. request = { center, contact } или null.
export default function LeadModal({ request, onClose }) {
  const t = useT();
  const nameInput = useRef(null);
  const [form, setForm] = useState({ course: courses[0], parentName: "", childAge: "", phone: "", comment: "" });
  const [promoCode, setPromoCode] = useState("");
  const [busy, setBusy] = useState(false);
  const [copyState, setCopyState] = useState("idle");
  const open = Boolean(request);
  const center = request?.center;

  useEffect(() => {
    if (!request) return undefined;
    setForm(current => ({ ...current, parentName: request.contact?.fullName || "", phone: request.contact?.phone || "" }));
    setPromoCode("");
    setCopyState("idle");
    const timer = setTimeout(() => nameInput.current?.focus(), 100);
    return () => clearTimeout(timer);
  }, [request]);

  const field = name => ({
    value: form[name],
    onChange: event => setForm(current => ({ ...current, [name]: name === "phone" ? formatPhone(event.target.value) : event.target.value }))
  });

  async function submit(event) {
    event.preventDefault();
    setBusy(true);
    try {
      const result = await api("/api/leads", {
        method: "POST",
        body: {
          centerId: center?.id || "",
          course: form.course,
          parentName: form.parentName,
          childAge: Number(form.childAge),
          phone: form.phone,
          comment: form.comment
        }
      });
      setPromoCode(result.promoCode);
    } catch (error) {
      alert(error.message || "Не удалось отправить заявку. Проверьте данные.");
    } finally {
      setBusy(false);
    }
  }

  async function copyCode() {
    try {
      await navigator.clipboard.writeText(promoCode);
      setCopyState("copied");
    } catch {
      setCopyState("failed");
    }
  }

  // Кнопка WhatsApp ведёт на реальный номер центра; если центр его не указал — кнопки нет.
  const whatsapp = promoCode && center?.phone
    ? whatsappLink(center.phone, `Здравствуйте! Я записался(ась) через ILM на пробный урок. Мой промокод: ${promoCode}`)
    : "";

  return (
    <div className={`modal-backdrop${open ? " open" : ""}`} aria-hidden={!open} onClick={event => { if (event.target === event.currentTarget) onClose(); }}>
      <div className="modal" role="dialog" aria-modal="true" aria-labelledby="lead-title">
        <button className="modal-close" type="button" onClick={onClose} aria-label={t("Закрыть")}><Icon name="close" /></button>
        {!promoCode ? (
          <div id="lead-form-view">
            <span className="modal-kicker">{t("Бесплатная запись")}</span>
            <h2 id="lead-title">{t("Запись на пробный урок")}</h2>
            <p className="modal-subtitle">{center ? center.name : t("Заявка на пробный урок")}</p>
            <form onSubmit={submit}>
              <label><span>{t("Направление")}</span>
                <select {...field("course")}>{courses.map(course => <option key={course} value={course}>{t(course)}</option>)}</select>
              </label>
              <div className="form-row">
                <label><span>{t("Имя родителя")}</span><input ref={nameInput} {...field("parentName")} required placeholder={t("Например, Мадина")} /></label>
                <label><span>{t("Возраст ребенка")}</span><input {...field("childAge")} required type="number" min={2} max={18} placeholder="8" /></label>
              </div>
              <label><span>{t("Номер телефона")}</span><input {...field("phone")} required inputMode="tel" placeholder="+992 (XX) XXX-XX-XX" /></label>
              <label><span>{t("Комментарий")} <small>{t("(необязательно)")}</small></span><textarea {...field("comment")} rows={3} placeholder={t("Желаемый день или время")} /></label>
              <button className="submit-button" type="submit" disabled={busy}>
                {busy ? t("Отправляем...") : <>{t("Получить промокод")} <Icon name="arrow_forward" /></>}
              </button>
            </form>
          </div>
        ) : (
          <div id="lead-success-view">
            <div className="success-icon"><Icon name="check" /></div>
            <span className="modal-kicker">{t("Заявка отправлена")}</span>
            <h2>{t("Ваш промокод готов")}</h2>
            <div className="promo-code">{promoCode}</div>
            <p>{t("Покажите этот код администратору центра при визите.")}</p>
            <button className="copy-button" type="button" onClick={copyCode}>
              {copyState === "copied" ? <><Icon name="check" /> {t("Скопировано")}</>
                : copyState === "failed" ? t("Скопируйте код вручную")
                  : <><Icon name="content_copy" /> {t("Скопировать код")}</>}
            </button>
            {whatsapp && (
              <a className="messenger-button whatsapp" href={whatsapp} target="_blank" rel="noopener noreferrer">
                <span>{t("Написать в WhatsApp")}</span><Icon name="arrow_forward" />
              </a>
            )}
          </div>
        )}
      </div>
    </div>
  );
}
