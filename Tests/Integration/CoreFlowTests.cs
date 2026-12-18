using System.Net.Http.Json;
using System.Net;
using System.Text.Json;

namespace ILMTOP.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class CoreFlowTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Health_And_Catalog_Work()
    {
        var client = api.NewClient();
        var health = await client.GetJsonAsync("/api/health");
        Assert.Equal("healthy", health.Str("status"));

        var categories = await client.GetJsonAsync("/api/categories");
        Assert.Equal(8, categories.GetArrayLength());

        var football = await client.GetJsonAsync("/api/centers?category=Футбол&age=9");
        Assert.Contains(football.EnumerateArray(), center => center.Str("id") == "arena-fc");

        var wildcard = await client.GetJsonAsync("/api/centers?category=%25");
        Assert.Equal(0, wildcard.GetArrayLength());
    }

    [Fact]
    public async Task Guests_Cannot_Use_Protected_Endpoints()
    {
        var client = api.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/parent/leads")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/users")).StatusCode);
    }

    [Fact]
    public async Task Register_Rejects_Admin_Role_And_Duplicate_Phone()
    {
        var client = api.NewClient();
        await client.PostJsonAsync("/api/auth/register",
            new { fullName = "X", phone = ApiFactory.NextPhone(), password = "Test-Password-1", role = "Admin" },
            HttpStatusCode.BadRequest);

        var (_, _, phone) = await api.RegisterAsync("Parent");
        await client.PostJsonAsync("/api/auth/register",
            new { fullName = "X", phone, password = "Test-Password-1" },
            HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Parent_Creates_Lead_And_Sees_It()
    {
        var (parent, parentId, _) = await api.RegisterAsync("Parent", "Мама Тест");
        var me = await parent.GetJsonAsync("/api/auth/me");
        Assert.Equal(parentId.ToString(), me.Str("id"));

        var lead = await parent.PostJsonAsync("/api/leads",
            new { centerId = "smart-kids", course = "Английский", parentName = "ignored", childAge = 8, phone = "ignored", comment = "" },
            HttpStatusCode.OK);
        Assert.Matches("^EDU-[2-9A-Z]{6}$", lead.Str("promoCode"));

        var leads = await parent.GetJsonAsync("/api/parent/leads");
        Assert.Contains(leads.EnumerateArray(), item => item.Str("promoCode") == lead.Str("promoCode"));

        await parent.PostJsonAsync("/api/leads",
            new { centerId = "missing", course = "", parentName = "x", childAge = 8, phone = "x", comment = "" },
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Student_Needs_Parent_Approval_Before_Lead()
    {
        var (student, studentId, _) = await api.RegisterAsync("Student");
        var (parent, _, parentPhone) = await api.RegisterAsync("Parent");

        await student.PostJsonAsync("/api/leads",
            new { centerId = "smart-kids", course = "", parentName = "x", childAge = 10, phone = "x", comment = "" },
            HttpStatusCode.Forbidden);

        await student.PostJsonAsync("/api/student/parent-link-requests", new { parentPhone }, HttpStatusCode.Accepted);
        var requests = await parent.GetJsonAsync("/api/parent/student-link-requests");
        Assert.Contains(requests.EnumerateArray(), item => item.Str("studentId") == studentId.ToString());

        await (await parent.PatchAsJsonAsync($"/api/parent/student-link-requests/{studentId}", new { approve = true }))
            .JsonAsync(HttpStatusCode.NoContent);

        var status = await student.GetJsonAsync("/api/student/parent-link-status");
        Assert.True(status.GetProperty("linked").GetBoolean());

        await student.PostJsonAsync("/api/leads",
            new { centerId = "smart-kids", course = "", parentName = "x", childAge = 10, phone = "x", comment = "" },
            HttpStatusCode.OK);
        var children = await parent.GetJsonAsync("/api/parent/children");
        Assert.Contains(children.EnumerateArray(), child => child.Str("id") == studentId.ToString());
    }

    [Fact]
    public async Task Center_Portal_End_To_End()
    {
        var admin = await api.LoginAsAdminAsync();
        var (owner, ownerId, _) = await api.RegisterAsync("Parent", "Владелец");

        // Заявка на новый центр -> одобрение -> владелец становится Partner.
        await owner.PostJsonAsync("/api/center-applications",
            new { name = "<b>Тест</b> Центр", category = "futbol", district = "Сино", address = "ул. 1", age = "7–12 лет" },
            HttpStatusCode.Created);
        var applications = await admin.GetJsonAsync("/api/admin/center-applications");
        var application = applications.EnumerateArray().Single(item => item.ToString().Contains(ownerId.ToString()));
        await admin.PatchJsonAsync($"/api/admin/center-applications/{application.Str("id")}",
            new { approve = true, reviewNote = "ok" }, HttpStatusCode.OK);

        owner = await api.LoginAsync((await owner.GetJsonAsync("/api/auth/me")).Str("phone"), "Test-Password-1");
        var overview = await owner.GetJsonAsync("/api/center/overview");
        var center = Assert.Single(overview.EnumerateArray());
        var centerId = center.Str("id");
        Assert.Equal("Футбол", center.Str("category"));

        var catalog = await api.NewClient().GetJsonAsync("/api/centers?category=Футбол&age=9");
        Assert.Contains(catalog.EnumerateArray(), item => item.Str("id") == centerId);
        var tooOld = await api.NewClient().GetJsonAsync("/api/centers?category=Футбол&age=15");
        Assert.DoesNotContain(tooOld.EnumerateArray(), item => item.Str("id") == centerId);

        // Учитель: создан владельцем.
        var teacherPhone = ApiFactory.NextPhone();
        await owner.PostJsonAsync($"/api/center/{centerId}/teachers",
            new { fullName = "Учитель", phone = teacherPhone, password = "Test-Password-1" }, HttpStatusCode.Created);
        var teacher = await api.LoginAsync(teacherPhone, "Test-Password-1");

        // Учитель-самозванец не видит учеников чужого центра.
        var (stranger, _, _) = await api.RegisterAsync("Teacher");
        await stranger.GetJsonAsync($"/api/center/{centerId}/students", HttpStatusCode.NotFound);
        await stranger.PostJsonAsync("/api/teacher/center-requests", new { centerId }, HttpStatusCode.Accepted);
        var teachers = await owner.GetJsonAsync($"/api/center/{centerId}/teachers");
        Assert.Equal(2, teachers.GetArrayLength());

        // Ребёнок родителя подключается к центру только с согласия родителя.
        var (parent, _, _) = await api.RegisterAsync("Parent");
        var childPhone = ApiFactory.NextPhone();
        var child = await parent.PostJsonAsync("/api/parent/children",
            new { fullName = "Ребёнок", phone = childPhone, password = "Test-Password-1" }, HttpStatusCode.Created);
        var childId = child.Str("id");

        await owner.PostJsonAsync($"/api/center/{centerId}/student-requests", new { phone = childPhone }, HttpStatusCode.Accepted);
        Assert.Equal(0, (await teacher.GetJsonAsync($"/api/center/{centerId}/students")).GetArrayLength());

        var enrollmentRequests = await parent.GetJsonAsync("/api/parent/center-enrollment-requests");
        Assert.Contains(enrollmentRequests.EnumerateArray(), item => item.Str("studentId") == childId);
        await (await parent.PatchAsJsonAsync($"/api/parent/center-enrollment-requests/{centerId}/{childId}", new { approve = true }))
            .JsonAsync(HttpStatusCode.NoContent);
        Assert.Equal(1, (await teacher.GetJsonAsync($"/api/center/{centerId}/students")).GetArrayLength());

        // Результаты.
        var result = await teacher.PostJsonAsync($"/api/center/{centerId}/students/{childId}/results",
            new { subject = "Футбол", score = 8, maxScore = 10, resultDate = "2026-12-01", period = "Декабрь", comment = "" },
            HttpStatusCode.Created);
        await teacher.PostJsonAsync($"/api/center/{centerId}/students/{childId}/results",
            new { subject = "Футбол", score = 11, maxScore = 10, resultDate = "2026-12-01", period = "", comment = "" },
            HttpStatusCode.BadRequest);
        await teacher.PutJsonAsync($"/api/center/{centerId}/results/{result.Str("id")}",
            new { subject = "Футбол", score = 9, maxScore = 10, resultDate = "2026-12-01", period = "Декабрь", comment = "лучше" },
            HttpStatusCode.OK);

        var parentView = await parent.GetJsonAsync($"/api/parent/children/{childId}/results");
        Assert.Equal("9", Assert.Single(parentView.EnumerateArray()).Str("score").TrimEnd('0').TrimEnd('.'));
        var studentClient = await api.LoginAsync(childPhone, "Test-Password-1");
        Assert.Equal(1, (await studentClient.GetJsonAsync("/api/student/results")).GetArrayLength());

        // Родитель отзывает согласие — учитель больше не видит ученика.
        await (await parent.PatchAsJsonAsync($"/api/parent/center-enrollment-requests/{centerId}/{childId}", new { approve = false }))
            .JsonAsync(HttpStatusCode.NoContent);
        Assert.Equal(0, (await teacher.GetJsonAsync($"/api/center/{centerId}/students")).GetArrayLength());
        await (await teacher.DeleteAsync($"/api/center/{centerId}/results/{result.Str("id")}")).JsonAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Admin_Management_Respects_Role_Boundaries()
    {
        var superAdmin = await api.LoginAsAdminAsync();
        var adminPhone = ApiFactory.NextPhone();
        await superAdmin.PostJsonAsync("/api/admin/users",
            new { fullName = "Админ", phone = adminPhone, password = "Test-Password-1", role = "Admin", parentId = (Guid?)null },
            HttpStatusCode.Created);
        var admin = await api.LoginAsync(adminPhone, "Test-Password-1");

        // Admin не может создавать партнёров и блокировать SuperAdmin.
        await admin.PostJsonAsync("/api/admin/users",
            new { fullName = "П", phone = ApiFactory.NextPhone(), password = "Test-Password-1", role = "Partner", parentId = (Guid?)null },
            HttpStatusCode.Forbidden);
        var superAdminId = (await superAdmin.GetJsonAsync("/api/auth/me")).Str("id");
        await (await admin.PatchAsJsonAsync($"/api/admin/users/{superAdminId}/active", new { isActive = false }))
            .JsonAsync(HttpStatusCode.NotFound);

        // Последнего SuperAdmin нельзя понизить.
        await superAdmin.PatchJsonAsync($"/api/superadmin/users/{superAdminId}/role",
            new { role = "Parent", parentId = (Guid?)null }, HttpStatusCode.Conflict);

        var users = await admin.GetJsonAsync("/api/admin/users");
        Assert.All(users.EnumerateArray(), user => Assert.Contains(user.Str("role"), new[] { "Parent", "Student" }));

        // Заявка на роль Admin.
        var (applicant, applicantId, _) = await api.RegisterAsync("Teacher");
        await applicant.PostJsonAsync("/api/account/admin-application", new { note = "хочу помогать" }, HttpStatusCode.Accepted);
        await applicant.PostJsonAsync("/api/account/admin-application", new { note = "ещё раз" }, HttpStatusCode.Conflict);
        var adminApplications = await superAdmin.GetJsonAsync("/api/superadmin/admin-applications");
        var adminApplication = adminApplications.EnumerateArray().Single(item => item.Str("applicantId") == applicantId.ToString());
        await superAdmin.PatchJsonAsync($"/api/superadmin/admin-applications/{adminApplication.Str("id")}",
            new { approve = false, reviewNote = "нет" }, HttpStatusCode.OK);
        var status = await applicant.GetJsonAsync("/api/account/admin-application");
        Assert.Equal("Rejected", status.Str("status"));
    }
}
