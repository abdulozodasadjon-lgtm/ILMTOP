import { categories, dictionary } from "./dictionary.js";

// Перевод строки на таджикский. Правила те же, что были в preferences.js:
// точное совпадение по словарю, затем шаблоны для строк с числами.
export function translateTo(language, value) {
  if (language !== "tg" || value == null) return value;
  value = String(value);
  const translate = text => translateTo(language, text);
  if (dictionary[value]) return dictionary[value];
  if (categories[value]) return categories[value];
  let match = value.match(/^(\d+) центр(?:а|ов)?$/);
  if (match) return `${match[1]} марказ`;
  match = value.match(/^\((\d+) отзыв(?:а|ов)?\)$/);
  if (match) return `(${match[1]} назар)`;
  match = value.match(/^от (.+) с\.$/);
  if (match) return `аз ${match[1]} с.`;
  match = value.match(/^−(\d+)%$/);
  if (match) return `−${match[1]}%`;
  match = value.match(/^Возраст: (.+)$/);
  if (match) return `Синну сол: ${match[1].replace(/(\d+)[–-](\d+)/, "$1–$2")}`;
  match = value.match(/^(\d+)–(\d+) лет$/);
  if (match) return `${match[1]}–${match[2]} сола`;
  match = value.match(/^\+(\d+) заявки$/);
  if (match) return `+${match[1]} дархост`;
  match = value.match(/^(.+) · на проверке$/);
  if (match) return `${match[1]} · дар санҷиш`;
  match = value.match(/^Занятия по направлению «(.+)» для детей в Душанбе\. Оставьте заявку, чтобы узнать расписание и подробности\.$/);
  if (match) return `Машғулият аз рӯи самти «${translate(match[1])}» барои кӯдакон дар Душанбе. Барои донистани ҷадвал ва тафсилот дархост гузоред.`;
  match = value.match(/^Подробнее о (.+)$/);
  if (match) return `Муфассал дар бораи ${match[1]}`;
  match = value.match(/^(.+) · (\d+)[–-](\d+) лет$/);
  if (match) return `${translate(match[1])} · ${match[2]}–${match[3]} сола`;
  match = value.match(/^(.+) · (\d+)[–-](\d+)$/);
  if (match) return `${translate(match[1])} · ${match[2]}–${match[3]}`;
  match = value.match(/^Возраст: (\d+) (?:год|года|лет)$/);
  if (match) return `Синну сол: ${match[1]}`;
  match = value.match(/^(?:(Мужской|Женский))?(?: · )?(?:(\d+) (?:год|года|лет))?$/);
  if (match && (match[1] || match[2])) return [match[1] ? translate(match[1]) : "", match[2] ? `${match[2]} сола` : ""].filter(Boolean).join(" · ");
  match = value.match(/^(\+\d+) · (?:(Мужской|Женский))?(?: · )?(?:(\d+) (?:год|года|лет))?$/);
  if (match && (match[2] || match[3])) return [match[1], match[2] ? translate(match[2]) : "", match[3] ? `${match[3]} сола` : ""].filter(Boolean).join(" · ");
  match = value.match(/^Всего: (\d+)$/);
  if (match) return `Ҳамагӣ: ${match[1]}`;
  match = value.match(/^(.+) · ребёнок (\d+) лет$/);
  if (match) return `${match[1]} · кӯдак ${match[2]} сола`;
  match = value.match(/^ILM · (.+)$/);
  if (match) return `ILM · ${translate(match[1])}`;
  match = value.match(/^Страница (\d+) из (\d+) · всего (\d+)$/);
  if (match) return `Саҳифаи ${match[1]} аз ${match[2]} · ҳамагӣ ${match[3]}`;
  match = value.match(/^Оценка (\d) из 5$/);
  if (match) return `Баҳо ${match[1]} аз 5`;
  return value;
}
