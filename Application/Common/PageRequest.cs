namespace ILMTOP.Application.Common;

/// <summary>Параметры страницы для админских списков. Без параметров возвращается первая страница из 50 записей.</summary>
public sealed record PageRequest(int Page = 1, int PageSize = PageRequest.DefaultPageSize)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    public static PageRequest From(int? page, int? pageSize) => new(
        Math.Max(1, page ?? 1),
        Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));

    public int Skip => (Page - 1) * PageSize;
}

/// <summary>Страница данных: тело ответа остаётся массивом, общее число записей уходит в заголовок X-Total-Count.</summary>
public sealed record PagedValue(object Items, int TotalCount);
