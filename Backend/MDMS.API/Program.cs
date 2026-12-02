using MDMS.Domain.Entities;
using MDMS.Infrastructure;
using MDMS.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    if (!await db.Zones.AnyAsync())
    {
        db.Zones.AddRange(
            new Zone
            {
                Name = "North Zone",
                Code = "NZ",
                Description = "Northern operational zone"
            },
            new Zone
            {
                Name = "South Zone",
                Code = "SZ",
                Description = "Southern operational zone"
            },
            new Zone
            {
                Name = "East Zone",
                Code = "EZ",
                Description = "Eastern operational zone"
            },
            new Zone
            {
                Name = "West Zone",
                Code = "WZ",
                Description = "Western operational zone"
            }
        );

        await db.SaveChangesAsync();
    }
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
