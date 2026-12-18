import { createContext, useCallback, useContext, useMemo, useState } from "react";

const favoriteKey = "ilm-favorites";
const FavoritesContext = createContext(null);

function readFavorites() {
  try {
    const saved = JSON.parse(localStorage.getItem(favoriteKey) || "[]");
    return new Set(Array.isArray(saved) ? saved.map(String) : []);
  } catch (error) {
    console.error("Не удалось прочитать избранное", error);
    return new Set();
  }
}

export function FavoritesProvider({ children }) {
  const [favorites, setFavorites] = useState(readFavorites);

  const toggle = useCallback(id => {
    setFavorites(current => {
      const next = new Set(current);
      const key = String(id);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      try {
        localStorage.setItem(favoriteKey, JSON.stringify([...next]));
      } catch (error) {
        console.error("Не удалось сохранить избранное", error);
      }
      return next;
    });
  }, []);

  const value = useMemo(() => ({ favorites, toggle, has: id => favorites.has(String(id)) }), [favorites, toggle]);
  return <FavoritesContext.Provider value={value}>{children}</FavoritesContext.Provider>;
}

export function useFavorites() {
  return useContext(FavoritesContext);
}
