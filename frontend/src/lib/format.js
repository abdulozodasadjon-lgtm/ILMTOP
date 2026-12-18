function pluralForm(n, one, few, many) {
  const mod10 = n % 10, mod100 = n % 100;
  if (mod10 === 1 && mod100 !== 11) return one;
  if (mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14)) return few;
  return many;
}

export function pluralCenters(n) {
  const count = Number(n) || 0;
  return `${count} ${pluralForm(count, "центр", "центра", "центров")}`;
}

export function pluralReviews(count) {
  return pluralForm(count, "отзыв", "отзыва", "отзывов");
}

export function pluralYears(n) {
  return `${n} ${pluralForm(n, "год", "года", "лет")}`;
}

export const genderNames = { Male: "Мужской", Female: "Женский" };

export function todayIso() {
  const now = new Date();
  return new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
}

export function ageFrom(birthDate) {
  if (!birthDate) return null;
  const [year, month, day] = String(birthDate).split("-").map(Number);
  const now = new Date();
  let age = now.getFullYear() - year;
  if (now.getMonth() + 1 < month || (now.getMonth() + 1 === month && now.getDate() < day)) age--;
  return age;
}

// «Женский · 12 лет» для списков; пусто, если ничего не указано
export function personalDetailsText(account) {
  const parts = [];
  if (genderNames[account.gender]) parts.push(genderNames[account.gender]);
  const age = ageFrom(account.birthDate);
  if (age !== null) parts.push(pluralYears(age));
  return parts.join(" · ");
}

export function whatsappLink(phone, text) {
  const digits = String(phone || "").replace(/\D/g, "");
  return digits ? `https://wa.me/${digits}${text ? `?text=${encodeURIComponent(text)}` : ""}` : "";
}

// Маска «+992 (XX) XXX-XX-XX» для поля телефона
export function formatPhone(value) {
  let digits = String(value).replace(/\D/g, "").slice(-12);
  if (digits.length > 0 && !digits.startsWith("992"))
    digits = digits.length <= 9 ? `992${digits}` : digits.slice(-12);
  let formatted = "+992";
  if (digits.length > 3) formatted += ` (${digits.slice(3, 5)})`;
  if (digits.length > 5) formatted += ` ${digits.slice(5, 8)}`;
  if (digits.length > 8) formatted += `-${digits.slice(8, 10)}`;
  if (digits.length > 10) formatted += `-${digits.slice(10, 12)}`;
  return formatted;
}

export function sortCenters(items, order) {
  return [...items].sort((first, second) => {
    if (order === "price") return Number(first.minPrice || 0) - Number(second.minPrice || 0);
    if (order === "name") return String(first.name || "").localeCompare(String(second.name || ""), "ru");
    return Number(second.rating || 0) - Number(first.rating || 0);
  });
}

export function centerUrl(id, hash = "") {
  return `/center/${encodeURIComponent(id)}${hash}`;
}

// Безопасный адрес возврата после входа: только пути этого сайта.
export function safeReturnPath(value) {
  return value && value.startsWith("/") && !value.startsWith("//") ? value : null;
}
