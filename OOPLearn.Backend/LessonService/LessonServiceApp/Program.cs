using LessonService.Application.Interfaces;
using LessonService.Infrastructure;
using LessonService.Persistence;
using LessonServiceApp.Services;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5290, o => o.Protocols = HttpProtocols.Http2);
});

builder.Services.AddGrpc();

builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var fileStorage = scope.ServiceProvider.GetRequiredService<IFileStorage>();

    await fileStorage.EnsureBucketExistsAsync();

    await DbInitializer.InitializeAsync(dbContext, fileStorage);
}

app.MapGrpcService<LessonServiceApi>();
app.Run();
