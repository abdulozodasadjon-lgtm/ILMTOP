using Microsoft.AspNetCore.Http;

namespace ILMTOP.WebAPI;

// Адреса страниц до перехода на React. Ссылки на них могли остаться в закладках и сообщениях.
public static class LegacyPages
{
    private static readonly Dictionary<string, string> Pages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["/index.html"] = "/",
        ["/catalog.html"] = "/catalog",
        ["/categories.html"] = "/categories",
        ["/offers.html"] = "/offers",
        ["/favorites.html"] = "/favorites",
        ["/profile.html"] = "/profile",
        ["/map.html"] = "/map",
        ["/dashboard.html"] = "/dashboard",
        ["/control.html"] = "/control"
    };

    // newPath — новый адрес вместе с параметрами запроса (у центра id переезжает в путь).
    public static bool TryGetNewPath(string path, IQueryCollection query, out string newPath)
    {
        if (path.Equals("/center.html", StringComparison.OrdinalIgnoreCase))
        {
            var id = query["id"].ToString();
            newPath = string.IsNullOrWhiteSpace(id) ? "/catalog" : $"/center/{Uri.EscapeDataString(id)}";
            return true;
        }
        if (!Pages.TryGetValue(path, out var page))
        {
            newPath = "";
            return false;
        }
        newPath = page + QueryString.Create(query.SelectMany(pair => pair.Value.Select(value => KeyValuePair.Create(pair.Key, value))));
        return true;
    }
}
