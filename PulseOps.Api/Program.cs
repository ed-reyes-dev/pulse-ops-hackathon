using PulseOps.Infrastructure;
using PulseOps.Infrastructure.Telemetry;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddPulseOpsInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<RequestMetricsMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseStaticFiles();
app.MapControllers();

app.MapGet("/dashboard", () => Results.Redirect("/dashboard.html", permanent: false));

app.MapGet("/", () => Results.Ok(new
{
    service = "PulseOps APM",
    status = "ready",
    docs = "/swagger"
}));

app.Run();