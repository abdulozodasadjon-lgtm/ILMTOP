import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import "./styles.css";
import App from "./App.jsx";
import { PreferencesProvider } from "./i18n/preferences.jsx";
import { AuthProvider } from "./lib/auth.jsx";
import { FavoritesProvider } from "./lib/favorites.jsx";

createRoot(document.getElementById("root")).render(
  <StrictMode>
    <BrowserRouter>
      <PreferencesProvider>
        <FavoritesProvider>
          <AuthProvider>
            <App />
          </AuthProvider>
        </FavoritesProvider>
      </PreferencesProvider>
    </BrowserRouter>
  </StrictMode>
);
