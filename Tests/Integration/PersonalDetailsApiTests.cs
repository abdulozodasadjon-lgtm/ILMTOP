using System.Net;
using System.Net.Http.Json;

namespace ILMTOP.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class PersonalDetailsApiTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Registration_Stores_Gender_And_BirthDate()
    {
        var client = api.NewClient();
        var phone = ApiFactory.NextPhone();
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { fullName = "Мадина", phone, password = "Test-Password-1", role = "Parent", gender = "Female", birthDate = "1990-05-04" });
        response.EnsureSuccessStatusCode();

        var me = await client.GetJsonAsync("/api/auth/me");
        Assert.Equal("Female", me.Str("gender"));
        Assert.Equal("1990-05-04", me.Str("birthDate"));
    }

    [Fact]
    public async Task Registration_Rejects_Future_BirthDate_And_Unknown_Gender()
    {
        var client = api.NewClient();
        await client.PostJsonAsync("/api/auth/register",
            new { fullName = "Тест", phone = ApiFactory.NextPhone(), password = "Test-Password-1", birthDate = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd") },
            HttpStatusCode.BadRequest);
        await client.PostJsonAsync("/api/auth/register",
            new { fullName = "Тест", phone = ApiFactory.NextPhone(), password = "Test-Password-1", gender = "robot" },
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task User_Can_Update_Own_Profile()
    {
        var (client, _, _) = await api.RegisterAsync("Student", "Старое имя");
        var updated = await client.PutJsonAsync("/api/account/profile",
            new { fullName = "  Новое Имя ", gender = "Male", birthDate = "2013-09-01" }, HttpStatusCode.OK);
        Assert.Equal("Новое Имя", updated.Str("fullName"));

        var me = await client.GetJsonAsync("/api/auth/me");
        Assert.Equal("Новое Имя", me.Str("fullName"));
        Assert.Equal("Male", me.Str("gender"));
        Assert.Equal("2013-09-01", me.Str("birthDate"));

        await client.PutJsonAsync("/api/account/profile", new { fullName = "", gender = (string?)null, birthDate = (string?)null }, HttpStatusCode.BadRequest);
        await client.PutJsonAsync("/api/account/profile", new { fullName = "Имя", gender = (string?)null, birthDate = (string?)null }, HttpStatusCode.OK);
        me = await client.GetJsonAsync("/api/auth/me");
        Assert.Equal("Unspecified", me.Str("gender"));

        await api.NewClient().PutJsonAsync("/api/account/profile", new { fullName = "x" }, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Parent_Child_And_Admin_List_Show_Personal_Details()
    {
        var (parent, parentId, _) = await api.RegisterAsync("Parent");
        await parent.PostJsonAsync("/api/parent/children",
            new { fullName = "Ребёнок С Датой", phone = ApiFactory.NextPhone(), password = "Test-Password-1", gender = "Female", birthDate = "2015-03-10" },
            HttpStatusCode.Created);
        var child = Assert.Single((await parent.GetJsonAsync("/api/parent/children")).EnumerateArray());
        Assert.Equal("Female", child.Str("gender"));
        Assert.Equal("2015-03-10", child.Str("birthDate"));

        var admin = await api.LoginAsAdminAsync();
        var users = await admin.GetJsonAsync("/api/superadmin/users?search=" + Uri.EscapeDataString("Ребёнок С Датой"));
        var row = Assert.Single(users.EnumerateArray());
        Assert.Equal("Female", row.Str("gender"));
        Assert.Equal(parentId.ToString(), row.Str("parentId"));
    }
}
