using System.Net;
using System.Net.Http.Json;

namespace ILMTOP.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class ControlPanelTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Only_Admins_Can_Open_Control_Panel()
    {
        await api.NewClient().GetJsonAsync("/api/admin/control/overview", HttpStatusCode.Unauthorized);
        foreach (var role in new[] { "Parent", "Partner", "Teacher", "Student" })
        {
            var (client, _, _) = await api.RegisterAsync(role);
            var response = await client.GetAsync("/api/admin/control/overview");
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            response = await client.PatchAsJsonAsync("/api/admin/control/centers/smart-kids/verified", new { verified = false });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task Overview_Counts_Fresh_Leads_And_Low_Reviews()
    {
        var admin = await api.LoginAsAdminAsync();
        var before = await admin.GetJsonAsync("/api/admin/control/overview");

        var (parent, _, _) = await api.RegisterAsync("Parent", "Панель Тест");
        await parent.PostJsonAsync("/api/leads",
            new { centerId = "aqua-stars", course = "Плавание", parentName = "x", childAge = 7, phone = "x", comment = "" }, HttpStatusCode.OK);
        await (await parent.PutAsJsonAsync("/api/centers/aqua-stars/reviews/mine", new { rating = 1, text = "Плохо" }))
            .JsonAsync(HttpStatusCode.Created);

        var after = await admin.GetJsonAsync("/api/admin/control/overview");
        Assert.Equal(before.GetProperty("leads").GetProperty("total").GetInt32() + 1, after.GetProperty("leads").GetProperty("total").GetInt32());
        Assert.Equal(before.GetProperty("leads").GetProperty("lastWeek").GetInt32() + 1, after.GetProperty("leads").GetProperty("lastWeek").GetInt32());
        Assert.Equal(before.GetProperty("reviews").GetProperty("low").GetInt32() + 1, after.GetProperty("reviews").GetProperty("low").GetInt32());
        Assert.Equal(before.GetProperty("users").GetProperty("byRole").GetProperty("Parent").GetInt32() + 1,
            after.GetProperty("users").GetProperty("byRole").GetProperty("Parent").GetInt32());

        var perDay = after.GetProperty("leads").GetProperty("perDay").EnumerateArray().ToArray();
        Assert.Equal(14, perDay.Length);
        Assert.True(perDay[^1].GetProperty("count").GetInt32() >= 1, "Сегодняшняя заявка должна попасть в последний день графика");

        var leads = await admin.GetJsonAsync("/api/admin/control/leads?status=New&search=" + Uri.EscapeDataString("Aqua"));
        Assert.Contains(leads.EnumerateArray(), lead => lead.Str("centerId") == "aqua-stars" && lead.Str("status") == "New");
        await admin.GetJsonAsync("/api/admin/control/leads?status=Unknown", HttpStatusCode.BadRequest);

        var lowReviews = await admin.GetJsonAsync("/api/admin/control/reviews?maxRating=2");
        Assert.Contains(lowReviews.EnumerateArray(), review => review.Str("authorName") == "Панель Тест" && review.Str("centerName") == "Aqua Stars");
        Assert.All(lowReviews.EnumerateArray(), review => Assert.True(review.GetProperty("rating").GetInt32() <= 2));
    }

    [Fact]
    public async Task Admin_Toggles_Verified_Badge()
    {
        var admin = await api.LoginAsAdminAsync();
        await admin.PatchJsonAsync("/api/admin/control/centers/art-house/verified", new { verified = true }, HttpStatusCode.OK);
        Assert.Equal("True", (await api.NewClient().GetJsonAsync("/api/centers/art-house")).Str("verified"));

        var unverified = await admin.GetJsonAsync("/api/admin/control/centers?verified=false&pageSize=200");
        Assert.DoesNotContain(unverified.EnumerateArray(), center => center.Str("id") == "art-house");

        await admin.PatchJsonAsync("/api/admin/control/centers/art-house/verified", new { verified = false }, HttpStatusCode.OK);
        Assert.Equal("False", (await api.NewClient().GetJsonAsync("/api/centers/art-house")).Str("verified"));
        await admin.PatchJsonAsync("/api/admin/control/centers/no-such-center/verified", new { verified = true }, HttpStatusCode.NotFound);

        var search = await admin.GetJsonAsync("/api/admin/control/centers?search=" + Uri.EscapeDataString("Art"));
        var row = Assert.Single(search.EnumerateArray(), center => center.Str("id") == "art-house");
        Assert.Equal("Рисование", row.Str("category"));
    }
}
