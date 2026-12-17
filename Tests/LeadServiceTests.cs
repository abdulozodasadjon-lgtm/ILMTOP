using ILMTOP.Application.DTOs;
using ILMTOP.Application.Services;
using ILMTOP.Tests.Fakes;

namespace ILMTOP.Tests;

public class LeadServiceTests
{
    private static LeadRequest ValidRequest(string centerId = "smart-kids") =>
        new(centerId, "Английский", "Мадина", 8, "90 000 00 01", null);

    [Fact]
    public async Task CreateAsync_NormalizesPhoneAndIssuesPromoCode()
    {
        var leads = new InMemoryLeadRepository();
        var service = new LeadService(leads, new FakeCatalogRepository("smart-kids"));

        var response = await service.CreateAsync(ValidRequest());

        var lead = Assert.Single(leads.Leads);
        Assert.Equal("+992900000001", lead.Phone);
        Assert.Equal(lead.PromoCode, response.PromoCode);
        Assert.StartsWith("EDU-", response.PromoCode);
    }

    [Fact]
    public async Task CreateAsync_RetriesWhenPromoCodeIsTaken()
    {
        var attempts = 0;
        var leads = new InMemoryLeadRepository { PromoCodeTaken = _ => ++attempts < 3 };
        var service = new LeadService(leads, new FakeCatalogRepository("smart-kids"));

        await service.CreateAsync(ValidRequest());

        Assert.Equal(3, attempts);
        Assert.Single(leads.Leads);
    }

    [Fact]
    public async Task CreateAsync_FailsGracefullyWhenNoFreePromoCode()
    {
        var leads = new InMemoryLeadRepository { PromoCodeTaken = _ => true };
        var service = new LeadService(leads, new FakeCatalogRepository("smart-kids"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(ValidRequest()));
        Assert.Empty(leads.Leads);
    }

    [Fact]
    public async Task CreateAsync_RejectsUnknownCenter()
    {
        var service = new LeadService(new InMemoryLeadRepository(), new FakeCatalogRepository("smart-kids"));

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(ValidRequest("missing")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(19)]
    public async Task CreateAsync_RejectsAgeOutsideRange(int age)
    {
        var service = new LeadService(new InMemoryLeadRepository(), new FakeCatalogRepository("smart-kids"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(ValidRequest() with { ChildAge = age }));
    }
}
