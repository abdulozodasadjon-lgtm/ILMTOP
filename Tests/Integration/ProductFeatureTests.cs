using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ILMTOP.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class ProductFeatureTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Регистрирует родителя, подаёт и одобряет заявку на центр, возвращает владельца и id центра.</summary>
    private async Task<(HttpClient Owner, string CenterId)> CreateOwnedCenterAsync(string name = "Центр Тест")
    {
        var admin = await api.LoginAsAdminAsync();
        var (owner, ownerId, ownerPhone) = await api.RegisterAsync("Parent", "Владелец Центра");
        await owner.PostJsonAsync("/api/center-applications",
            new { name, category = "Шахматы", district = "Сино", address = "ул. 2", age = "6–14 лет", phone = "90 123 45 67" },
            HttpStatusCode.Created);
        var applications = await admin.GetJsonAsync("/api/admin/center-applications?pageSize=200");
        var application = applications.EnumerateArray().Single(item => item.Str("applicantId") == ownerId.ToString());
        await admin.PatchJsonAsync($"/api/admin/center-applications/{application.Str("id")}", new { approve = true }, HttpStatusCode.OK);
        owner = await api.LoginAsync(ownerPhone, "Test-Password-1");
        var center = Assert.Single((await owner.GetJsonAsync("/api/center/overview")).EnumerateArray());
        Assert.Equal("+992901234567", center.Str("phone"));
        return (owner, center.Str("id"));
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 50 && !condition(); attempt++)
            await Task.Delay(100);
        Assert.True(condition(), "Уведомление не было отправлено вовремя");
    }

    [Fact]
    public async Task Center_Profile_Phone_Is_Public_And_Validated()
    {
        var (owner, centerId) = await CreateOwnedCenterAsync();
        await owner.PutJsonAsync($"/api/center/{centerId}/profile",
            new { phone = "123", description = "", minPrice = 100, telegramChatId = "" }, HttpStatusCode.BadRequest);
        await owner.PutJsonAsync($"/api/center/{centerId}/profile",
            new { phone = "+992 93 555 44 33", description = "Шахматы для детей", minPrice = 180, telegramChatId = "not-a-number" },
            HttpStatusCode.BadRequest);
        await owner.PutJsonAsync($"/api/center/{centerId}/profile",
            new { phone = "+992 93 555 44 33", description = "Шахматы для детей", minPrice = 180, telegramChatId = "123456" },
            HttpStatusCode.OK);

        var center = await api.NewClient().GetJsonAsync($"/api/centers/{centerId}");
        Assert.Equal("+992935554433", center.Str("phone"));
        Assert.Equal("Шахматы для детей", center.Str("description"));
        Assert.False(center.TryGetProperty("telegramChatId", out _), "chat id владельца не должен быть публичным");

        var (stranger, _, _) = await api.RegisterAsync("Parent");
        await (await stranger.PutAsJsonAsync($"/api/center/{centerId}/profile", new { phone = "" }))
            .JsonAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Lead_Notifies_Center_And_Status_Changes_Notify_Parent()
    {
        var (owner, centerId) = await CreateOwnedCenterAsync("Уведомления");
        await owner.PutJsonAsync($"/api/center/{centerId}/profile",
            new { phone = "+992935554433", description = "", minPrice = (decimal?)null, telegramChatId = "777" }, HttpStatusCode.OK);

        var (parent, _, parentPhone) = await api.RegisterAsync("Parent", "Мама Уведомлений");
        var lead = await parent.PostJsonAsync("/api/leads",
            new { centerId, course = "Шахматы", parentName = "x", childAge = 9, phone = "x", comment = "Вечером" }, HttpStatusCode.OK);
        await WaitForAsync(() => api.Telegram.Messages.Any(message => message.ChatId == "777" && message.Text.Contains(lead.Str("promoCode"))));

        var partnerLeads = await owner.GetJsonAsync("/api/partner/leads");
        var item = Assert.Single(partnerLeads.EnumerateArray());
        Assert.Equal("New", item.Str("status"));
        Assert.Equal("Уведомления", item.Str("centerName"));

        await owner.PatchJsonAsync($"/api/partner/leads/{lead.Str("id")}/status", new { status = "Dispute" }, HttpStatusCode.BadRequest);
        await owner.PatchJsonAsync($"/api/partner/leads/{lead.Str("id")}/status", new { status = "Confirmed" }, HttpStatusCode.OK);
        await WaitForAsync(() => api.Sms.Messages.Any(message => message.Phone == parentPhone && message.Text.Contains("подтвердил")));

        var parentLeads = await parent.GetJsonAsync("/api/parent/leads");
        Assert.Equal("Confirmed", Assert.Single(parentLeads.EnumerateArray()).Str("status"));
        Assert.Equal(1, (await owner.GetJsonAsync("/api/partner/leads?status=Confirmed")).GetArrayLength());

        // Чужой центр не может менять статус.
        var (otherOwner, _) = await CreateOwnedCenterAsync("Другой");
        await otherOwner.PatchJsonAsync($"/api/partner/leads/{lead.Str("id")}/status", new { status = "Rejected" }, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Reviews_Require_Real_Connection_And_Drive_Rating()
    {
        var (_, centerId) = await CreateOwnedCenterAsync("Отзывы");
        var (stranger, _, _) = await api.RegisterAsync("Parent");
        await (await stranger.PutAsJsonAsync($"/api/centers/{centerId}/reviews/mine", new { rating = 5, text = "Супер" }))
            .JsonAsync(HttpStatusCode.Forbidden);

        var (parentA, _, _) = await api.RegisterAsync("Parent", "Алия Каримова");
        await parentA.PostJsonAsync("/api/leads", new { centerId, course = "", parentName = "x", childAge = 9, phone = "x", comment = "" }, HttpStatusCode.OK);
        var (parentB, _, _) = await api.RegisterAsync("Parent", "Бахром");
        await parentB.PostJsonAsync("/api/leads", new { centerId, course = "", parentName = "x", childAge = 9, phone = "x", comment = "" }, HttpStatusCode.OK);

        await (await parentA.PutAsJsonAsync($"/api/centers/{centerId}/reviews/mine", new { rating = 6, text = "" }))
            .JsonAsync(HttpStatusCode.BadRequest);
        await (await parentA.PutAsJsonAsync($"/api/centers/{centerId}/reviews/mine", new { rating = 5, text = "<script>x</script> Отлично" }))
            .JsonAsync(HttpStatusCode.Created);
        await (await parentB.PutAsJsonAsync($"/api/centers/{centerId}/reviews/mine", new { rating = 4, text = "Хорошо" }))
            .JsonAsync(HttpStatusCode.Created);
        // Повторный отзыв обновляет прежний, а не добавляет второй.
        await (await parentB.PutAsJsonAsync($"/api/centers/{centerId}/reviews/mine", new { rating = 2, text = "Стало хуже" }))
            .JsonAsync(HttpStatusCode.OK);

        var center = await api.NewClient().GetJsonAsync($"/api/centers/{centerId}");
        Assert.Equal(2, center.GetProperty("reviews").GetInt32());
        Assert.Equal(3.5, center.GetProperty("rating").GetDouble());

        var reviews = await parentA.GetJsonAsync($"/api/centers/{centerId}/reviews");
        Assert.True(reviews.GetProperty("canReview").GetBoolean());
        var items = reviews.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);
        Assert.Contains(items, item => item.Str("author") == "Алия К." && item.GetProperty("mine").GetBoolean());
        Assert.DoesNotContain(items, item => item.Str("author").Contains("Каримова"));

        await (await parentB.DeleteAsync($"/api/centers/{centerId}/reviews/mine")).JsonAsync(HttpStatusCode.NoContent);
        center = await api.NewClient().GetJsonAsync($"/api/centers/{centerId}");
        Assert.Equal(1, center.GetProperty("reviews").GetInt32());
        Assert.Equal(5, center.GetProperty("rating").GetDouble());

        var admin = await api.LoginAsAdminAsync();
        var reviewId = items.Single(item => item.Str("author") == "Алия К.").Str("id");
        await (await admin.DeleteAsync($"/api/admin/reviews/{reviewId}")).JsonAsync(HttpStatusCode.NoContent);
        center = await api.NewClient().GetJsonAsync($"/api/centers/{centerId}");
        Assert.Equal(0, center.GetProperty("reviews").GetInt32());
    }

    [Fact]
    public async Task Photo_Upload_Accepts_Only_Real_Images()
    {
        var (owner, centerId) = await CreateOwnedCenterAsync("Фото");

        using (var fake = new MultipartFormDataContent())
        {
            var content = new ByteArrayContent("<html>not an image</html>"u8.ToArray());
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            fake.Add(content, "photo", "evil.png");
            await (await owner.PostAsync($"/api/center/{centerId}/photo", fake)).JsonAsync(HttpStatusCode.BadRequest);
        }

        using var form = new MultipartFormDataContent();
        var png = new ByteArrayContent(TinyPng);
        png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(png, "photo", "../../photo.png");
        var uploaded = await (await owner.PostAsync($"/api/center/{centerId}/photo", form)).JsonAsync(HttpStatusCode.OK);
        var image = uploaded.Str("image");
        Assert.Matches("^/uploads/center-[0-9a-f]{32}\\.png$", image);

        var served = await api.NewClient().GetAsync(image);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal(TinyPng, await served.Content.ReadAsByteArrayAsync());
        Assert.Equal(image, (await api.NewClient().GetJsonAsync($"/api/centers/{centerId}")).Str("image"));

        await (await owner.DeleteAsync($"/api/center/{centerId}/photo")).JsonAsync(HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.NotFound, (await api.NewClient().GetAsync(image)).StatusCode);
    }

    [Fact]
    public async Task Admin_Lists_Are_Paged_And_Searchable()
    {
        var superAdmin = await api.LoginAsAdminAsync();
        for (var index = 0; index < 3; index++)
            await api.RegisterAsync("Parent", $"Пагинация {index}");

        var response = await superAdmin.GetAsync("/api/superadmin/users?page=1&pageSize=2");
        var page = await response.JsonAsync(HttpStatusCode.OK);
        Assert.Equal(2, page.GetArrayLength());
        Assert.True(int.Parse(response.Headers.GetValues("X-Total-Count").Single()) >= 4);

        var search = await superAdmin.GetJsonAsync("/api/superadmin/users?search=Пагинация");
        Assert.Equal(3, search.GetArrayLength());
        var noWildcards = await superAdmin.GetJsonAsync("/api/superadmin/users?search=%25");
        Assert.Equal(0, noWildcards.GetArrayLength());
    }
}
