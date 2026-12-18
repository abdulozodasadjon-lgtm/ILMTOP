import { useCallback, useEffect, useState } from "react";

// Загружает данные при открытии и при смене deps. reload() — загрузить заново.
export function useAsync(load, deps) {
  const [state, setState] = useState({ data: undefined, error: null, loading: true });
  const [version, setVersion] = useState(0);

  useEffect(() => {
    let cancelled = false;
    setState(current => ({ ...current, loading: true, error: null }));
    Promise.resolve()
      .then(load)
      .then(data => { if (!cancelled) setState({ data, error: null, loading: false }); })
      .catch(error => {
        console.error(error);
        if (!cancelled) setState({ data: undefined, error, loading: false });
      });
    return () => { cancelled = true; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...deps, version]);

  const reload = useCallback(() => setVersion(value => value + 1), []);
  return { ...state, reload, setData: data => setState(current => ({ ...current, data: typeof data === "function" ? data(current.data) : data })) };
}
