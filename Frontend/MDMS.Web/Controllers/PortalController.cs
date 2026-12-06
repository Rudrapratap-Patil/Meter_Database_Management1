using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;

namespace MDMS.Web.Controllers;

/// <summary>Phase 1 navigation for all role areas. All displayed business records are fetched via GET API.</summary>
public sealed class PortalController(PortalApiClient api) : Controller
{
    private Task<IActionResult> Page(string title, string role, string active, string endpoint, CancellationToken ct) =>
        Load(title, role, active, endpoint, ct);

    private async Task<IActionResult> Load(string title, string role, string active, string endpoint, CancellationToken ct)
    {
        ViewBag.RoleKey = role; ViewBag.Active = active;
        return View("Page", await api.GetAsync(title, role, active, endpoint, ct));
    }

    [HttpGet("/user/dashboard")] public Task<IActionResult> UserDashboard(CancellationToken ct) => Page("Dashboard","end-user","Dashboard","api/dashboard/end-user?period=week",ct);
    [HttpGet("/zone/dashboard")] public Task<IActionResult> ZoneDashboard(CancellationToken ct) => Page("Dashboard","zone","Dashboard","api/dashboard/zone?period=week",ct);
    [HttpGet("/enterprise/dashboard")] public Task<IActionResult> EnterpriseDashboard(CancellationToken ct) => Page("Dashboard","enterprise","Dashboard","api/dashboard/enterprise",ct);
    [HttpGet("/shared/profile")] public Task<IActionResult> SharedProfile(string? role, CancellationToken ct)
    {
        var current = role?.ToLowerInvariant() switch { "end-user" or "user" => "end-user", "zone" or "zone-admin" => "zone", _ => "enterprise" };
        return Page("Profile & Settings", current, "Profile & Settings", $"api/profile?scope={current}", ct);
    }

    [HttpGet("/user/bills")] public Task<IActionResult> UserBills(CancellationToken ct) => Page("Bills & Payments","end-user","Bills & Payments","api/bills?scope=end-user",ct);
    [HttpGet("/user/bills/{id:int}")] public Task<IActionResult> UserBill(int id,CancellationToken ct) => Page("Bill Details","end-user","Bills & Payments",$"api/bills/{id}?scope=end-user",ct);
    [HttpGet("/user/meters")] public Task<IActionResult> UserMeters(CancellationToken ct) => Page("Meter Data","end-user","Meter Data","api/meters?scope=end-user",ct);
    [HttpGet("/user/alerts")] public Task<IActionResult> UserAlerts(CancellationToken ct) => Page("Alerts & Notifications","end-user","Alerts","api/notifications?isRead=false",ct);
    [HttpGet("/user/profile")] public Task<IActionResult> UserProfile(CancellationToken ct) => Page("Profile & Settings","end-user","Profile & Settings","api/profile?scope=end-user",ct);

    [HttpGet("/zone/meters")] public Task<IActionResult> ZoneMeters(CancellationToken ct) => Page("Meter Management","zone","Meter Management","api/meters?scope=zone",ct);
    [HttpGet("/zone/meters/{id:int}")] public Task<IActionResult> ZoneMeter(int id,CancellationToken ct) => Page("Meter Details","zone","Meter Management",$"api/meters/{id}?scope=zone",ct);
    [HttpGet("/zone/users")] public Task<IActionResult> ZoneUsers(CancellationToken ct) => Page("User Management","zone","User Management","api/customers?scope=zone",ct);
    [HttpGet("/zone/reports")] public Task<IActionResult> ZoneReports(CancellationToken ct) => Page("Reports & Analytics","zone","Reports & Analytics","api/reports/zone",ct);
    [HttpGet("/zone/alerts")] public Task<IActionResult> ZoneAlerts(CancellationToken ct) => Page("Alerts","zone","Alerts","api/alerts?scope=zone",ct);
    [HttpGet("/zone/settings")] public Task<IActionResult> ZoneSettings(CancellationToken ct) => Page("Settings","zone","Settings","api/settings/zone?scope=zone",ct);

    [HttpGet("/enterprise/zones")] public Task<IActionResult> EnterpriseZones(CancellationToken ct) => Page("Zone Management","enterprise","Zone Management","api/zones",ct);
    [HttpGet("/enterprise/zones/{id:int}")] public Task<IActionResult> EnterpriseZone(int id,CancellationToken ct) => Page("Zone Details","enterprise","Zone Management",$"api/zones/{id}",ct);
    [HttpGet("/enterprise/meters")] public Task<IActionResult> EnterpriseMeters(CancellationToken ct) => Page("Meter Management","enterprise","Meter Management","api/meters?scope=enterprise",ct);
    [HttpGet("/enterprise/users")] public Task<IActionResult> EnterpriseUsers(CancellationToken ct) => Page("User & Role Management","enterprise","User & Role Management","api/users",ct);
    [HttpGet("/enterprise/reports")] public Task<IActionResult> EnterpriseReports(CancellationToken ct) => Page("Reports & Analytics","enterprise","Reports & Analytics","api/reports/enterprise",ct);
    [HttpGet("/enterprise/alerts")] public Task<IActionResult> EnterpriseAlerts(CancellationToken ct) => Page("Alerts","enterprise","Alerts","api/alerts?scope=enterprise",ct);
    [HttpGet("/enterprise/audit-logs")] public Task<IActionResult> AuditLogs(CancellationToken ct) => Page("Audit Logs","enterprise","Audit Logs","api/audit-logs",ct);
    [HttpGet("/enterprise/settings")] public Task<IActionResult> EnterpriseSettings(CancellationToken ct) => Page("Settings & Configuration","enterprise","Settings & Configuration","api/settings/enterprise",ct);
}
