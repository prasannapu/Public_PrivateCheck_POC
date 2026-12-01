using Azure.Identity;
using AzurePrivateNetworkingLab.Middleware;
using AzurePrivateNetworkingLab.Options;
using AzurePrivateNetworkingLab.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "Azure Private Networking Lab", Version = "v1" });
    var xmlFile = $"{typeof(Program).Assembly.GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath)) options.IncludeXmlComments(xmlPath);
});
builder.Services.AddApplicationInsightsTelemetry();

builder.Services.Configure<AzureLabOptions>(builder.Configuration);
builder.Services.AddSingleton<DefaultAzureCredential>();
builder.Services.AddSingleton<IKeyVaultService, KeyVaultService>();
builder.Services.AddSingleton<IBlobStorageService, BlobStorageService>();

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();

app.Run();

/// <summary>Exposes the entry point to integration test hosts.</summary>
public partial class Program { }
