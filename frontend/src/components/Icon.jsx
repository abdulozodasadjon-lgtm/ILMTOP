export default function Icon({ name, className = "" }) {
  return <span className={`material-symbols-rounded${className ? ` ${className}` : ""}`} aria-hidden="true">{name}</span>;
}
