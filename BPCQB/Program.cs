var builder = WebApplication.CreateBuilder(args);

// Load local development secrets file (optional, not committed)
builder.Configuration.AddJsonFile("secrets.json", optional: true, reloadOnChange: true);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Register ADO helper and repositories
builder.Services.AddSingleton<AdoHelper>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IScanRepository, ScanRepository>();
builder.Services.AddScoped<IBranchRepository, BranchRepository>();

// Configure CORS for dev frontend
builder.Services.AddCors(options =>
  options.AddPolicy("dev", p => p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

// Register services
builder.Services.AddSingleton<RiskService>();

// Background queue and worker
builder.Services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
builder.Services.AddHostedService<SyncWorker>();
// Startup requeue service
builder.Services.AddHostedService<StartupRequeueService>();

// Register SonarService and HttpClient (Sonar token is read from configuration)
builder.Services.AddHttpClient<ISonarService, SonarService>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Sonar:BaseUrl"] ?? "https://sonarcloud.io/");
});

var app = builder.Build();

// Enable CORS policy
app.UseCors("dev");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
