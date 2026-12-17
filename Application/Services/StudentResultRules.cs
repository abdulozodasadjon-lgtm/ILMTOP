using ILMTOP.Application.DTOs;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Services;

/// <summary>Единые правила для результатов учеников (раньше дублировались в двух файлах эндпоинтов).</summary>
public static class StudentResultRules
{
    public static string? Validate(StudentResultRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Trim().Length > 120)
            return "Укажите предмет длиной не более 120 символов";
        if (request.Score < 0 || request.MaxScore <= 0 || request.Score > request.MaxScore)
            return "Балл должен быть от 0 до максимального балла";
        if (request.ResultDate == default)
            return "Укажите дату результата";
        if (request.Period?.Length > 80 || request.Comment?.Length > 1000)
            return "Период или комментарий слишком длинные";
        return null;
    }

    public static void Apply(StudentResult result, StudentResultRequest request) =>
        result.Update(
            request.Subject.Trim(),
            request.Score,
            request.MaxScore,
            request.ResultDate,
            string.IsNullOrWhiteSpace(request.Period) ? null : request.Period.Trim(),
            string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim());

    public static object ToSummary(StudentResult result) => new
    {
        result.Id,
        result.StudentId,
        result.CenterId,
        result.Subject,
        result.Score,
        result.MaxScore,
        result.ResultDate,
        result.Period,
        result.Comment,
        result.CreatedAt
    };
}
