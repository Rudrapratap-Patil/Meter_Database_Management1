using System.Net.Http.Json;
using System.Text.Json;
using MDMS.Web.Models;

namespace MDMS.Web.Services.ApiClient;

public sealed class DashboardApiClient(HttpClient http, ILogger<DashboardApiClient> logger)
{
    public async Task<DashboardVm> GetDashboardAsync(string role, CancellationToken ct = default)
    {
        var endpoint = role switch {
            "end-user" => "api/dashboard/end-user?period=week",
            "zone" => "api/dashboard/zone?period=week",
            _ => "api/dashboard/enterprise"
        };
        try
        {
            using var response = await http.GetAsync(endpoint, ct);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            return MapDashboard(document.RootElement, role);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Dashboard API unavailable; showing clearly labelled development preview data.");
            return DemoData.ForRole(role);
        }
    }

    public async Task<List<AlertVm>> GetAlertsAsync(string role, CancellationToken ct = default)
    {
        var endpoint = role == "end-user" ? "api/notifications?isRead=false" : $"api/alerts?scope={role}";
        try
        {
            using var response = await http.GetAsync(endpoint, ct);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var root = document.RootElement;
            var items = root.ValueKind == JsonValueKind.Array ? root :
                root.TryGetProperty("items", out var array) ? array : default;
            if (items.ValueKind != JsonValueKind.Array) return [];
            return items.EnumerateArray().Select(item => new AlertVm {
                Title = Read(item, "message") ?? Read(item, "title") ?? Read(item, "type") ?? "Notification",
                Description = Read(item, "description") ?? Read(item, "message") ?? "",
                Zone = Read(item, "zoneName") ?? "",
                Severity = Read(item, "severity") ?? "Info",
                Time = Read(item, "timestamp") ?? "",
                IsRead = ReadBool(item, "isRead"),
                Type = Read(item, "type") ?? "Alert"
            }).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Alerts API unavailable; showing labelled development preview data.");
            return DemoData.ForRole(role).Alerts;
        }
    }

    private static DashboardVm MapDashboard(JsonElement root, string role)
    {
        var vm = new DashboardVm { IsDemoData = false, UpdatedAt = DateTime.Now.ToString("dd MMM yyyy, hh:mm tt") };
        if (role == "end-user")
        {
            var customer = Read(root, "customerName") ?? "Customer";
            var zone = Read(root, "zoneName") ?? "Assigned zone";
            vm.Role = customer; vm.Scope = zone;
            vm.MetricLabels = ["Current consumption", "This month’s bill", "Outstanding balance", "Last payment"];
            vm.MetricValues = [Format(ReadDecimal(root,"currentMonthConsumptionKwh")," kWh"),
                Format(ReadDecimal(root,"currentBill","amount"),"₹ "), Format(ReadDecimal(root,"outstandingBalance"),"₹ "),
                Format(ReadDecimal(root,"lastPayment","amount"),"₹ ")];
            vm.MetricHints = ["Month to date", "Current seeded bill", "Outstanding amount", "Most recent payment"];
            var series = Get(root,"consumption");
            vm.ChartLabels = ReadArray(series,"points","label");
            vm.ChartValues = ReadDecimalArray(series,"points","consumptionKwh");
            vm.SecondaryLabels = ["Paid","Pending","Overdue"]; vm.SecondaryValues = [0,0,0];
        }
        else if (role == "zone")
        {
            vm.Role = "Zone Admin"; vm.Scope = Read(root,"zoneName") ?? "Zone overview";
            vm.MetricLabels = ["Active meters","Average usage","Pending alerts"];
            vm.MetricValues = [Read(root,"activeMeters") ?? "0",
                Format(ReadDecimal(root,"monthToDateAverageDailyMeterKwh")," kWh"), Read(root,"pendingAlerts") ?? "0"];
            vm.MetricHints = ["In this zone","Average daily meter usage","Awaiting review"];
            var series = Get(root,"consumption");
            vm.ChartLabels = ReadArray(series,"points","label");
            vm.ChartValues = ReadDecimalArray(series,"points","consumptionKwh");
            vm.SecondaryLabels = ["Active","Pending"]; vm.SecondaryValues = [ReadDecimal(root,"activeMeters") ?? 0,ReadDecimal(root,"pendingAlerts") ?? 0];
        }
        else
        {
            vm.Role = "Enterprise Admin"; vm.Scope = "Organisation overview";
            vm.MetricLabels = ["Total zones","Total meters","Critical alerts"];
            vm.MetricValues = [Read(root,"totalZones") ?? "0",Read(root,"totalMeters") ?? "0",Read(root,"criticalAlerts") ?? "0"];
            vm.MetricHints = ["Across the organisation","All zones","Needs attention"];
            var zones = Get(root,"consumptionByZone");
            vm.ChartLabels = zones.ValueKind == JsonValueKind.Array ? zones.EnumerateArray().Select(x=>Read(x,"zoneName") ?? "").ToArray() : [];
            vm.ChartValues = zones.ValueKind == JsonValueKind.Array ? zones.EnumerateArray().Select(x=>ReadDecimal(x,"averageDailyMeterKwh") ?? 0).ToArray() : [];
            vm.SecondaryLabels = ["Zones"]; vm.SecondaryValues = [ReadDecimal(root,"totalZones") ?? 0];
        }
        return vm;
    }

    private static JsonElement Get(JsonElement e, string property) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(property, out var value) ? value : default;
    private static string? Read(JsonElement e, string property) { var v=Get(e,property); return v.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : v.ToString(); }
    private static decimal? ReadDecimal(JsonElement e, string property, string? child = null)
    {
        e = child is not null ? Get(Get(e, property), child) : Get(e, property);
        if (e.ValueKind == JsonValueKind.Number && e.TryGetDecimal(out var n)) return n;
        return null;
    }
    private static bool ReadBool(JsonElement e,string property) => Get(e,property).ValueKind==JsonValueKind.True;
    private static string[] ReadArray(JsonElement e,string array,string property) { var a=Get(e,array); return a.ValueKind==JsonValueKind.Array?a.EnumerateArray().Select(x=>Read(x,property)??"").ToArray():[]; }
    private static decimal[] ReadDecimalArray(JsonElement e,string array,string property) { var a=Get(e,array); return a.ValueKind==JsonValueKind.Array?a.EnumerateArray().Select(x=>ReadDecimal(x,property)??0).ToArray():[]; }
    private static string Format(decimal? value,string suffix) => value is null ? "—" : suffix.StartsWith("₹") ? suffix+value.Value.ToString("N2") : value.Value.ToString("N2")+suffix;
}

internal static class DemoData
{
    public static DashboardVm ForRole(string role)
    {
        var enterprise = role == "enterprise"; var zone = role == "zone";
        return new DashboardVm {
            Role = enterprise ? "Enterprise Admin" : zone ? "Zone Admin" : "End-user",
            Scope = enterprise ? "Organisation overview" : zone ? "North Zone overview" : "Personal consumption",
            Greeting = "Welcome", UpdatedAt = DateTime.Now.ToString("dd MMM yyyy, hh:mm tt"), IsDemoData = true,
            MetricLabels = enterprise ? ["Total zones","Total meters","Critical alerts"] : zone ? ["Active meters","Average usage","Pending alerts"] : ["Current consumption","This month’s bill","Outstanding balance","Last payment"],
            MetricValues = enterprise ? ["04","1,284","08"] : zone ? ["318","84,290 kWh","12"] : ["4.8 kWh","₹ 2,450","₹ 1,200","₹ 1,850"],
            MetricHints = enterprise ? ["Across the organisation","All connected zones","Needs attention"] : zone ? ["Assigned zone","Month to date","Awaiting review"] : ["Today so far","Current seeded bill","Due amount","Last payment"],
            ChartLabels = enterprise ? ["North","South","East","West"] : ["Mon","Tue","Wed","Thu","Fri","Sat","Sun"],
            ChartValues = enterprise ? [18200,14500,12800,9700] : [5.2m,4.8m,6.1m,5.5m,4.2m,3.8m,4.8m],
            SecondaryLabels = ["Paid","Pending","Overdue"], SecondaryValues = [68,22,10],
            Alerts = [
                new(){Title="Unusually high consumption",Description="Consumption is 28% above the normal daily average.",Zone="North Zone",Severity="Critical",Time="10 min ago",Type="Consumption"},
                new(){Title="Payment due soon",Description="A monthly bill is due within the next 3 days.",Zone="South Zone",Severity="Warning",Time="42 min ago",Type="Billing"}
            ]
        };
    }
}
