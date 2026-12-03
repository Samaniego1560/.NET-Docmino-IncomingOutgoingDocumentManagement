using Coravel;
using Docmino.API.Filters;
using Docmino.API.Middlewares;
using Docmino.API.OpenApi;
using Docmino.Application;
using Docmino.Infrastructure;
using Docmino.Infrastructure.BackgroundJobs;
using Docmino.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;


var builder = WebApplication.CreateBuilder(args);
//Exception handlers
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

//Memory Cache
builder.Services.AddMemoryCache();

// APPLICATION LAYER
builder.Services.AddApplication(builder.Configuration);

// INFRASTRUCTURE LAYER
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

//CONTROLERS
builder.Services.AddControllers(config => config.Filters.Add(typeof(ValidateModelAttribute)));

// SWAGGERS
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(SwaggerGenOptionsConfig.ConfigureSwaggerGenOptions);

var app = builder.Build();
app.UseExceptionHandler();
app.UseMiddleware<JwtMiddleware>();

//add backgroung jobs
app.Services.UseScheduler(scheduler =>
{
    scheduler.Schedule<DocumentExpirationProcessingJob>().DailyAtHour(12);
    // (desplegado de prueba) se usa una vez al día en lugar de cada minuto para no saturar el hosting gratuito
});

// Swagger disponible siempre (el entorno desplegado de prueba expone su OpenAPI para el análisis DAST con OWASP ZAP)
app.UseSwagger();
app.UseSwaggerUI();

// This applies any pending migrations
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    dbContext.Database.Migrate();
}

//CORS Configuration
app.UseCors(corsPolicyBuilder => corsPolicyBuilder.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());


// Archivos estáticos locales: solo si la carpeta configurada existe (evita fallo al arrancar cuando no se usa almacenamiento local)
var rutaSample = app.Configuration["FileStorageSettings:Test"];
if (!string.IsNullOrWhiteSpace(rutaSample) && Directory.Exists(rutaSample))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(rutaSample),
        RequestPath = app.Configuration["FileStorageSettings:BaseSamplePath"] ?? ""
    });
}

var rutaArchivos = app.Configuration["FileStorageSettings:Path"];
if (!string.IsNullOrWhiteSpace(rutaArchivos) && Directory.Exists(rutaArchivos))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(rutaArchivos),
        RequestPath = app.Configuration["FileStorageSettings:BaseFilePath"] ?? ""
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
