using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Services;

public sealed class LeadService(ILeadRepository repository, ICatalogRepository catalog)
{
    public async Task<LeadResponse> CreateAsync(
        LeadRequest? request,
        Guid? parentId = null,
        CancellationToken cancellationToken = default)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.CenterId) ||
            string.IsNullOrWhiteSpace(request.ParentName) ||
            string.IsNullOrWhiteSpace(request.Phone) ||
            request.ChildAge is < 2 or > 18 ||
            request.ParentName.Trim().Length > 120 ||
            request.Comment?.Length > 1000)
        {
            throw new ArgumentException("Проверьте указанные данные");
        }

        if (!await catalog.CenterExistsAsync(request.CenterId, cancellationToken))
            throw new ArgumentException("Учебный центр не найден");

        var phoneDigits = new string(request.Phone.Where(char.IsDigit).ToArray());
        if (phoneDigits.Length == 9)
            phoneDigits = "992" + phoneDigits;
        if (!phoneDigits.StartsWith("992", StringComparison.Ordinal) || phoneDigits.Length != 12)
            throw new ArgumentException("Введите номер в формате +992XXXXXXXXX");

        var lead = new Lead
        {
            CenterId = request.CenterId.Trim(),
            ParentId = parentId,
            Course = request.Course?.Trim() ?? string.Empty,
            ParentName = request.ParentName.Trim(),
            ChildAge = request.ChildAge,
            Phone = "+" + phoneDigits,
            Comment = request.Comment,
            PromoCode = await GenerateUniquePromoCodeAsync(cancellationToken)
        };

        var saved = await repository.AddAsync(lead, cancellationToken);
        return new LeadResponse(saved.Id, saved.PromoCode, saved.Status.ToString().ToUpperInvariant(), "Заявка успешно отправлена");
    }

    private async Task<string> GenerateUniquePromoCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = PromoCodeGenerator.Generate();
            if (!await repository.PromoCodeExistsAsync(code, cancellationToken))
                return code;
        }

        throw new InvalidOperationException("Не удалось создать промокод, попробуйте ещё раз");
    }
}
