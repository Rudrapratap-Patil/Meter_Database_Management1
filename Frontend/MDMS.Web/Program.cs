using MDMS.Web.Services.ApiClient;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient<DashboardApiClient>(client =>
{
    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"];
    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiBase))
        throw new InvalidOperationException("Set ApiSettings:BaseUrl to the running MDMS API URL.");
    client.BaseAddress = apiBase;
    client.Timeout = TimeSpan.FromSeconds(20);
});
builder.Services.AddHttpClient<PortalApiClient>(client =>
{
    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"];
    if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiBase))
        throw new InvalidOperationException("Set ApiSettings:BaseUrl to the running MDMS API URL.");
    client.BaseAddress = apiBase;
    client.Timeout = TimeSpan.FromSeconds(20);
});

var app = builder.Build();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Analytics/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseStatusCodePagesWithReExecute("/utility/not-found");
app.MapControllerRoute(name: "default", pattern: "{controller=Account}/{action=Login}/{id?}");
app.MapControllers();
app.Run();
